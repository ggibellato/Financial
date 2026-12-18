using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class PotsServiceTests
{
    private static readonly DateOnly Date = new(2026, 10, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly FakeCreditCardCalendarSyncService _calendarSync = new();
    private readonly Account _card = TestAccounts.CreditCard("Barclaycard");
    private readonly PotsService _sut;

    public PotsServiceTests()
    {
        _repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultPots: true, seedDefaultCategories: true);
        Reserva.SetCategory(CategoryNamed("Reserva"));
        _repository.Accounts.Add(_card);
        _repository.PotTransactions.Add(PotTransaction.Create(PotNamed("Investimento"), 100m, new DateOnly(2026, 1, 1), "Seed"));
        _sut = new PotsService(_repository, _calendarSync, TestClock.At(), _tracer, NullLogger<PotsService>.Instance);
    }

    private Account Reserva => _repository.EnsureReserva();

    private Pot PotNamed(string name) => _repository.ReservaPots.First(pot => pot.Name == name);

    private Category CategoryNamed(string name) => _repository.Categories.First(category => category.Name == name);

    private Account Bank(string name) => _repository.Accounts.First(account => account.Name == name);

    private PotWithdrawalRequestDTO Withdrawal(
        decimal amount = 30m,
        bool withBank = true,
        bool confirmed = false,
        DateOnly? date = null,
        string pot = "Investimento",
        bool? withCategory = null,
        Guid? bankId = null,
        Guid? categoryId = null,
        string description = "Dentist",
        decimal? roundUpAmount = null) => new()
    {
        PotId = PotNamed(pot).Id,
        Amount = amount,
        Date = date ?? Date,
        Description = description,
        BankId = withBank ? bankId ?? Bank("Chase").Id : null,
        CategoryId = withCategory ?? withBank ? categoryId ?? CategoryNamed("Saude").Id : null,
        Confirmed = confirmed,
        RoundUpAmount = roundUpAmount
    };

    private PotDepositRequestDTO Deposit(
        decimal amount = 100m, string? pot = null, DateOnly? date = null, (string Bank, decimal Amount)[]? lines = null, string description = "Ramsay bonus") => new()
    {
        Amount = amount,
        Date = date ?? Date,
        Description = description,
        PotId = pot is null ? null : PotNamed(pot).Id,
        FundingLines = (lines ?? []).Select(line => new FundingLineDTO { BankId = Bank(line.Bank).Id, Amount = line.Amount }).ToList()
    };

    private Expense AddUnrelatedExpense()
    {
        var expense = Expense.Create(Date, "Groceries", 12m, CategoryNamed("Mercado"), Bank("Chase"), creditCard: null);
        _repository.Expenses.Add(expense);
        return expense;
    }

    [Fact]
    public async Task WithdrawAsync_ThroughABank_SavesTheLinkedRecordsAndReturnsTheOperation()
    {
        var result = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        using (new AssertionScope())
        {
            result.Kind.Should().Be("Withdrawal");
            result.PotsAccountId.Should().Be(Reserva.Id);
            result.PotId.Should().Be(PotNamed("Investimento").Id);
            result.Amount.Should().Be(30m);
            result.Date.Should().Be(Date);
            result.Description.Should().Be("Dentist");
            result.BankId.Should().Be(Bank("Chase").Id);
            result.CategoryId.Should().Be(CategoryNamed("Saude").Id);
            result.IncomeId.Should().BeNull();
            _repository.PotTransactions.Should().ContainSingle(m => m.OperationId == result.OperationId && m.Amount == -30m);
            _repository.Expenses.Where(e => e.OperationId == result.OperationId).Select(e => (e.Category.Name, e.Value))
                .Should().BeEquivalentTo([("Reserva", -30m), ("Saude", 30m)]);
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.Withdraw").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.OperationId.ToString());
        }
    }

    [Fact]
    public async Task WithdrawAsync_WithoutABank_SavesOnlyTheMovement()
    {
        var result = await _sut.WithdrawAsync(Reserva.Id, Withdrawal(withBank: false));

        using (new AssertionScope())
        {
            result.BankId.Should().BeNull();
            result.CategoryId.Should().BeNull();
            _repository.PotTransactions.Should().ContainSingle(m => m.OperationId == result.OperationId);
            _repository.Expenses.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task WithdrawAsync_OverdraftWithoutConfirmation_ThrowsAndSavesNothing()
    {
        var act = async () => await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 150m));

        using (new AssertionScope())
        {
            var overdraft = (await act.Should().ThrowAsync<OverdraftConfirmationRequiredException>()
                .WithMessage("This withdrawal exceeds Investimento's balance of 100.00. Set confirmed=true to proceed.")).Which;
            overdraft.PotName.Should().Be("Investimento");
            overdraft.Balance.Should().Be(100m);
            _repository.PotTransactions.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<OverdraftConfirmationRequiredException>("CashFlow.PotsService.Withdraw");
        }
    }

    [Fact]
    public async Task WithdrawAsync_ExactlyTheBalanceWithoutConfirmation_Saves()
    {
        var result = await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 100m));

        result.Amount.Should().Be(100m);
    }

    [Fact]
    public async Task WithdrawAsync_OverdraftConfirmed_Saves()
    {
        var result = await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 150m, confirmed: true));

        result.Amount.Should().Be(150m);
    }

    [Fact]
    public async Task WithdrawAsync_FutureDate_Throws()
    {
        var act = async () => await _sut.WithdrawAsync(Reserva.Id, Withdrawal(date: TestClock.Today.AddDays(1)));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Date must not be in the future.");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Withdraw");
        }
    }

    [Fact]
    public async Task WithdrawAsync_AccountWithoutPots_ThrowsNotFound()
    {
        var act = async () => await _sut.WithdrawAsync(Bank("Chase").Id, Withdrawal());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.Withdraw");
        }
    }

    private async Task ShouldRefuseAndSaveNothing(PotWithdrawalRequestDTO request, string message)
    {
        var act = async () => await _sut.WithdrawAsync(Reserva.Id, request);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
            _repository.Expenses.Should().BeEmpty();
            _repository.PotTransactions.Should().ContainSingle();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Withdraw");
        }
    }

    [Fact]
    public async Task WithdrawAsync_ZeroAmountFromAnOverdrawnPot_ThrowsTheAmountErrorNotTheOverdraft()
    {
        _repository.PotTransactions.Add(PotTransaction.Create(PotNamed("Investimento"), -200m, new DateOnly(2026, 1, 2), "Seed"));

        var act = async () => await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 0m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Amount must be greater than zero.");
    }

    [Fact]
    public async Task WithdrawAsync_BlankDescription_Throws() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(description: "   "), "*Description is required*");

    [Fact]
    public async Task WithdrawAsync_DescriptionTooLong_Throws() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(description: new string('x', 201)), "*must not exceed*");

    [Fact]
    public async Task WithdrawAsync_BankWithoutCategory_Throws() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(withCategory: false), "*Category is required when a bank is selected*");

    [Fact]
    public async Task WithdrawAsync_CategoryWithoutBank_Throws() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(withBank: false, withCategory: true), "A bank or credit card is required when an expense category is given.");

    [Fact]
    public async Task WithdrawAsync_UnknownBank_Throws() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(bankId: Guid.NewGuid()), "*Payment source*not recognized*");

    [Fact]
    public async Task WithdrawAsync_UnknownCategory_Throws() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(categoryId: Guid.NewGuid()), "*Category*not recognized*");

    [Fact]
    public async Task WithdrawAsync_InactiveCategory_Throws()
    {
        var inactive = Category.Create("Old", isActive: false);
        _repository.Categories.Add(inactive);

        await ShouldRefuseAndSaveNothing(Withdrawal(categoryId: inactive.Id), "*inactive*");
    }

    [Fact]
    public async Task WithdrawAsync_InvestmentCategory_Throws()
    {
        var investment = Category.Create("Investimentos", isInvestment: true);
        _repository.Categories.Add(investment);

        await ShouldRefuseAndSaveNothing(Withdrawal(categoryId: investment.Id), "*cannot be used for a withdrawal expense*");
    }

    [Fact]
    [Trait("AC", "P60-F09-pots-template-and-reserva-migration-04")]
    public async Task WithdrawAsync_AfterRenamingThePotsAccountsCategory_BooksTheBankExpenseInIt()
    {
        var reservaCategory = Reserva.Category!;
        reservaCategory.Update("Savings", active: true, isInvestment: false, isTithe: false);

        await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        _repository.Expenses.Should().ContainSingle(e => e.Category == reservaCategory && e.Value == -30m);
    }

    [Fact]
    public async Task WithdrawAsync_PotsAccountsCategoryInactive_StillSucceeds()
    {
        var reservaCategory = Reserva.Category!;
        reservaCategory.Update(reservaCategory.Name, active: false, isInvestment: false, isTithe: false);

        await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        _repository.Expenses.Should().HaveCount(2);
    }

    [Fact]
    public async Task WithdrawAsync_WhenTheSaveFails_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextSave = true;

        var act = async () => await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.PotsService.Withdraw");
    }

    [Fact]
    public async Task WithdrawAsync_Failure_LogsNoDescriptionOrExceptionMessage()
    {
        var logger = new RecordingLogger<PotsService>();
        var sut = new PotsService(_repository, _calendarSync, TestClock.At(), _tracer, logger);

        var act = async () => await sut.WithdrawAsync(Reserva.Id, Withdrawal(withCategory: false, description: "Secret dentist"));

        await act.Should().ThrowAsync<ArgumentException>();
        logger.Entries.Should().Contain(e => e.Message == "Withdraw started");
        logger.Entries.Should().OnlyContain(e => !e.Message.Contains("Secret dentist") && !e.Message.Contains("Category is required"));
    }

    [Fact]
    public async Task GetOperation_SavedWithdrawal_ReturnsItsFormValues()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        var result = _sut.GetOperation(created.OperationId);

        result.Should().BeEquivalentTo(created);
        _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.GetOperation").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(created.OperationId.ToString());
    }

    [Fact]
    public void GetOperation_UnknownId_ThrowsNotFound()
    {
        var act = () => _sut.GetOperation(Guid.NewGuid());

        using (new AssertionScope())
        {
            act.Should().Throw<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.GetOperation");
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_ChangedValues_RebuildsEveryRecordUnderTheSameIdInOneSave()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());
        var unrelated = AddUnrelatedExpense();

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, new PotWithdrawalRequestDTO
        {
            PotId = PotNamed("Investimento").Id,
            Amount = 45m,
            Date = new DateOnly(2026, 9, 30),
            Description = "Optician",
            BankId = Bank("Barclays").Id,
            CategoryId = CategoryNamed("Familia").Id
        });

        using (new AssertionScope())
        {
            result.OperationId.Should().Be(created.OperationId);
            result.Amount.Should().Be(45m);
            result.BankId.Should().Be(Bank("Barclays").Id);
            _repository.PotTransactions.Where(m => m.OperationId == created.OperationId).Select(m => (m.Amount, m.Description, m.Date))
                .Should().Equal((-45m, "Optician", new DateOnly(2026, 9, 30)));
            _repository.Expenses.Where(e => e.OperationId == created.OperationId).Select(e => (e.Category.Name, e.Value, e.PaymentSourceAccount!.Name))
                .Should().BeEquivalentTo([("Reserva", -45m, "Barclays"), ("Familia", 45m, "Barclays")]);
            _repository.Expenses.Should().Contain(unrelated).And.HaveCount(3);
            _repository.SaveChangesCallCount.Should().Be(2);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.UpdateWithdrawal").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(created.OperationId.ToString());
        }
    }

    [Fact]
    public async Task WithdrawAsync_WithARoundUp_RecordsItOnTheSpendOnlyAndReturnsIt()
    {
        var result = await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 30.30m, roundUpAmount: 0.70m));

        using (new AssertionScope())
        {
            result.RoundUpAmount.Should().Be(0.70m);
            _repository.PotTransactions.Should().ContainSingle(movement => movement.OperationId == result.OperationId && movement.Amount == -30.30m);
            _repository.Expenses.Where(expense => expense.OperationId == result.OperationId).Select(expense => (expense.Category.Name, expense.Value, expense.RoundUpAmount))
                .Should().BeEquivalentTo([("Reserva", -30.30m, (decimal?)null), ("Saude", 30.30m, (decimal?)0.70m)]);
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_ChangesTheRoundUp()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 30.30m, roundUpAmount: 0.70m));

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, Withdrawal(amount: 30.30m, roundUpAmount: 0m));

        using (new AssertionScope())
        {
            result.RoundUpAmount.Should().Be(0m);
            _repository.Expenses.Single(expense => expense.OperationId == created.OperationId && expense.Value > 0).RoundUpAmount.Should().Be(0m);
        }
    }

    [Fact]
    public async Task WithdrawAsync_RoundUpOnABankWithoutRoundUp_ThrowsAndSavesNothing() =>
        await ShouldRefuseAndSaveNothing(Withdrawal(bankId: Bank("Barclays").Id, roundUpAmount: 0.5m), "Bank 'Barclays' does not support round-up.");

    [Fact]
    public async Task UpdateWithdrawalAsync_RemovingTheBank_LeavesOnlyTheMovement()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, Withdrawal(withBank: false));

        using (new AssertionScope())
        {
            _repository.PotTransactions.Should().ContainSingle(m => m.OperationId == created.OperationId);
            _repository.Expenses.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_OverdraftCheck_DoesNotCountTheOperationItself()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal(amount: 80m));

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, Withdrawal(amount: 90m));

        result.Amount.Should().Be(90m);
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_OverdraftWithoutConfirmation_ThrowsAndKeepsTheRecords()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        var act = async () => await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, Withdrawal(amount: 101m));

        using (new AssertionScope())
        {
            (await act.Should().ThrowAsync<OverdraftConfirmationRequiredException>()).Which.Balance.Should().Be(100m);
            _repository.PotTransactions.Should().ContainSingle(m => m.OperationId == created.OperationId && m.Amount == -30m);
            _repository.Expenses.Should().HaveCount(2);
            _tracer.ShouldHaveFailedSpan<OverdraftConfirmationRequiredException>("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_UnderAnotherAccount_ThrowsNotFound()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());
        var other = TestAccounts.Pots("Holidays");
        _repository.Accounts.Add(other);

        var act = async () => await _sut.UpdateWithdrawalAsync(other.Id, created.OperationId, Withdrawal());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_ADeposit_ThrowsNotFound()
    {
        var operationId = Guid.NewGuid();
        _repository.PotTransactions.Add(PotTransaction.Create(PotNamed("HouseTreats"), 50m, Date, "Split", operationId: operationId));

        var act = async () => await _sut.UpdateWithdrawalAsync(Reserva.Id, operationId, Withdrawal());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    [Fact]
    public async Task DeleteOperationAsync_Withdrawal_RemovesEveryRecordInOneSave()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());
        var unrelated = AddUnrelatedExpense();

        await _sut.DeleteOperationAsync(created.OperationId);

        using (new AssertionScope())
        {
            _repository.PotTransactions.Should().ContainSingle().Which.Description.Should().Be("Seed");
            _repository.Expenses.Should().Equal(unrelated);
            _repository.SaveChangesCallCount.Should().Be(2);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.DeleteOperation").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(created.OperationId.ToString());
        }
    }

    [Fact]
    public async Task DeleteOperationAsync_AnIncomesDeposit_ThrowsConflictAndKeepsIt()
    {
        var operationId = Guid.NewGuid();
        var income = Income.Create(Date, IncomeSource.Create("Ariana", IncomeGroup.Salary, potsAccount: Reserva), null, 100m, Bank("Chase"), potsAccount: Reserva);
        _repository.PotTransactions.Add(PotTransaction.Create(PotNamed("HouseTreats"), 90m, Date, "Split", income, operationId));

        var act = async () => await _sut.DeleteOperationAsync(operationId);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<LinkedOperationConflictException>().WithMessage("This deposit belongs to an income; edit the income.");
            _repository.PotTransactions.Should().HaveCount(2);
            _tracer.ShouldHaveFailedSpan<LinkedOperationConflictException>("CashFlow.PotsService.DeleteOperation");
        }
    }

    private PotsUpdateDTO PotsUpdate(params PotUpdateDTO[] added) => new()
    {
        Pots =
        [
            .. Reserva.Pots!.Select(pot => new PotUpdateDTO
            {
                Id = pot.Id,
                Name = pot.Name,
                SplitPercentage = pot.SplitPercentage,
                IsActive = pot.IsActive
            }),
            .. added
        ]
    };

    [Fact]
    public async Task ReplacePotsAsync_ValidList_SavesOnceWithANewPot()
    {
        var existingCount = Reserva.Pots!.Count;

        await _sut.ReplacePotsAsync(Reserva.Id, PotsUpdate(new PotUpdateDTO { Name = "Holidays", SplitPercentage = 0m, IsActive = false }));

        using (new AssertionScope())
        {
            Reserva.Pots!.Should().HaveCount(existingCount + 1);
            PotNamed("Holidays").IsActive.Should().BeFalse();
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.ReplacePots").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(Reserva.Id.ToString());
        }
    }

    [Fact]
    public async Task ReplacePotsAsync_TotalNot100_ThrowsAndSavesNothing()
    {
        var act = async () => await _sut.ReplacePotsAsync(Reserva.Id, PotsUpdate(new PotUpdateDTO { Name = "Holidays", SplitPercentage = 5m, IsActive = true }));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Active pots must total 100% (now 105%).");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.ReplacePots");
        }
    }

    [Fact]
    public async Task ReplacePotsAsync_DuplicateName_ThrowsConflictAndSavesNothing()
    {
        var act = async () => await _sut.ReplacePotsAsync(Reserva.Id, PotsUpdate(new PotUpdateDTO { Name = "INVESTIMENTO", SplitPercentage = 0m, IsActive = false }));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<DuplicateNameException>().WithMessage("A pot named \"Investimento\" already exists.");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<DuplicateNameException>("CashFlow.PotsService.ReplacePots");
        }
    }

    [Fact]
    public async Task ReplacePotsAsync_AccountWithoutPots_ThrowsNotFound()
    {
        var act = async () => await _sut.ReplacePotsAsync(Bank("Chase").Id, PotsUpdate());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.ReplacePots");
        }
    }

    [Fact]
    public async Task DeleteOperationAsync_UnknownId_ThrowsNotFound()
    {
        var act = async () => await _sut.DeleteOperationAsync(Guid.NewGuid());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.DeleteOperation");
        }
    }

    [Fact]
    public async Task DepositAsync_IntoActivePotsWithFundingLines_SavesTheLinkedRecordsAndReturnsTheOperation()
    {
        var result = await _sut.DepositAsync(Reserva.Id, Deposit(lines: [("Chase", 85m), ("Barclays", 15m)]));

        using (new AssertionScope())
        {
            result.Kind.Should().Be("Deposit");
            result.Into.Should().Be("ActivePots");
            result.PotId.Should().BeNull();
            result.Amount.Should().Be(100m);
            result.Description.Should().Be("Ramsay bonus");
            result.FundingLines.Select(line => (line.BankId, line.Amount))
                .Should().Equal((Bank("Chase").Id, 85m), (Bank("Barclays").Id, 15m));
            _repository.PotTransactions.Where(m => m.OperationId == result.OperationId).Select(m => (m.Pot.Name, m.Amount))
                .Should().Equal(("Investimento", 33.33m), ("HouseTreats", 33.33m), ("Ariana", 16.67m), ("Gleison", 16.67m));
            _repository.Expenses.Where(e => e.OperationId == result.OperationId).Select(e => (e.Category.Name, e.Value, e.PaymentSourceAccount!.Name))
                .Should().Equal(("Reserva", 85m, "Chase"), ("Reserva", 15m, "Barclays"));
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.Deposit").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.OperationId.ToString());
        }
    }

    [Fact]
    public async Task DepositAsync_IntoOnePotWithoutLines_CreditsOnlyThatPot()
    {
        var result = await _sut.DepositAsync(Reserva.Id, Deposit(amount: 40m, pot: "Ariana"));

        using (new AssertionScope())
        {
            result.Into.Should().Be("OnePot");
            result.PotId.Should().Be(PotNamed("Ariana").Id);
            result.FundingLines.Should().BeEmpty();
            _repository.PotTransactions.Should().ContainSingle(m => m.OperationId == result.OperationId && m.Pot == PotNamed("Ariana") && m.Amount == 40m);
            _repository.Expenses.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task DepositAsync_LinesNotAddingUp_ThrowsAndSavesNothing()
    {
        var act = async () => await _sut.DepositAsync(Reserva.Id, Deposit(lines: [("Chase", 80m)]));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Funding lines must add up to £100.00.");
            _repository.PotTransactions.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Deposit");
        }
    }

    [Fact]
    public async Task DepositAsync_UnknownFundingBank_Throws()
    {
        var request = Deposit();
        var act = async () => await _sut.DepositAsync(Reserva.Id, new PotDepositRequestDTO
        {
            Amount = request.Amount,
            Date = request.Date,
            Description = request.Description,
            FundingLines = [new FundingLineDTO { BankId = Guid.NewGuid(), Amount = 100m }]
        });

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Payment source '*' is not recognized.");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Deposit");
        }
    }

    [Fact]
    public async Task DepositAsync_FromAnInactiveBank_Throws()
    {
        var closed = TestAccounts.Bank("Closed", isActive: false);
        _repository.Accounts.Add(closed);

        var act = async () => await _sut.DepositAsync(Reserva.Id, Deposit(lines: [("Closed", 100m)]));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Deposit");
        }
    }

    [Fact]
    public async Task DepositAsync_PotOfAnotherAccount_Throws()
    {
        var other = TestAccounts.Pots("Holidays");
        var foreignPot = Pot.Create("Trip", 100m);
        other.AddPot(foreignPot);
        _repository.Accounts.Add(other);
        var request = Deposit();

        var act = async () => await _sut.DepositAsync(Reserva.Id, new PotDepositRequestDTO
        {
            Amount = request.Amount,
            Date = request.Date,
            Description = request.Description,
            PotId = foreignPot.Id
        });

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("That pot isn't in Reserva.");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Deposit");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DepositAsync_MissingDescription_ThrowsAndSavesNothing(string? description)
    {
        var act = async () => await _sut.DepositAsync(Reserva.Id, Deposit(description: description!));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Description is required.");
            _repository.PotTransactions.Should().ContainSingle();
        }
    }

    [Fact]
    public async Task DepositAsync_WhenTheSaveFails_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextSave = true;

        var act = async () => await _sut.DepositAsync(Reserva.Id, Deposit());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.PotsService.Deposit");
    }

    [Fact]
    public async Task DepositAsync_FutureDate_Throws()
    {
        var act = async () => await _sut.DepositAsync(Reserva.Id, Deposit(date: TestClock.Today.AddDays(1)));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Date must not be in the future.");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.Deposit");
        }
    }

    [Fact]
    public async Task DepositAsync_AccountWithoutPots_ThrowsNotFound()
    {
        var act = async () => await _sut.DepositAsync(Bank("Chase").Id, Deposit());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.Deposit");
        }
    }

    [Fact]
    public async Task UpdateDepositAsync_ChangedValues_RebuildsEveryRecordUnderTheSameIdInOneSave()
    {
        var created = await _sut.DepositAsync(Reserva.Id, Deposit(lines: [("Chase", 100m)]));
        var unrelated = AddUnrelatedExpense();

        var result = await _sut.UpdateDepositAsync(Reserva.Id, created.OperationId, Deposit(amount: 60m, pot: "Gleison", lines: [("Barclays", 60m)]));

        using (new AssertionScope())
        {
            result.OperationId.Should().Be(created.OperationId);
            result.Into.Should().Be("OnePot");
            result.Amount.Should().Be(60m);
            _repository.PotTransactions.Where(m => m.OperationId == created.OperationId).Select(m => (m.Pot.Name, m.Amount))
                .Should().Equal(("Gleison", 60m));
            _repository.Expenses.Where(e => e.OperationId == created.OperationId).Select(e => (e.Value, e.PaymentSourceAccount!.Name))
                .Should().Equal((60m, "Barclays"));
            _repository.Expenses.Should().Contain(unrelated).And.HaveCount(2);
            _repository.SaveChangesCallCount.Should().Be(2);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.UpdateDeposit").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(created.OperationId.ToString());
        }
    }

    [Fact]
    public async Task UpdateDepositAsync_AWithdrawal_ThrowsNotFound()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, Withdrawal());

        var act = async () => await _sut.UpdateDepositAsync(Reserva.Id, created.OperationId, Deposit());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _repository.Expenses.Should().HaveCount(2);
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.UpdateDeposit");
        }
    }

    [Fact]
    public async Task UpdateDepositAsync_UnderAnotherAccount_ThrowsNotFound()
    {
        var created = await _sut.DepositAsync(Reserva.Id, Deposit());
        var other = TestAccounts.Pots("Holidays");
        _repository.Accounts.Add(other);

        var act = async () => await _sut.UpdateDepositAsync(other.Id, created.OperationId, Deposit());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.UpdateDeposit");
        }
    }

    [Fact]
    public async Task UpdateDepositAsync_AnIncomesDeposit_ThrowsConflictAndKeepsIt()
    {
        var operationId = Guid.NewGuid();
        var income = Income.Create(Date, IncomeSource.Create("Ariana", IncomeGroup.Salary, potsAccount: Reserva), null, 100m, Bank("Chase"), potsAccount: Reserva);
        _repository.PotTransactions.Add(PotTransaction.Create(PotNamed("HouseTreats"), 90m, Date, "Split", income, operationId));

        var act = async () => await _sut.UpdateDepositAsync(Reserva.Id, operationId, Deposit());

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<LinkedOperationConflictException>().WithMessage("This deposit belongs to an income; edit the income.");
            _repository.PotTransactions.Should().HaveCount(2);
            _tracer.ShouldHaveFailedSpan<LinkedOperationConflictException>("CashFlow.PotsService.UpdateDeposit");
        }
    }

    [Fact]
    public void GetPots_BalanceAtMonthEnd_CountsMovementsUpToTheLastDayOnly()
    {
        var investimento = PotNamed("Investimento");
        _repository.PotTransactions.Add(PotTransaction.Create(investimento, 50m, new DateOnly(2026, 2, 28), "Last day"));
        _repository.PotTransactions.Add(PotTransaction.Create(investimento, -30m, new DateOnly(2026, 2, 1), "Withdrawal"));
        _repository.PotTransactions.Add(PotTransaction.Create(investimento, 1000m, new DateOnly(2026, 3, 1), "Next month"));
        _repository.PotTransactions.Add(PotTransaction.Create(PotNamed("HouseTreats"), 10m, new DateOnly(2026, 1, 15), "Other pot"));

        var result = _sut.GetPots(Reserva.Id, 2026, 2);

        using (new AssertionScope())
        {
            result.PotsAccountId.Should().Be(Reserva.Id);
            result.Currency.Should().Be("GBP");
            result.Total.Should().Be(130m);
            result.Pots.Single(pot => pot.Id == investimento.Id).Balance.Should().Be(120m);
            result.Pots.Single(pot => pot.Name == "HouseTreats").Balance.Should().Be(10m);
            result.Pots.Single(pot => pot.Name == "Ariana").Balance.Should().Be(0m);
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.GetPots").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(Reserva.Id.ToString());
        }
    }

    [Fact]
    public void GetPots_MixedActivity_OrdersByNameWithInactiveAfterActive()
    {
        Reserva.AddPot(Pot.Create("Aardvark", 0m, isActive: false));
        Reserva.AddPot(Pot.Create("zebra", 0m));
        Reserva.AddPot(Pot.Create("beta", 0m));

        var names = _sut.GetPots(Reserva.Id, 2026, 2).Pots.Select(pot => pot.Name).ToList();

        names.Should().Equal("Ariana", "beta", "Gleison", "HouseTreats", "Investimento", "zebra", "Aardvark");
    }

    [Fact]
    public void GetPots_InactivePot_KeepsItsSplitAndBalance()
    {
        var holidays = Pot.Create("Holidays", 0m, isActive: false);
        Reserva.AddPot(holidays);
        _repository.PotTransactions.Add(PotTransaction.Create(holidays, 75m, new DateOnly(2026, 1, 1), "Old"));

        var row = _sut.GetPots(Reserva.Id, 2026, 2).Pots.Single(pot => pot.Id == holidays.Id);

        using (new AssertionScope())
        {
            row.IsActive.Should().BeFalse();
            row.SplitPercentage.Should().Be(0m);
            row.Balance.Should().Be(75m);
        }
    }

    [Fact]
    public void GetPots_AccountWithoutPots_ThrowsNotFoundAndRecordsFailedSpan()
    {
        var act = () => _sut.GetPots(Bank("Chase").Id, 2026, 2);

        using (new AssertionScope())
        {
            act.Should().Throw<KeyNotFoundException>();
            _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.PotsService.GetPots");
        }
    }

    [Fact]
    public void GetPots_InvalidMonth_ThrowsArgumentOutOfRangeAndRecordsFailedSpan()
    {
        var act = () => _sut.GetPots(Reserva.Id, 2026, 13);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentOutOfRangeException>();
            _tracer.ShouldHaveFailedSpan<ArgumentOutOfRangeException>("CashFlow.PotsService.GetPots");
        }
    }

    private PotWithdrawalRequestDTO CardWithdrawal(
        decimal amount = 30m,
        DateOnly? date = null,
        string pot = "Investimento",
        int? statementYear = 2026,
        int? statementMonth = 10,
        Guid? cardId = null,
        Guid? bankId = null,
        bool withCategory = true,
        bool withCard = true,
        string category = "Saude",
        string description = "Flights",
        decimal? roundUpAmount = null,
        bool isPending = false) => new()
    {
        PotId = PotNamed(pot).Id,
        Amount = amount,
        Date = date ?? Date,
        Description = description,
        BankId = bankId,
        CreditCardId = withCard ? cardId ?? _card.Id : null,
        StatementYear = statementYear,
        StatementMonth = statementMonth,
        CategoryId = withCategory ? CategoryNamed(category).Id : null,
        RoundUpAmount = roundUpAmount,
        IsPending = isPending
    };

    private List<Guid> OperationRecordIds(Guid operationId) =>
        _repository.Expenses.Where(expense => expense.OperationId == operationId).Select(expense => expense.Id)
            .Concat(_repository.PotTransactions.Where(movement => movement.OperationId == operationId).Select(movement => movement.Id))
            .ToList();

    private CardStatement PaidStatement(int year, int month)
    {
        var statement = CardStatement.Create(_card, year, month);
        statement.MarkPaidBy(Guid.NewGuid());
        _repository.CardStatements.Add(statement);
        return statement;
    }

    [Fact]
    public async Task WithdrawAsync_ByCard_SavesTheMovementAndTheChargeAndReturnsAPendingOperation()
    {
        var result = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(statementMonth: 11));

        var charge = _repository.Expenses.Single();
        using (new AssertionScope())
        {
            charge.CreditCard.Should().BeSameAs(_card);
            charge.PaymentSourceAccount.Should().BeNull();
            charge.Value.Should().Be(30m);
            charge.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
            charge.OperationId.Should().Be(result.OperationId);
            _repository.PotTransactions.Should().ContainSingle(transaction => transaction.OperationId == result.OperationId && transaction.Amount == -30m);
            result.BankId.Should().BeNull();
            result.CreditCardId.Should().Be(_card.Id);
            result.StatementYear.Should().Be(2026);
            result.StatementMonth.Should().Be(11);
            result.InvestmentWithdrawal.Should().Be("Pending");
        }
    }

    [Fact]
    public async Task WithdrawAsync_ByCardWithoutAStatement_UsesTheExpenseMonth()
    {
        await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(date: new DateOnly(2026, 10, 4), statementYear: null, statementMonth: null));

        _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 10, 1));
    }

    [Fact]
    public async Task WithdrawAsync_ByCardWithClosingDay3_DefaultsToTheNextStatementAfterDay3()
    {
        _card.SetStatementSchedule(StatementSchedule.Create(3, null));

        await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(date: new DateOnly(2026, 10, 4), statementYear: null, statementMonth: null));

        _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
    }

    [Fact]
    public async Task WithdrawAsync_ByCard_CreatesTheStatementAndTriggersTheCalendarSync()
    {
        await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(statementMonth: 11));

        using (new AssertionScope())
        {
            _repository.CardStatements.Should().ContainSingle(statement => statement.IsFor(_card.Id, 2026, 11));
            _calendarSync.InvoiceChecks.Should().Equal((_card.Id, new DateOnly(2026, 11, 1)));
        }
    }

    [Fact]
    public async Task WithdrawAsync_BankAndCard_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(bankId: Bank("Chase").Id), "Choose a bank or a credit card, not both.");

    [Fact]
    public async Task WithdrawAsync_StatementWithoutCard_Throws() =>
        await ShouldRefuseAndSaveNothing(
            CardWithdrawal(withCard: false), "A statement month is only used when paying by card.");

    [Theory]
    [InlineData(2026, null)]
    [InlineData(null, 10)]
    [InlineData(2026, 13)]
    [InlineData(2026, 0)]
    [InlineData(0, 10)]
    public async Task WithdrawAsync_HalfOrInvalidStatementMonth_Throws(int? year, int? month) =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(statementYear: year, statementMonth: month), "The statement month is not a valid month.");

    [Fact]
    public async Task WithdrawAsync_CardWithoutCategory_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(withCategory: false), "Category is required when a credit card is selected.");

    [Fact]
    public async Task WithdrawAsync_UnknownCard_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(cardId: Guid.NewGuid()), "Credit card '*' is not recognized.");

    [Fact]
    public async Task WithdrawAsync_InactiveCard_Throws()
    {
        var inactive = TestAccounts.CreditCard("Old card", isActive: false);
        _repository.Accounts.Add(inactive);

        await ShouldRefuseAndSaveNothing(CardWithdrawal(cardId: inactive.Id), "*inactive*");
    }

    private Account TrackedCard()
    {
        var paypal = TestAccounts.CreditCard("PayPal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        _repository.Accounts.Add(paypal);
        return paypal;
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-01")]
    public async Task Withdraw_OnATrackedCard_IsSavedOnTheChosenStatementWithNoOffer()
    {
        var paypal = TrackedCard();

        var result = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(amount: 100m, cardId: paypal.Id, statementMonth: 11));

        var charge = _repository.Expenses.Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            charge.CreditCard.Should().BeSameAs(paypal);
            charge.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
            charge.OfferEndDate.Should().BeNull();
            result.InvestmentWithdrawal.Should().Be("Pending");
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-01")]
    public async Task Withdraw_OnATrackedCard_AfterAChangeOfCard()
    {
        var paypal = TrackedCard();
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, CardWithdrawal(cardId: paypal.Id));

        using (new AssertionScope())
        {
            result.CreditCardId.Should().Be(paypal.Id);
            _repository.Expenses.Should().ContainSingle().Which.CreditCard.Should().BeSameAs(paypal);
        }
    }

    [Fact]
    public async Task Withdraw_OnATrackedCard_CanBeEditedMovedToABankAndDeleted()
    {
        var edited = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        var deleted = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(description: "Hotel"));
        _card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));

        var sameCard = await _sut.UpdateWithdrawalAsync(Reserva.Id, edited.OperationId, CardWithdrawal(amount: 25m));
        var throughBank = await _sut.UpdateWithdrawalAsync(Reserva.Id, edited.OperationId, Withdrawal());
        await _sut.DeleteOperationAsync(deleted.OperationId);

        using (new AssertionScope())
        {
            sameCard.Amount.Should().Be(25m);
            sameCard.CreditCardId.Should().Be(_card.Id);
            throughBank.CreditCardId.Should().BeNull();
            OperationRecordIds(deleted.OperationId).Should().BeEmpty();
        }
    }

    [Fact]
    public async Task WithdrawAsync_PendingOnACardThatTracksPendingCharges_SavesAPendingChargeAndLeavesThePotUnchanged()
    {
        _card.SetTracksPendingCharges(true);

        var result = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(isPending: true));

        using (new AssertionScope())
        {
            _repository.Expenses.Single().IsPending.Should().BeTrue();
            _repository.PotTransactions.Should().ContainSingle(transaction => transaction.OperationId == result.OperationId && transaction.Amount == -30m);
            result.IsPending.Should().BeTrue();
            result.InvestmentWithdrawal.Should().Be("Pending");
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_PendingWithdrawalSavedAsNotPending_ConfirmsTheCharge()
    {
        _card.SetTracksPendingCharges(true);
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(isPending: true));

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, CardWithdrawal());

        using (new AssertionScope())
        {
            _repository.Expenses.Single().IsPending.Should().BeFalse();
            result.IsPending.Should().BeFalse();
        }
    }

    [Fact]
    public async Task WithdrawAsync_PendingOnACardThatDoesNotTrackPendingCharges_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(isPending: true), "This card doesn't track pending charges.");

    [Fact]
    public async Task WithdrawAsync_PendingWithoutACard_Throws() =>
        await ShouldRefuseAndSaveNothing(
            CardWithdrawal(withCard: false, bankId: Bank("Chase").Id, statementYear: null, statementMonth: null, isPending: true),
            "Only an unpaid card charge can be pending.");

    [Fact]
    public async Task WithdrawAsync_AccountThatIsNotACard_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(cardId: Bank("Chase").Id), "Credit card '*' is not recognized.");

    [Fact]
    public async Task WithdrawAsync_ExcludedCategoryByCard_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(category: "Reserva"), "*cannot be used for a withdrawal expense*");

    [Fact]
    public async Task WithdrawAsync_PaidStatement_Throws()
    {
        PaidStatement(2026, 10);

        await ShouldRefuseAndSaveNothing(CardWithdrawal(), "This statement is already paid; choose a later month.");
    }

    [Fact]
    public async Task WithdrawAsync_StatementBeforeTheExpenseMonth_Throws() =>
        await ShouldRefuseAndSaveNothing(CardWithdrawal(statementMonth: 9), "The statement can't be before the expense date.");

    [Fact]
    public async Task UpdateWithdrawalAsync_Unlocked_SwitchesFromCardToBankAndBack()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());

        var throughBank = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, Withdrawal());
        var bankExpenses = _repository.Expenses.ToList();
        var byCard = await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, CardWithdrawal(statementMonth: 12));

        using (new AssertionScope())
        {
            throughBank.BankId.Should().Be(Bank("Chase").Id);
            throughBank.CreditCardId.Should().BeNull();
            bankExpenses.Should().HaveCount(2).And.OnlyContain(expense => expense.CreditCard == null);
            byCard.CreditCardId.Should().Be(_card.Id);
            byCard.StatementMonth.Should().Be(12);
            _repository.Expenses.Should().ContainSingle(expense => expense.CreditCard == _card && expense.InvoiceDate == new DateOnly(2026, 12, 1));
            _calendarSync.InvoiceChecks.Should().Contain((_card.Id, new DateOnly(2026, 10, 1)));
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_LockedDescriptionAndCategory_UpdatesTheRecordsInPlace()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        var ids = OperationRecordIds(created.OperationId);
        PaidStatement(2026, 10);

        var result = await _sut.UpdateWithdrawalAsync(
            Reserva.Id, created.OperationId, CardWithdrawal(category: "Mercado", description: "Flights to Lisbon", statementYear: null, statementMonth: null));

        using (new AssertionScope())
        {
            OperationRecordIds(created.OperationId).Should().Equal(ids);
            result.Description.Should().Be("Flights to Lisbon");
            result.CategoryId.Should().Be(CategoryNamed("Mercado").Id);
            _repository.Expenses.Single().Description.Should().Be("Flights to Lisbon");
            _tracer.ShouldHaveSucceededSpan("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    public static TheoryData<string> LockedChanges => new() { "pot", "amount", "date", "card", "statement", "bank", "pending" };

    [Theory]
    [MemberData(nameof(LockedChanges))]
    public async Task UpdateWithdrawalAsync_LockedFieldChanged_ThrowsAndKeepsTheRecords(string field)
    {
        var otherCard = TestAccounts.CreditCard("Amex");
        _repository.Accounts.Add(otherCard);
        _card.SetTracksPendingCharges(true);
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        PaidStatement(2026, 10);
        var request = field switch
        {
            "pending" => CardWithdrawal(isPending: true),
            "pot" => CardWithdrawal(pot: "HouseTreats"),
            "amount" => CardWithdrawal(amount: 31m),
            "date" => CardWithdrawal(date: new DateOnly(2026, 10, 2)),
            "card" => CardWithdrawal(cardId: otherCard.Id),
            "statement" => CardWithdrawal(statementMonth: 11),
            _ => CardWithdrawal(withCard: false, bankId: Bank("Chase").Id, statementYear: null, statementMonth: null)
        };

        var act = async () => await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, request);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Unmark the statement paid to change this.");
            _repository.Expenses.Should().ContainSingle(expense => expense.CreditCard == _card && expense.Value == 30m);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    [Fact]
    public async Task UpdateWithdrawalAsync_LockedCardWithdrawalWithARoundUp_Throws()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        PaidStatement(2026, 10);

        var act = async () => await _sut.UpdateWithdrawalAsync(Reserva.Id, created.OperationId, CardWithdrawal(roundUpAmount: 0.5m));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Round-up only applies to a withdrawal paid from a bank.");
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    [Fact]
    public async Task DeleteOperationAsync_LockedCardWithdrawal_ThrowsAndKeepsTheRecords()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        PaidStatement(2026, 10);

        var act = async () => await _sut.DeleteOperationAsync(created.OperationId);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("Unmark the statement paid before deleting this withdrawal.");
            _repository.Expenses.Should().ContainSingle();
            _repository.PotTransactions.Should().Contain(transaction => transaction.OperationId == created.OperationId);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.DeleteOperation");
        }
    }

    [Fact]
    public async Task DeleteOperationAsync_UnpaidCardWithdrawal_RemovesBothRecordsAndTriggersTheCalendarSync()
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        _calendarSync.InvoiceChecks.Clear();

        await _sut.DeleteOperationAsync(created.OperationId);

        using (new AssertionScope())
        {
            _repository.Expenses.Should().BeEmpty();
            _repository.PotTransactions.Should().NotContain(transaction => transaction.OperationId == created.OperationId);
            _calendarSync.InvoiceChecks.Should().Equal((_card.Id, new DateOnly(2026, 10, 1)));
        }
    }

    private const string PaidByCardPaymentMessage = "This pot withdrawal is paid. Change or delete its card payment first.";
    private static readonly DateOnly TrackedPaymentDate = new(2026, 10, 2);

    private async Task<Guid> SeedWithdrawalOnATrackedCardPaidAsync(decimal paid)
    {
        var created = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal());
        _card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));
        _repository.Transfers.Add(Transfer.CreateCardPayment(TrackedPaymentDate, Bank("Barclays"), _card, paid, null, TrackedPaymentDate));
        return created.OperationId;
    }

    private async Task<Guid> SeedRecordedWithdrawalOnATrackedCardAsync()
    {
        var operationId = await SeedWithdrawalOnATrackedCardPaidAsync(30m);
        var operation = PotOperation.Read(operationId, _repository.PotTransactions, _repository.Expenses, _repository.Accounts)!;
        TestPotWithdrawals.SeedRecorded(_repository, operation, Bank("Barclays"), TrackedPaymentDate);
        return operationId;
    }

    private IEnumerable<(Guid? OperationId, string Bank, DateOnly Date, decimal Value)> RecordedWithdrawals() =>
        TestPotWithdrawals.RecordedIn(_repository).Select(entry => (entry.OperationId, entry.PaymentSourceAccount!.Name, entry.Date, entry.Value));

    [Theory]
    [Trait("AC", "P74-F06-pot-withdrawals-11")]
    [InlineData(30)]
    [InlineData(25)]
    public async Task EditedWithdrawalOnATrackedCard_IsRecordedWhenAnEarlierPaymentCoversIt(decimal paid)
    {
        var operationId = await SeedWithdrawalOnATrackedCardPaidAsync(paid);

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, operationId, CardWithdrawal(amount: paid));

        using (new AssertionScope())
        {
            RecordedWithdrawals().Should().Equal((operationId, "Barclays", TrackedPaymentDate, -paid));
            result.InvestmentWithdrawal.Should().Be("Done");
            result.InvestmentWithdrawalDate.Should().Be(TrackedPaymentDate);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithdrawalLeavesATrackedCard_RecordsTheOneItsPaymentNowCovers(bool isDeleted)
    {
        var leaving = await _sut.WithdrawAsync(Reserva.Id, CardWithdrawal(amount: 20m, description: "Hotel"));
        var operationId = await SeedWithdrawalOnATrackedCardPaidAsync(30m);

        await (isDeleted
            ? _sut.DeleteOperationAsync(leaving.OperationId)
            : _sut.UpdateWithdrawalAsync(Reserva.Id, leaving.OperationId, Withdrawal(amount: 20m, withBank: false)));

        RecordedWithdrawals().Should().Equal((operationId, "Barclays", TrackedPaymentDate, -30m));
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-08")]
    public async Task PaidWithdrawalOnATrackedCard_IsRelabelledOnBothRecords()
    {
        var operationId = await SeedRecordedWithdrawalOnATrackedCardAsync();
        var ids = OperationRecordIds(operationId);

        var result = await _sut.UpdateWithdrawalAsync(Reserva.Id, operationId, CardWithdrawal(category: "Mercado", description: "Flights to Lisbon"));

        using (new AssertionScope())
        {
            OperationRecordIds(operationId).Should().Equal(ids);
            _repository.Expenses.Select(expense => (expense.Description, expense.Category.Name, expense.Value))
                .Should().BeEquivalentTo([("Flights to Lisbon", "Mercado", 30m), ("Flights to Lisbon", "Reserva", -30m)]);
            result.InvestmentWithdrawal.Should().Be("Done");
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-08")]
    public async Task PaidWithdrawalOnATrackedCard_RefusesAnotherAmount()
    {
        var operationId = await SeedRecordedWithdrawalOnATrackedCardAsync();

        var act = () => _sut.UpdateWithdrawalAsync(Reserva.Id, operationId, CardWithdrawal(amount: 31m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidByCardPaymentMessage);
        using (new AssertionScope())
        {
            _repository.Expenses.Select(expense => expense.Value).Should().BeEquivalentTo([30m, -30m]);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.UpdateWithdrawal");
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-08")]
    public async Task PaidWithdrawalOnATrackedCard_RefusesToBeDeleted()
    {
        var operationId = await SeedRecordedWithdrawalOnATrackedCardAsync();

        var act = () => _sut.DeleteOperationAsync(operationId);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidByCardPaymentMessage);
        using (new AssertionScope())
        {
            OperationRecordIds(operationId).Should().HaveCount(3);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.PotsService.DeleteOperation");
        }
    }
}
