using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.CashFlow.Infrastructure.Persistence;
using Financial.CashFlow.Infrastructure.Repositories;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;
using Financial.TestUtilities;

namespace Financial.CashFlow.Infrastructure.Tests.Repositories;

[Trait("Category", "Integration")]
public class FailedSaveRollbackTests
{
    private static readonly DateOnly July1 = new(2026, 7, 1);

    private readonly RecordingJsonStorage _storage;
    private readonly CashFlowJsonRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;

    public FailedSaveRollbackTests()
    {
        _storage = new RecordingJsonStorage();
        _repository = new CashFlowJsonRepository(CreateSeededData(), _storage, new CashFlowSerializerAdapter());
        _tracer = new RecordingTelemetryTracer();
    }

    private static CashFlowData CreateSeededData()
    {
        var data = CashFlowData.Create();
        foreach (var bank in StubCashFlowRepository.DefaultBanks())
        {
            data.AddAccount(bank);
        }

        foreach (var source in StubCashFlowRepository.DefaultIncomeSources(TestAccounts.ReservaIn(data)))
        {
            data.AddIncomeSource(source);
        }

        foreach (var pot in StubCashFlowRepository.DefaultPots())
        {
            TestAccounts.ReservaIn(data).AddPot(pot);
        }

        foreach (var card in StubCashFlowRepository.DefaultCreditCards())
        {
            data.AddAccount(card);
        }

        foreach (var category in StubCashFlowRepository.DefaultCategories())
        {
            data.AddCategory(category);
        }

        TestAccounts.ReservaIn(data).SetCategory(data.Categories.Single(c => c.Name == "Reserva"));
        return data;
    }

    private IncomeService CreateIncomeService() => new(_repository, _tracer, NullLogger<IncomeService>.Instance);

    private PotsService CreatePotsService() =>
        new(_repository, new FakeCreditCardCalendarSyncService(), TestClock.At(), _tracer, NullLogger<PotsService>.Instance);

    private Account Reserva => _repository.GetAccounts().Single(account => account.Has(Capability.HasPots));

    private CardStatementService CreateCardStatementService() =>
        new(_repository, TestClock.At(), NullLogger<CardStatementService>.Instance, _tracer);

    private Guid BankId(string name) => _repository.GetAccounts().Single(b => b.Name == name).Id;

    private IncomeCreateDTO ArianaSplitIncome() => new()
    {
        Date = new DateOnly(2026, 7, 25),
        IncomeSourceId = _repository.GetIncomeSources().Single(s => s.Name == "Ariana").Id,
        NetValue = 2450.00m,
        BankId = BankId("Barclays"),
        PotsAccountId = _repository.GetIncomeSources().Single(s => s.Name == "Ariana").PotsAccount!.Id
    };

    private IncomeUpdateDTO ArianaSplitIncomeUpdate(decimal netValue) => new()
    {
        Date = new DateOnly(2026, 7, 25),
        IncomeSourceId = _repository.GetIncomeSources().Single(s => s.Name == "Ariana").Id,
        NetValue = netValue,
        BankId = BankId("Barclays"),
        PotsAccountId = _repository.GetIncomeSources().Single(s => s.Name == "Ariana").PotsAccount!.Id
    };

    [Fact]
    public async Task AddIncomeAsync_WithSplit_WhenTheWriteFails_LeavesNeitherTheIncomeNorAnyMovement()
    {
        _storage.FailWrites = true;

        var act = async () => await CreateIncomeService().AddIncomeAsync(ArianaSplitIncome());

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            _repository.GetIncomes().Should().BeEmpty();
            _repository.GetPotTransactions().Should().BeEmpty();
        }
    }

    [Fact]
    public async Task UpdateIncomeAsync_WithSplit_WhenTheWriteFails_KeepsTheIncomeAndItsOriginalMovements()
    {
        var service = CreateIncomeService();
        var added = await service.AddIncomeAsync(ArianaSplitIncome());
        var originalMovementIds = _repository.GetPotTransactions().Select(m => m.Id).ToList();
        _storage.FailWrites = true;

        var act = async () => await service.UpdateIncomeAsync(added.Id, ArianaSplitIncomeUpdate(1000.00m));

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            _repository.GetIncomes().Should().ContainSingle().Which.NetValue.Should().Be(2450.00m);
            _repository.GetPotTransactions().Select(m => m.Id).Should().BeEquivalentTo(originalMovementIds);
        }
    }

    [Fact]
    public async Task DepositAsync_IntoActivePots_WhenTheWriteFails_LeavesNoMovementInAnyPot()
    {
        _storage.FailWrites = true;

        var act = async () => await CreatePotsService().DepositAsync(Reserva.Id, new PotDepositRequestDTO
        {
            Date = July1,
            Amount = 1963m,
            Description = "Ramsay",
            FundingLines = []
        });

        await act.Should().ThrowAsync<IOException>();
        _repository.GetPotTransactions().Should().BeEmpty();
    }

    [Fact]
    public async Task WithdrawAsync_ThroughABank_WhenTheWriteFails_LeavesNoMovementAndNoExpense()
    {
        var investimento = Reserva.Pots!.Single(b => b.Name == "Investimento");
        await _repository.ApplyAndSaveAsync(() =>
        {
            _repository.AddPotTransaction(PotTransaction.Create(investimento, 100m, July1, "Seed"));
            return true;
        });
        _storage.FailWrites = true;

        var act = async () => await CreatePotsService().WithdrawAsync(Reserva.Id, new PotWithdrawalRequestDTO
        {
            PotId = investimento.Id,
            Amount = 30m,
            Date = July1,
            Description = "Dentist",
            BankId = BankId("Chase"),
            CategoryId = _repository.GetCategories().Single(c => c.Name == "Saude").Id
        });

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            _repository.GetPotTransactions().Should().ContainSingle().Which.Description.Should().Be("Seed");
            _repository.GetExpenses().Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-14")]
    public async Task MarkStatementPaidAsync_WhenTheWriteFails_LeavesTheStatementAndItsChargesUnpaid()
    {
        var service = CreateCardStatementService();
        var statementId = await AddChargeAndGetStatementIdAsync(service);
        _storage.FailWrites = true;

        var act = async () => await service.MarkStatementPaidAsync(statementId, new MarkCardStatementPaidDTO { PaymentSourceBankId = BankId("Barclays") });

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            var statement = _repository.GetCardStatements().Single(s => s.Id == statementId);
            statement.IsPaid.Should().BeFalse();
            statement.PaymentTransferId.Should().BeNull();
            _repository.GetTransfers().Should().BeEmpty();
            var charge = _repository.GetExpenses().Should().ContainSingle().Subject;
            charge.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
            charge.PaymentSourceAccount.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-14")]
    public async Task UnmarkStatementPaidAsync_WhenTheWriteFails_LeavesTheStatementPaidByItsTransfer()
    {
        var service = CreateCardStatementService();
        var statementId = await AddChargeAndGetStatementIdAsync(service);
        await service.MarkStatementPaidAsync(statementId, new MarkCardStatementPaidDTO { PaymentSourceBankId = BankId("Trading212") });
        _storage.FailWrites = true;

        var act = async () => await service.UnmarkStatementPaidAsync(statementId);

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            var statement = _repository.GetCardStatements().Single(s => s.Id == statementId);
            statement.IsPaid.Should().BeTrue();
            var payment = _repository.GetTransfers().Should().ContainSingle().Subject;
            statement.PaymentTransferId.Should().Be(payment.Id);
            payment.SourceAccount.Name.Should().Be("Trading212");
            payment.Amount.Should().Be(30m);
        }
    }

    private async Task<Guid> AddChargeAndGetStatementIdAsync(CardStatementService service)
    {
        var card = _repository.GetAccounts().Single(c => c.Name == "BarclaysPlatinumVisa8003");
        var mercado = _repository.GetCategories().Single(c => c.Name == "Mercado");
        await _repository.ApplyAndSaveAsync(() =>
        {
            _repository.AddExpense(Expense.Create(new DateOnly(2026, 7, 10), "Charge", 30m, mercado, null, card));
            _repository.AddCardStatement(CardStatement.Create(card, 2026, 7));
            return true;
        });

        return _repository.GetCardStatements().Single(s => s.CreditCard.Id == card.Id).Id;
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-10")]
    public async Task DeleteCategoryAsync_MovingToTheParent_WhenTheWriteFails_MovesAndDeletesNothing()
    {
        var gleison = _repository.GetCategories().Single(c => c.Name == "Gleison");
        var clothes = Category.Create("Clothes", parent: gleison);
        var bill = RecurringBill.Create(5, "Laundry", 20m, Area.UK, string.Empty, null, null);
        bill.MarkPaid(clothes.Id);
        await _repository.ApplyAndSaveAsync(() =>
        {
            _repository.AddCategory(clothes);
            _repository.AddCategory(Category.Create("Sportswear", parent: clothes));
            _repository.AddExpense(Expense.Create(July1, "Shirt", 30m, clothes, _repository.GetAccounts().Single(a => a.Name == "Chase"), null));
            _repository.AddRecurringBill(bill);
            return true;
        });
        var service = new CategoryService(_repository, _tracer, NullLogger<CategoryService>.Instance);
        _storage.FailWrites = true;

        var act = async () => await service.DeleteCategoryAsync(clothes.Id, moveToParent: true);

        await act.Should().ThrowAsync<IOException>();
        using (new AssertionScope())
        {
            _repository.GetExpenses().Should().ContainSingle().Which.Category.Path.Should().Be("Gleison › Clothes");
            _repository.GetCategories().Single(c => c.Name == "Sportswear").Path.Should().Be("Gleison › Clothes › Sportswear");
            _repository.GetRecurringBills().Should().ContainSingle().Which.LastPaidCategoryId.Should().Be(clothes.Id);
            _tracer.ShouldHaveFailedSpan<IOException>("CashFlow.CategoryService.DeleteCategory");
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-12")]
    public async Task UpdateExpenseAsync_RefusedAfterTheDetailsChanged_KeepsTheRefundAndItsChoice()
    {
        var card = _repository.GetAccounts().Single(c => c.Name == "BarclaysPlatinumVisa8003");
        var mercado = _repository.GetCategories().Single(c => c.Name == "Mercado");
        var refund = Expense.Create(new DateOnly(2026, 7, 10), "Refund", -30m, mercado, null, card);
        await _repository.ApplyAndSaveAsync(() =>
        {
            card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));
            refund.DecideRefund([RefundTarget.ForCardCredit(30m)]);
            _repository.AddExpense(refund);
            return true;
        });
        var service = new ExpenseService(
            _repository, TestClock.At(), _tracer, NullLogger<ExpenseService>.Instance, new FakeCreditCardCalendarSyncService());

        var act = async () => await service.UpdateExpenseAsync(refund.Id, new ExpenseUpdateDTO
        {
            Date = refund.Date,
            Description = "Refund",
            Value = -20m,
            CategoryId = mercado.Id,
            CreditCardId = card.Id,
            RoundUpAmount = 0.50m
        });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Round-up only applies to an expense paid directly from a bank*");
        using (new AssertionScope())
        {
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
            var stored = _repository.GetExpenses().Should().ContainSingle().Subject;
            stored.Value.Should().Be(-30m);
            stored.RefundTargets.Should().Equal(RefundTarget.ForCardCredit(30m));
        }
    }
}
