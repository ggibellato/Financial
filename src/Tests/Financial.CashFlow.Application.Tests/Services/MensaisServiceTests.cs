using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Services;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class MensaisServiceTests
{
    private static readonly Microsoft.Extensions.Logging.ILogger<MensaisService> Logger = NullLogger<MensaisService>.Instance;

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly MensaisService _sut;

    public MensaisServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _tracer = new RecordingTelemetryTracer();
        _sut = CreateService();
    }

    private MensaisService CreateService(StubCashFlowRepository? repository = null) =>
        new(repository ?? _repository, _tracer, Logger);

    [Fact]
    public async Task CreateBillAsync_WithValidRequest_SavesAndReturnsBill()
    {
        var result = await _sut.CreateBillAsync(ValidBrasilRequest());

        using (new AssertionScope())
        {
            result.Description.Should().Be("INSS");
            result.Area.Should().Be("Brasil");
            result.Status.Should().Be("Unset");
            _repository.RecurringBills.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.CreateBill").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        }
    }

    [Fact]
    public async Task CreateBillAsync_NeverSetsNitOrMinimumWage_ThoseAreImportOnly()
    {
        var result = await _sut.CreateBillAsync(ValidBrasilRequest());

        result.NitNumber.Should().BeNull();
        result.MinimumWageValue.Should().BeNull();
    }

    [Fact]
    public async Task CreateBillAsync_WithUnrecognizedArea_Throws()
    {
        var act = async () => await _sut.CreateBillAsync(new RecurringBillCreateDTO
        {
            DueDay = 10,
            Description = "Test",
            Value = 100m,
            Area = "France",
            Note = string.Empty
        });

        await act.Should().ThrowAsync<ArgumentException>();
        _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.MensaisService.CreateBill");
    }

    [Fact]
    public async Task DeleteBillAsync_RemovesTheBill()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);
        var otherBill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        _repository.RecurringBills.Add(otherBill);

        await _sut.DeleteBillAsync(bill.Id);

        _repository.RecurringBills.Should().ContainSingle().Which.Id.Should().Be(otherBill.Id);
        _repository.SaveChangesCallCount.Should().Be(1);
        _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.DeleteBill").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(bill.Id.ToString());
    }

    [Fact]
    public async Task DeleteBillAsync_WithUnknownId_ThrowsAndKeepsTheExistingBill()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);

        var act = async () => await _sut.DeleteBillAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repository.RecurringBills.Should().ContainSingle();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.MensaisService.DeleteBill");
    }

    [Fact]
    public void GetBills_ReturnsAllBills()
    {
        _repository.RecurringBills.Add(RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null));

        var result = _sut.GetBills();

        result.Should().ContainSingle(b => b.Description == "INSS");
        _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.GetBills");
    }

    [Fact]
    public async Task GetBills_ListsByDueDayThenDescription()
    {
        _repository.RecurringBills.AddRange([
            RecurringBill.Create(20, "Water", 40m, Area.UK, string.Empty, null, null),
            RecurringBill.Create(5, "rent", 900m, Area.UK, string.Empty, null, null),
            RecurringBill.Create(5, "Gas", 60m, Area.UK, string.Empty, null, null),
        ]);

        var listed = _sut.GetBills();
        var afterReset = await _sut.ResetAllToUnsetAsync();

        listed.Select(b => b.Description).Should().Equal("Gas", "rent", "Water");
        afterReset.Select(b => b.Description).Should().Equal("Gas", "rent", "Water");
    }

    private static RecurringBillUpdateDTO ValidUpdateRequest(string status = "Paid", decimal value = 900m) => new()
    {
        DueDay = 10,
        Description = "INSS",
        Value = value,
        Area = "Brasil",
        Note = string.Empty,
        NitNumber = null,
        MinimumWageValue = null,
        Status = status,
    };

    [Fact]
    public async Task UpdateBillAsync_UpdatesEveryField()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);

        var result = await _sut.UpdateBillAsync(bill.Id, new RecurringBillUpdateDTO
        {
            DueDay = 15,
            Description = "INSS Renamed",
            Value = 900m,
            Area = "UK",
            Note = "Updated note",
            NitNumber = "12345678901",
            MinimumWageValue = 1621m,
            Status = "Paid",
        });

        using (new AssertionScope())
        {
            result.DueDay.Should().Be(15);
            result.Description.Should().Be("INSS Renamed");
            result.Value.Should().Be(900m);
            result.Area.Should().Be("UK");
            result.Note.Should().Be("Updated note");
            result.NitNumber.Should().Be("12345678901");
            result.MinimumWageValue.Should().Be(1621m);
            result.Status.Should().Be("Paid");
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.UpdateBill").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(bill.Id.ToString());
        }
    }

    [Fact]
    public async Task UpdateBillAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var act = async () => await _sut.UpdateBillAsync(Guid.NewGuid(), ValidUpdateRequest());

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.MensaisService.UpdateBill");
    }

    [Fact]
    public async Task UpdateBillAsync_WithInvalidStatus_ThrowsArgumentException()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);

        var act = async () => await _sut.UpdateBillAsync(bill.Id, ValidUpdateRequest(status: "NotAStatus"));

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UpdateBillAsync_WithInvalidArea_ThrowsArgumentException()
    {
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);

        var act = async () => await _sut.UpdateBillAsync(bill.Id, new RecurringBillUpdateDTO
        {
            DueDay = 10,
            Description = "INSS",
            Value = 900m,
            Area = "NotAnArea",
            Note = string.Empty,
            Status = "Paid",
        });

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task UpdateBillStatusAsync_WithValidStatus_UpdatesAndReturnsBill()
    {
        var bill = RecurringBill.Create(10, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);

        var result = await _sut.UpdateBillStatusAsync(bill.Id, new RecurringBillStatusUpdateDTO { Status = "Paid" });

        using (new AssertionScope())
        {
            result.Status.Should().Be("Paid");
            _repository.RecurringBills.Should().ContainSingle().Which.Status.Should().Be(BillStatus.Paid);
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.UpdateBillStatus").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(bill.Id.ToString());
        }
    }

    [Fact]
    public async Task UpdateBillStatusAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var act = async () => await _sut.UpdateBillStatusAsync(Guid.NewGuid(), new RecurringBillStatusUpdateDTO { Status = "Paid" });

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.MensaisService.UpdateBillStatus");
    }

    [Fact]
    public async Task UpdateBillStatusAsync_WithInvalidStatus_ThrowsArgumentException()
    {
        var bill = RecurringBill.Create(10, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        _repository.RecurringBills.Add(bill);

        var act = async () => await _sut.UpdateBillStatusAsync(bill.Id, new RecurringBillStatusUpdateDTO { Status = "NotAStatus" });

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*Unset, Scheduled, Paid*");
    }

    [Fact]
    public async Task MarkBillPaidAsync_ExpenseDescriptionOverTheLimit_ThrowsAndSavesNothing()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);
        var expense = PaymentExpense(repository, description: new string('x', 201));

        var act = async () => await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = expense });

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<ArgumentException>().WithMessage("*200*");
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task MarkBillPaidAsync_WithExpense_CreatesExpenseAndSetsPaidInOneSave()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);

        var result = await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = PaymentExpense(repository) });

        using (new AssertionScope())
        {
            result.Status.Should().Be("Paid");
            repository.RecurringBills.Should().ContainSingle().Which.Status.Should().Be(BillStatus.Paid);
            var expense = repository.Expenses.Should().ContainSingle().Subject;
            expense.Description.Should().Be("Council Tax");
            expense.Value.Should().Be(120m);
            expense.Date.Should().Be(new DateOnly(2026, 10, 10));
            expense.Category.Name.Should().Be("Casa");
            expense.PaymentSourceAccount!.Name.Should().Be("Barclays");
            expense.CreditCard.Should().BeNull();
            bill.LastPaidCategoryId.Should().Be(expense.Category.Id);
            result.LastPaidCategoryId.Should().Be(expense.Category.Id);
            repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.MarkBillPaid").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(bill.Id.ToString());
        }
    }

    [Fact]
    public async Task MarkBillPaidAsync_WithoutExpense_SetsPaidAndCreatesNoExpense()
    {
        var bill = AddUkBill(_repository);

        var result = await _sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO());

        using (new AssertionScope())
        {
            result.Status.Should().Be("Paid");
            _repository.Expenses.Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task MarkBillPaidAsync_WithoutExpense_KeepsTheCategoryRememberedFromTheLastPayment()
    {
        var bill = AddUkBill(_repository);
        var rememberedCategoryId = Guid.Parse("6f1c2a52-8a3e-4c7e-9d2b-1f0e5c4b3a21");
        bill.MarkPaid(rememberedCategoryId);
        bill.ResetToUnset();

        var result = await _sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO());

        result.LastPaidCategoryId.Should().Be(rememberedCategoryId);
    }

    [Fact]
    public async Task MarkBillPaidAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var act = async () => await _sut.MarkBillPaidAsync(Guid.NewGuid(), new RecurringBillMarkPaidDTO());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task MarkBillPaidAsync_WithExpenseOnBrasilBill_ThrowsAndChangesNothing()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        repository.RecurringBills.Add(bill);

        var act = async () => await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = PaymentExpense(repository) });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*UK bill*");
        using (new AssertionScope())
        {
            bill.Status.Should().Be(BillStatus.Unset);
            repository.Expenses.Should().BeEmpty();
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task MarkBillPaidAsync_WithExpenseOnAlreadyPaidBill_ThrowsAndCreatesNoSecondExpense()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);
        bill.SetStatus(BillStatus.Paid);

        var act = async () => await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = PaymentExpense(repository) });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*already Paid*");
        repository.Expenses.Should().BeEmpty();
    }

    [Fact]
    public async Task MarkBillPaidAsync_PaymentSourceWithoutCanPayBills_ThrowsTheUnknownSourceMessageAndLeavesBillUnpaid()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);
        var account = Account.CreateWithCapabilities(
            "No bills", Currency.GBP, Enum.GetValues<Capability>().Where(c => c != Capability.CanPayBills && c != Capability.HasStatements).ToHashSet());
        repository.Accounts.Add(account);
        var expense = PaymentExpense(repository, account.Id);

        var act = async () => await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = expense });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Payment source '{account.Id}' is not recognized.");
        using (new AssertionScope())
        {
            bill.Status.Should().Be(BillStatus.Unset);
            repository.Expenses.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task MarkBillPaidAsync_PaymentSourceWithOnlyPaymentCapabilities_RecordsTheExpense()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);
        var account = Account.CreateWithCapabilities(
            "Bills only", Currency.GBP, new HashSet<Capability> { Capability.CanPayBills, Capability.HasCategories });
        repository.Accounts.Add(account);
        var expense = PaymentExpense(repository, account.Id);

        await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = expense });

        repository.Expenses.Should().ContainSingle().Which.PaymentSourceAccount.Should().BeSameAs(account);
    }

    [Fact]
    public async Task MarkBillPaidAsync_WhenSaveFails_RecordsFailedSpanAndRethrows()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);
        repository.ThrowOnNextSave = true;

        var act = async () => await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = PaymentExpense(repository) });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.MensaisService.MarkBillPaid");
    }

    private static RecurringBill AddUkBill(StubCashFlowRepository repository)
    {
        var bill = RecurringBill.Create(10, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        repository.RecurringBills.Add(bill);
        return bill;
    }

    private static RecurringBillPaymentExpenseDTO PaymentExpense(StubCashFlowRepository repository, Guid? paymentSourceId = null, string description = "Council Tax") => new()
    {
        Date = new DateOnly(2026, 10, 10),
        Description = description,
        Value = 120m,
        CategoryId = repository.Categories.Single(c => c.Name == "Casa").Id,
        PaymentSourceBankId = paymentSourceId ?? repository.Accounts.Single(b => b.Name == "Barclays").Id
    };

    [Fact]
    public async Task ResetAllToUnsetAsync_SetsEveryBillStatusBackToUnset()
    {
        var paidBill = RecurringBill.Create(10, "INSS", 850m, Area.Brasil, string.Empty, null, null);
        paidBill.Update(10, "INSS", 850m, Area.Brasil, string.Empty, null, null, BillStatus.Paid);
        var scheduledBill = RecurringBill.Create(15, "Council Tax", 120m, Area.UK, string.Empty, null, null);
        scheduledBill.Update(15, "Council Tax", 120m, Area.UK, string.Empty, null, null, BillStatus.Scheduled);
        _repository.RecurringBills.Add(paidBill);
        _repository.RecurringBills.Add(scheduledBill);

        var result = await _sut.ResetAllToUnsetAsync();

        result.Should().OnlyContain(b => b.Status == "Unset");
        _repository.RecurringBills.Should().OnlyContain(b => b.Status == BillStatus.Unset);
        _repository.SaveChangesCallCount.Should().Be(1);
        _tracer.ShouldHaveSucceededSpan("CashFlow.MensaisService.ResetAllToUnset");
    }

    private static RecurringBillCreateDTO ValidBrasilRequest() => new()
    {
        DueDay = 10,
        Description = "INSS",
        Value = 850m,
        Area = "Brasil",
        Note = "Direct debit"
    };

    [Fact]
    public void GetBills_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextGetRecurringBills = true;

        Action act = () => _sut.GetBills();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.MensaisService.GetBills");
    }

    [Fact]
    public async Task ResetAllToUnsetAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextGetRecurringBills = true;

        var act = async () => await _sut.ResetAllToUnsetAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.MensaisService.ResetAllToUnset");
    }

    [Fact]
    public async Task MarkBillPaidAsync_CardAccountAsPaymentSource_ThrowsTheCardMessageAndLeavesBillUnpaid()
    {
        var repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCategories: true, seedDefaultCreditCards: true);
        var sut = CreateService(repository);
        var bill = AddUkBill(repository);
        var card = repository.CardAccounts.First(c => c.Name == "BaAmex");
        var expense = PaymentExpense(repository, card.Id);

        var act = async () => await sut.MarkBillPaidAsync(bill.Id, new RecurringBillMarkPaidDTO { Expense = expense });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("BaAmex is a card account and can't pay.");
        using (new AssertionScope())
        {
            bill.Status.Should().Be(BillStatus.Unset);
            repository.Expenses.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.MensaisService.MarkBillPaid");
        }
    }
}
