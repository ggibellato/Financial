using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class ExpenseServiceTests
{
    private static readonly Account ChaseFixture = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private static readonly Account BarclaysPlatinumVisa8003Fixture = TestAccounts.CreditCard("BarclaysPlatinumVisa8003");
    private static readonly Category MercadoFixture = Category.Create("Mercado");
    private static readonly Microsoft.Extensions.Logging.ILogger<ExpenseService> Logger = NullLogger<ExpenseService>.Instance;

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly TimeProvider _clock = TestClock.At(new DateTimeOffset(2026, 11, 5, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeCreditCardCalendarSyncService _calendarSyncTrigger = new();
    private readonly ExpenseService _sut;

    public ExpenseServiceTests()
    {
        _repository = CreateRepository();
        _tracer = new RecordingTelemetryTracer();
        _sut = CreateService();
    }

    private static StubCashFlowRepository CreateRepository(
        bool seedDefaultCreditCards = true, bool seedDefaultCategories = true) =>
        new(seedDefaultBanks: true, seedDefaultCreditCards: seedDefaultCreditCards, seedDefaultCategories: seedDefaultCategories);

    private ExpenseService CreateService(
        StubCashFlowRepository? repository = null,
        Microsoft.Extensions.Logging.ILogger<ExpenseService>? logger = null) =>
        new(repository ?? _repository, _clock, _tracer, logger ?? Logger, _calendarSyncTrigger);

    [Fact]
    public async Task AddExpenseAsync_NegativeCardChargeDatedAfterToday_ThrowsWithoutSaving()
    {
        var act = () => _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 11, 1)) with { Date = new DateOnly(2026, 11, 6), Value = -40m }));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Date must not be in the future.");
        using (new AssertionScope())
        {
            _repository.Expenses.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.AddExpense");
        }
    }

    [Fact]
    public async Task AddExpenseAsync_NegativeCardChargeDatedToday_IsSaved()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 11, 1)) with { Date = new DateOnly(2026, 11, 5), Value = -40m }));

        added.Value.Should().Be(-40m);
    }

    [Fact]
    public async Task AddExpenseAsync_PositiveCardChargeDatedAfterToday_IsSaved()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 11, 1)) with { Date = new DateOnly(2026, 11, 6), Value = 40m }));

        added.Value.Should().Be(40m);
    }

    [Fact]
    public async Task UpdateExpenseAsync_NegativeCardChargeMovedAfterToday_ThrowsAndKeepsItsDate()
    {
        var request = CardExpenseRequest(new DateOnly(2026, 11, 1)) with { Date = new DateOnly(2026, 11, 3), Value = -40m };
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, request));

        var act = () => _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request with { Date = new DateOnly(2026, 11, 6) }));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Date must not be in the future.");
        using (new AssertionScope())
        {
            _repository.Expenses.Single(e => e.Id == added.Id).Date.Should().Be(new DateOnly(2026, 11, 3));
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_FutureCardChargeTurnedNegative_Throws()
    {
        var request = CardExpenseRequest(new DateOnly(2026, 11, 1)) with { Date = new DateOnly(2026, 11, 6), Value = 40m };
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, request));

        var act = () => _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request with { Value = -40m }));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Date must not be in the future.");
        using (new AssertionScope())
        {
            _repository.Expenses.Single(e => e.Id == added.Id).Value.Should().Be(40m);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    public async Task AddExpenseAsync_NegativeBankExpenseDatedAfterToday_IsNotRefusedAsARefund()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { Date = new DateOnly(2026, 11, 6), Value = -40m }));

        added.Value.Should().Be(-40m);
    }

    [Fact]
    public async Task AddExpenseAsync_CardExpense_ChecksItsInvoiceForCalendarSync()
    {
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");

        await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        _calendarSyncTrigger.InvoiceChecks.Should().Equal((card.Id, new DateOnly(2026, 9, 1)));
    }

    [Fact]
    public async Task AddExpenseAsync_BankExpense_DoesNotCheckCalendarSync()
    {
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));

        _calendarSyncTrigger.InvoiceChecks.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateExpenseAsync_SameInvoice_ChecksCalendarSyncOnce()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        _calendarSyncTrigger.InvoiceChecks.Clear();

        await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1)) with { Value = added.Value + 10m }));

        _calendarSyncTrigger.InvoiceChecks.Should().ContainSingle();
    }

    [Fact]
    public async Task UpdateExpenseAsync_InvoiceMoved_ChecksBothOldAndNewInvoice()
    {
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        _calendarSyncTrigger.InvoiceChecks.Clear();

        await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 10, 1))));

        _calendarSyncTrigger.InvoiceChecks.Should().Equal((card.Id, new DateOnly(2026, 9, 1)), (card.Id, new DateOnly(2026, 10, 1)));
    }

    [Fact]
    public async Task DeleteExpenseAsync_CardExpense_ChecksItsInvoiceForCalendarSync()
    {
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        _calendarSyncTrigger.InvoiceChecks.Clear();

        await _sut.DeleteExpenseAsync(added.Id);

        _calendarSyncTrigger.InvoiceChecks.Should().Equal((card.Id, new DateOnly(2026, 9, 1)));
    }

    [Fact]
    public async Task UpdateExpenseAsync_ExpenseOfAPotOperation_ThrowsLinkedOperationConflictAndKeepsIt()
    {
        var linked = AddLinkedExpense();

        var act = async () => await _sut.UpdateExpenseAsync(linked.Id, ToUpdateDto(_repository, ValidCreateRequest()));

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<LinkedOperationConflictException>()
                .WithMessage("This expense belongs to a pot deposit or withdrawal; edit it from the Pots account.");
            linked.Value.Should().Be(38.25m);
            linked.Description.Should().Be("Boots");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<LinkedOperationConflictException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    public async Task DeleteExpenseAsync_ExpenseOfAPotOperation_ThrowsLinkedOperationConflictAndKeepsIt()
    {
        var linked = AddLinkedExpense();

        var act = async () => await _sut.DeleteExpenseAsync(linked.Id);

        using (new AssertionScope())
        {
            await act.Should().ThrowAsync<LinkedOperationConflictException>()
                .WithMessage("This expense belongs to a pot deposit or withdrawal; edit it from the Pots account.");
            _repository.Expenses.Should().ContainSingle().Which.Should().BeSameAs(linked);
            _tracer.ShouldHaveFailedSpan<LinkedOperationConflictException>("CashFlow.ExpenseService.DeleteExpense");
        }
    }

    private Expense AddLinkedExpense()
    {
        var linked = Expense.Create(
            new DateOnly(2026, 10, 12), "Boots", 38.25m, _repository.Categories.First(), _repository.Accounts.First(a => a.Name == "Chase"),
            creditCard: null, operationId: Guid.NewGuid());
        _repository.Expenses.Add(linked);
        return linked;
    }

    private static ExpenseCreateRequest CardExpenseRequest(DateOnly invoiceDate) =>
        ValidCreateRequest() with { PaymentSource = null, CardTag = "BaAmex", InvoiceDate = invoiceDate };

    [Fact]
    public async Task AddExpenseAsync_WithValidRequest_RecordsSuccessfulSpan()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest());

        var result = await _sut.AddExpenseAsync(request);

        var span = _tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("CashFlow.ExpenseService.AddExpense");
        span.Attributes[TelemetryAttributeKeys.BoundedContext].Should().Be("CashFlow");
        span.Attributes[TelemetryAttributeKeys.EntityType].Should().Be("Expense");
        span.Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
        span.RecordedException.Should().BeNull();
    }

    [Fact]
    public async Task AddExpenseAsync_WithValidRequest_SavesAndReturnsExpense()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest());

        var result = await _sut.AddExpenseAsync(request);

        using (new AssertionScope())
        {
            result.Description.Should().Be("Weekly groceries");
            result.Value.Should().Be(54.32m);
            result.CategoryName.Should().Be("Mercado");
            result.PaymentSourceBankName.Should().Be("Barclays");
            result.CreditCardName.Should().BeNull();
            result.PaymentStatus.Should().Be("ImmediatePayment");
            _repository.Expenses.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task AddExpenseAsync_WithCountsAsTitheFalse_SavesFalse()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { Category = "Dizimo", CountsAsTithe = false });

        var result = await _sut.AddExpenseAsync(request);

        result.CountsAsTithe.Should().BeFalse();
    }

    [Fact]
    public async Task AddExpenseAsync_WithCardTagAndNoPaymentSource_SavesAsCreditCardCharge()
    {
        var request = ValidCreateRequest() with { PaymentSource = null, CardTag = "BarclaysPlatinumVisa8003" };

        var result = await _sut.AddExpenseAsync(ToCreateDto(_repository, request));

        using (new AssertionScope())
        {
            result.CreditCardName.Should().Be("BarclaysPlatinumVisa8003");
            result.PaymentSourceBankName.Should().BeNull();
            result.PaymentStatus.Should().Be("CreditCardCharge");
        }
    }

    [Fact]
    public async Task AddExpenseAsync_WithMissingCategory_ThrowsArgumentException()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { Category = "NotACategory" });

        var act = async () => await _sut.AddExpenseAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Category*not recognized*");
    }

    [Fact]
    public async Task AddExpenseAsync_WithInvalidPaymentSource_ThrowsArgumentException()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { PaymentSource = "NotASource" });

        var act = async () => await _sut.AddExpenseAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Payment source*not recognized*");
    }

    [Fact]
    public async Task AddExpenseAsync_WithInvalidCardTag_ThrowsArgumentException()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { CardTag = "NotACard" });

        var act = async () => await _sut.AddExpenseAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Credit card*not recognized*");
    }

    [Fact]
    public async Task AddExpenseAsync_WithInactiveCard_ThrowsArgumentException()
    {
        var repository = CreateRepository(seedDefaultCreditCards: false);
        var inactiveCard = TestAccounts.CreditCard("RetiredCard", isActive: false);
        repository.Accounts.Add(inactiveCard);
        var service = CreateService(repository);
        var request = new ExpenseCreateDTO
        {
            Date = new DateOnly(2026, 7, 15),
            Description = "Weekly groceries",
            Value = 54.32m,
            CategoryId = ResolveCategoryId(repository, "Mercado"),
            CreditCardId = inactiveCard.Id
        };

        var act = async () => await service.AddExpenseAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*RetiredCard*inactive*cannot be used for new entries*");
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithInactiveCard_ThrowsArgumentException()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));
        var inactiveCard = TestAccounts.CreditCard("RetiredCard", isActive: false);
        _repository.Accounts.Add(inactiveCard);
        var updateRequest = new ExpenseUpdateDTO
        {
            Date = new DateOnly(2026, 7, 15),
            Description = "Weekly groceries",
            Value = 54.32m,
            CategoryId = ResolveCategoryId(_repository, "Mercado"),
            CreditCardId = inactiveCard.Id
        };

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*RetiredCard*inactive*cannot be used for new entries*");
    }

    [Fact]
    public async Task AddExpenseAsync_WithInactiveCategory_ThrowsArgumentException()
    {
        var repository = CreateRepository(seedDefaultCreditCards: false, seedDefaultCategories: false);
        var inactiveCategory = Category.Create("RetiredCategory", isActive: false);
        repository.Categories.Add(inactiveCategory);
        var service = CreateService(repository);
        var request = new ExpenseCreateDTO
        {
            Date = new DateOnly(2026, 7, 15),
            Description = "Weekly groceries",
            Value = 54.32m,
            CategoryId = inactiveCategory.Id,
            PaymentSourceBankId = repository.Accounts.First(b => b.Name == "Barclays").Id
        };

        var act = async () => await service.AddExpenseAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*RetiredCategory*inactive*cannot be used for new entries*");
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithInactiveCategory_ThrowsArgumentException()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));
        var inactiveCategory = Category.Create("RetiredCategory", isActive: false);
        _repository.Categories.Add(inactiveCategory);
        var updateRequest = new ExpenseUpdateDTO
        {
            Date = new DateOnly(2026, 7, 15),
            Description = "Weekly groceries",
            Value = 54.32m,
            CategoryId = inactiveCategory.Id,
            PaymentSourceBankId = _repository.Accounts.First(b => b.Name == "Barclays").Id
        };

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*RetiredCategory*inactive*cannot be used for new entries*");
    }

    [Fact]
    public async Task AddExpenseAsync_WithDescriptionOver200Characters_ThrowsArgumentException()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { Description = new string('a', 201) });

        var act = async () => await _sut.AddExpenseAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*200 characters*");
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithInvalidPaymentSource_ThrowsArgumentException()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));
        var updateRequest = ToUpdateDto(_repository, ValidCreateRequest() with { PaymentSource = "NotASource" });

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Payment source*not recognized*");
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithExistingId_UpdatesInPlace()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));

        var updateRequest = new ExpenseUpdateDTO
        {
            Date = new DateOnly(2026, 8, 1),
            Description = "Updated",
            Value = 10m,
            CategoryId = ResolveCategoryId(_repository, "Casa"),
            PaymentSourceBankId = _repository.Accounts.First(b => b.Name == "Chase").Id,
            CreditCardId = null
        };
        var result = await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        using (new AssertionScope())
        {
            result.Id.Should().Be(added.Id);
            result.Description.Should().Be("Updated");
            result.CategoryName.Should().Be("Casa");
            _repository.Expenses.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(2);
            _tracer.ShouldHaveSucceededSpan("CashFlow.ExpenseService.UpdateExpense").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(added.Id.ToString());
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var updateRequest = ToUpdateDto(_repository, ValidCreateRequest());

        var act = async () => await _sut.UpdateExpenseAsync(Guid.NewGuid(), updateRequest);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task DeleteExpenseAsync_WithExistingId_RemovesAndSaves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));

        await _sut.DeleteExpenseAsync(added.Id);

        _repository.Expenses.Should().BeEmpty();
        _repository.SaveChangesCallCount.Should().Be(2);
        _tracer.ShouldHaveSucceededSpan("CashFlow.ExpenseService.DeleteExpense").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(added.Id.ToString());
    }

    [Fact]
    public async Task DeleteExpenseAsync_WithUnknownId_ThrowsKeyNotFoundException()
    {
        var act = async () => await _sut.DeleteExpenseAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetCategoryTotalsByMonth_SumsValuesPerCategoryForThatMonth()
    {
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { Category = "Mercado", Value = 10m }));
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { Category = "Mercado", Value = 5m }));
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { Category = "Casa", Value = 20m }));

        var result = _sut.GetCategoryTotalsByMonth(2026, 7);

        using (new AssertionScope())
        {
            result.Should().HaveCount(2);
            result.Should().ContainSingle(t => t.Category == "Mercado" && t.TotalValue == 15m);
            result.Should().ContainSingle(t => t.Category == "Casa" && t.TotalValue == 20m);
        }
    }

    [Fact]
    public void GetCategoryTotalsByMonth_ExpenseOnASubLevel_CountsUnderItsTopLevelCategory()
    {
        var gleison = Category.Create("Gleison");
        var clothes = Category.Create("Clothes", parent: gleison);
        _repository.Categories.AddRange([gleison, clothes]);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 3), "Lunch", 40m, gleison, ChaseFixture, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 4), "Jacket", 150m, clothes, ChaseFixture, null));

        var result = _sut.GetCategoryTotalsByMonth(2026, 7);

        result.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Category = "Gleison", TotalValue = 190m });
    }

    [Fact]
    public async Task GetCategoryTotalsByMonth_NegativeValue_CountsTowardTotal()
    {
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { Category = "Reserva", Value = 100m }));
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { Category = "Reserva", Value = -30m }));

        var result = _sut.GetCategoryTotalsByMonth(2026, 7);

        result.Should().ContainSingle(t => t.Category == "Reserva" && t.TotalValue == 70m);
    }

    [Fact]
    public void GetCategoryTotalsByMonth_UnpaidCardCharge_CountsTowardInvoiceMonthNotChargeMonth()
    {
        var charge = Expense.Create(
            new DateOnly(2026, 7, 29), "Cutoff charge", 40m, MercadoFixture, null,
           BarclaysPlatinumVisa8003Fixture, new DateOnly(2026, 8, 1));
        _repository.Expenses.Add(charge);

        var julyResult = _sut.GetCategoryTotalsByMonth(2026, 7);
        var augustResult = _sut.GetCategoryTotalsByMonth(2026, 8);

        using (new AssertionScope())
        {
            julyResult.Should().BeEmpty();
            augustResult.Should().ContainSingle(t => t.Category == "Mercado" && t.TotalValue == 40m);
        }
    }

    [Fact]
    public void GetCategoryTotalsByMonth_RecordsSuccessfulSpan()
    {
        _sut.GetCategoryTotalsByMonth(2026, 7);

        _tracer.ShouldHaveSucceededSpan("CashFlow.ExpenseService.GetCategoryTotalsByMonth");
    }

    [Fact]
    public void GetCategoryTotalsByMonth_SettledCardCharge_CountsTowardStatementMonth()
    {
        var charge = Expense.Create(new DateOnly(2026, 7, 10), "Settled charge", 40m, MercadoFixture, null, BarclaysPlatinumVisa8003Fixture);
        charge.Settle(ChaseFixture, new DateOnly(2026, 8, 3));
        _repository.Expenses.Add(charge);

        var julyResult = _sut.GetCategoryTotalsByMonth(2026, 7);
        var augustResult = _sut.GetCategoryTotalsByMonth(2026, 8);

        using (new AssertionScope())
        {
            julyResult.Should().ContainSingle(t => t.Category == "Mercado" && t.TotalValue == 40m);
            augustResult.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task AddExpenseAsync_WithRoundUpAmountOnRoundUpEnabledBank_SavesAmount()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { PaymentSource = "Trading212", Value = 9.40m, RoundUpAmount = 0.60m });

        var result = await _sut.AddExpenseAsync(request);

        result.RoundUpAmount.Should().Be(0.60m);
    }

    [Fact]
    public async Task AddExpenseAsync_EligibleWithNoRoundUpAmount_ReturnsSuggestedAmount()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { PaymentSource = "Trading212", Value = 9.40m });

        var result = await _sut.AddExpenseAsync(request);

        result.RoundUpAmount.Should().BeNull();
        result.SuggestedRoundUpAmount.Should().Be(0.60m);
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithNewRoundUpAmount_ChangesIt()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, 
            ValidCreateRequest() with { PaymentSource = "Trading212", RoundUpAmount = 0.60m }));

        var updateRequest = ToUpdateDto(_repository, ValidCreateRequest() with { PaymentSource = "Trading212", RoundUpAmount = 0.10m });
        var result = await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        result.RoundUpAmount.Should().Be(0.10m);
    }

    [Fact]
    public async Task UpdateExpenseAsync_WithNullRoundUpAmount_ClearsAPreviouslySavedAmount()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, 
            ValidCreateRequest() with { PaymentSource = "Trading212", RoundUpAmount = 0.60m }));

        var updateRequest = ToUpdateDto(_repository, ValidCreateRequest() with { PaymentSource = "Trading212", RoundUpAmount = null });
        var result = await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        result.RoundUpAmount.Should().BeNull();
    }

    private static ExpenseCreateRequest ValidCreateRequest() => new(
        new DateOnly(2026, 7, 15),
        "Weekly groceries",
        54.32m,
        "Mercado",
        "Barclays",
        null);

    private static ExpenseCreateDTO ToCreateDto(StubCashFlowRepository _repository, ExpenseCreateRequest r) => new()
    {
        Date = r.Date,
        Description = r.Description,
        Value = r.Value,
        CategoryId = ResolveCategoryId(_repository, r.Category),
        PaymentSourceBankId = ResolveBankId(_repository, r.PaymentSource),
        CreditCardId = ResolveCreditCardId(_repository, r.CardTag),
        InvoiceDate = r.InvoiceDate,
        RoundUpAmount = r.RoundUpAmount,
        CountsAsTithe = r.CountsAsTithe,
        OfferEndDate = r.OfferEndDate,
        IsPending = r.IsPending
    };

    private static ExpenseUpdateDTO ToUpdateDto(StubCashFlowRepository _repository, ExpenseCreateRequest r) => new()
    {
        Date = r.Date,
        Description = r.Description,
        Value = r.Value,
        CategoryId = ResolveCategoryId(_repository, r.Category),
        PaymentSourceBankId = ResolveBankId(_repository, r.PaymentSource),
        CreditCardId = ResolveCreditCardId(_repository, r.CardTag),
        InvoiceDate = r.InvoiceDate,
        RoundUpAmount = r.RoundUpAmount,
        CountsAsTithe = r.CountsAsTithe,
        OfferEndDate = r.OfferEndDate,
        IsPending = r.IsPending
    };

    /// <summary>An unresolvable name maps to a random, never-seeded Guid so tests exercising an unrecognized reference still hit the "not found" path rather than the "omitted" path.</summary>
    private static Guid? ResolveBankId(StubCashFlowRepository _repository, string? bankName) =>
        bankName is null ? null : _repository.Accounts.FirstOrDefault(b => b.Name == bankName)?.Id ?? Guid.NewGuid();

    /// <summary>An unresolvable name maps to a random, never-seeded Guid so tests exercising an unrecognized reference still hit the "not found" path rather than the "omitted" path.</summary>
    private static Guid? ResolveCreditCardId(StubCashFlowRepository _repository, string? cardName) =>
        cardName is null ? null : _repository.CardAccounts.FirstOrDefault(c => c.Name == cardName)?.Id ?? Guid.NewGuid();

    /// <summary>An unresolvable name maps to a random, never-seeded Guid so tests exercising an unrecognized reference still hit the "not found" path rather than the "omitted" path.</summary>
    private static Guid ResolveCategoryId(StubCashFlowRepository _repository, string categoryName) =>
        _repository.Categories.FirstOrDefault(c => c.Name == categoryName)?.Id ?? Guid.NewGuid();

    private sealed record ExpenseCreateRequest(
        DateOnly Date, string Description, decimal Value, string Category, string? PaymentSource, string? CardTag,
        decimal? RoundUpAmount = null, DateOnly? InvoiceDate = null, bool CountsAsTithe = true, DateOnly? OfferEndDate = null, bool IsPending = false);

    [Fact]
    public async Task AddExpenseAsync_CreditCardExpense_ReturnsNonNullChargeDateAndInvoiceDate()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with { PaymentSource = null, CardTag = "ChaseMaster4023" });

        var result = await _sut.AddExpenseAsync(request);

        using (new AssertionScope())
        {
            result.ChargeDate.Should().NotBeNull();
            result.InvoiceDate.Should().NotBeNull();
        }
    }

    [Fact]
    public async Task AddExpenseAsync_WithInvoiceDateOverride_UsesProvidedMonth()
    {
        var request = ToCreateDto(_repository, ValidCreateRequest() with
        {
            Date = new DateOnly(2026, 7, 29),
            PaymentSource = null,
            CardTag = "ChaseMaster4023",
            InvoiceDate = new DateOnly(2026, 8, 17)
        });

        var result = await _sut.AddExpenseAsync(request);

        result.InvoiceDate.Should().Be(new DateOnly(2026, 8, 1));
    }

    [Fact]
    public async Task UpdateExpenseAsync_EchoingUnchangedInvoiceDateOnSettledExpense_Succeeds()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, 
            ValidCreateRequest() with { PaymentSource = null, CardTag = "ChaseMaster4023" }));
        _repository.Expenses.Single(e => e.Id == added.Id).Settle(_repository.Accounts.First(b => b.Name == "Barclays"), new DateOnly(2026, 7, 31));
        var updateRequest = ToUpdateDto(_repository, ValidCreateRequest() with
        {
            Description = "Renamed", PaymentSource = "Barclays", CardTag = "ChaseMaster4023", InvoiceDate = added.InvoiceDate
        });

        var result = await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        result.Description.Should().Be("Renamed");
    }

    [Fact]
    public async Task UpdateExpenseAsync_ChangingInvoiceDateOnSettledExpense_Throws()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, 
            ValidCreateRequest() with { PaymentSource = null, CardTag = "ChaseMaster4023" }));
        _repository.Expenses.Single(e => e.Id == added.Id).Settle(_repository.Accounts.First(b => b.Name == "Barclays"), new DateOnly(2026, 7, 31));
        var updateRequest = ToUpdateDto(_repository, ValidCreateRequest() with
        {
            PaymentSource = "Barclays", CardTag = "ChaseMaster4023", InvoiceDate = new DateOnly(2026, 9, 1)
        });

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, updateRequest);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*unsettled credit card charge*");
    }

    [Fact]
    public async Task AddExpenseAsync_LogsEntryAndSuccess_WithOperationNameOnly()
    {
        var logger = new RecordingLogger<ExpenseService>();
        var service = CreateService(logger: logger);
        var request = ToCreateDto(_repository, ValidCreateRequest());

        await service.AddExpenseAsync(request);

        logger.Entries.Should().Contain(e => e.Message == "AddExpense started");
        logger.Entries.Should().Contain(e => e.Message == "AddExpense completed");
        // Only the operation name is logged - never the expense's description or value (FR-014).
        logger.Entries.Should().OnlyContain(e => !e.Message.Contains(request.Description));
    }

    [Fact]
    public void GetCategoryTotalsByMonth_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        Action act = () => _sut.GetCategoryTotalsByMonth(2026, 7);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.ExpenseService.GetCategoryTotalsByMonth");
    }

    private IEnumerable<(int Year, int Month)> StatementMonthsOf(string cardName) =>
        _repository.CardStatements.Where(s => s.CreditCard.Name == cardName).Select(s => (s.Year, s.Month));

    [Fact]
    public async Task AddExpenseAsync_CardChargesInAMonthWithoutAStatement_CreateItOnce()
    {
        await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1)) with { Value = 5m }));

        using (new AssertionScope())
        {
            StatementMonthsOf("BaAmex").Should().Equal((2026, 9));
            _repository.CardStatements.Single().IsPaid.Should().BeFalse();
            _repository.CardStatements.Single().DueDate.Should().BeNull();
        }
    }

    [Fact]
    public async Task AddExpenseAsync_CardChargeInAMonthWithAStatement_KeepsItsDueDate()
    {
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");
        var statement = CardStatement.Create(card, 2026, 9);
        statement.SetDueDate(new DateOnly(2026, 9, 18));
        _repository.CardStatements.Add(statement);

        await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        using (new AssertionScope())
        {
            _repository.CardStatements.Should().Equal(statement);
            statement.IsPaid.Should().BeFalse();
            statement.DueDate.Should().Be(new DateOnly(2026, 9, 18));
        }
    }

    private const string PaidStatementMessage = "This charge's statement is paid; unmark it first.";

    private CardStatement MarkStatementPaid(string cardName, int year, int month)
    {
        var card = _repository.CardAccounts.Single(c => c.Name == cardName);
        var statement = _repository.CardStatements.SingleOrDefault(s => s.IsFor(card.Id, year, month));
        if (statement is null)
        {
            statement = CardStatement.Create(card, year, month);
            _repository.CardStatements.Add(statement);
        }

        statement.MarkLegacyPaid();
        return statement;
    }

    private async Task<ExpenseDTO> AddChargeOnPaidStatementAsync()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        MarkStatementPaid("BaAmex", 2026, 9);
        return added;
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-09")]
    public async Task AddExpenseAsync_ChargeOnAPaidStatement_ThrowsAndSavesNothing()
    {
        MarkStatementPaid("BaAmex", 2026, 9);

        var act = async () => await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        using (new AssertionScope())
        {
            _repository.Expenses.Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.AddExpense");
        }
    }

    [Fact]
    public async Task AddExpenseAsync_ChargeOnAnotherCardsPaidStatement_IsAdded()
    {
        MarkStatementPaid("BarclaysPlatinumVisa8003", 2026, 9);

        await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        _repository.Expenses.Should().ContainSingle();
    }

    public static TheoryData<string> LockedChargeChanges => new() { "date", "value", "invoice month", "card", "bank" };

    [Theory]
    [MemberData(nameof(LockedChargeChanges))]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-09")]
    public async Task UpdateExpenseAsync_ChargeOnAPaidStatement_LockedFieldChange_ThrowsAndChangesNothing(string change)
    {
        var added = await AddChargeOnPaidStatementAsync();
        var request = CardExpenseRequest(new DateOnly(2026, 9, 1));
        request = change switch
        {
            "date" => request with { Date = request.Date.AddDays(1) },
            "value" => request with { Value = request.Value + 1m },
            "invoice month" => request with { InvoiceDate = new DateOnly(2026, 10, 1) },
            "card" => request with { CardTag = "BarclaysPlatinumVisa8003" },
            _ => request with { CardTag = null, InvoiceDate = null, PaymentSource = "Barclays" }
        };
        var savesBefore = _repository.SaveChangesCallCount;

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        var expense = _repository.Expenses.Single();
        using (new AssertionScope())
        {
            expense.Date.Should().Be(added.Date);
            expense.Value.Should().Be(added.Value);
            expense.CreditCard!.Name.Should().Be("BaAmex");
            expense.InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-09")]
    public async Task UpdateExpenseAsync_ChargeOnAPaidStatement_DescriptionCategoryAndTitheChange_IsSaved()
    {
        var added = await AddChargeOnPaidStatementAsync();
        var request = CardExpenseRequest(new DateOnly(2026, 9, 1)) with { Description = "Renamed", Category = "Casa", CountsAsTithe = false };

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        using (new AssertionScope())
        {
            result.Description.Should().Be("Renamed");
            result.CategoryName.Should().Be("Casa");
            result.CountsAsTithe.Should().BeFalse();
            result.InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_ChargeOnAPaidStatement_WithoutInvoiceMonth_KeepsItsStatementAndIsSaved()
    {
        var added = await AddChargeOnPaidStatementAsync();
        var request = CardExpenseRequest(new DateOnly(2026, 9, 1)) with { Description = "Renamed", InvoiceDate = null };

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        result.Description.Should().Be("Renamed");
    }

    private static readonly DateOnly OfferEnd = new(2027, 1, 4);

    private ExpenseCreateRequest OfferChargeRequestOnTrackedCards()
    {
        foreach (var card in _repository.CardAccounts.Where(c => c.Name is "BaAmex" or "BarclaysPlatinumVisa8003"))
        {
            card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));
        }

        return CardExpenseRequest(new DateOnly(2026, 9, 1)) with { Date = new DateOnly(2026, 9, 4), Value = 102.94m, OfferEndDate = OfferEnd };
    }

    private async Task<ExpenseDTO> AddOfferChargeOnPaidStatementAsync()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards()));
        MarkStatementPaid("BaAmex", 2026, 9);
        return added;
    }

    [Fact]
    public async Task AddExpenseAsync_WithOfferEndDate_SavesIt()
    {
        var result = await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards()));

        using (new AssertionScope())
        {
            result.OfferEndDate.Should().Be(OfferEnd);
            _repository.Expenses.Single().OfferEndDate.Should().Be(OfferEnd);
        }
    }

    [Fact]
    public async Task AddExpenseAsync_OfferBelowTheMinimum_ThrowsAndSavesNothing()
    {
        var act = async () => await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards() with { Value = 98.99m }));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("0% offers on this card need a purchase of at least £99.00.");
        using (new AssertionScope())
        {
            _repository.Expenses.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.AddExpense");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_LowerValueAndRemoveOffer_Saves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards()));

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, OfferChargeRequestOnTrackedCards() with { Value = 50m, OfferEndDate = null }));

        using (new AssertionScope())
        {
            result.Value.Should().Be(50m);
            result.OfferEndDate.Should().BeNull();
            _repository.Expenses.Single().OfferEndDate.Should().BeNull();
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_KeptOffer_DateMovedPastTheOldEndDateWithANewEndDate_Saves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards()));
        var request = OfferChargeRequestOnTrackedCards() with
        {
            Date = new DateOnly(2027, 2, 4), InvoiceDate = new DateOnly(2027, 2, 1), OfferEndDate = new DateOnly(2027, 6, 4)
        };

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        using (new AssertionScope())
        {
            result.Date.Should().Be(new DateOnly(2027, 2, 4));
            result.OfferEndDate.Should().Be(new DateOnly(2027, 6, 4));
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_ZeroPercentChargeOnAPaidStatement_ChangesTheEndDateDateAndValue()
    {
        var added = await AddOfferChargeOnPaidStatementAsync();
        var request = OfferChargeRequestOnTrackedCards() with
        {
            Date = new DateOnly(2026, 9, 10), Value = 120m, Description = "Renamed", OfferEndDate = new DateOnly(2027, 1, 10)
        };

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        using (new AssertionScope())
        {
            result.Date.Should().Be(new DateOnly(2026, 9, 10));
            result.Value.Should().Be(120m);
            result.Description.Should().Be("Renamed");
            result.OfferEndDate.Should().Be(new DateOnly(2027, 1, 10));
            result.InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
        }
    }

    private async Task<ExpenseDTO> AddOfferChargeWithAPaymentTowardsItAsync()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards()));
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");
        var bank = _repository.Accounts.First(b => b.Name == "Chase");
        _repository.Transfers.Add(Transfer.CreateCardPayment(new DateOnly(2026, 10, 2), bank, card, 100m, null, TestClock.Today));
        return added;
    }

    [Fact]
    public async Task UpdateExpenseAsync_ZeroPercentChargeBelowPaid_ThrowsAndChangesNothing()
    {
        var added = await AddOfferChargeWithAPaymentTowardsItAsync();
        var savesBefore = _repository.SaveChangesCallCount;

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, OfferChargeRequestOnTrackedCards() with { Value = 99.99m }));

        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("£100.00 has already been paid towards this offer, so the amount can't be lower.");
        using (new AssertionScope())
        {
            _repository.Expenses.Single().Value.Should().Be(102.94m);
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_ZeroPercentChargeDownToPaid_Saves()
    {
        var added = await AddOfferChargeWithAPaymentTowardsItAsync();

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, OfferChargeRequestOnTrackedCards() with { Value = 100m }));

        result.Value.Should().Be(100m);
    }

    [Fact]
    public async Task UpdateExpenseAsync_ZeroPercentChargeBelowPaidWithTheOfferRemoved_Saves()
    {
        var added = await AddOfferChargeWithAPaymentTowardsItAsync();

        var result = await _sut.UpdateExpenseAsync(
            added.Id, ToUpdateDto(_repository, OfferChargeRequestOnTrackedCards() with { Value = 20m, OfferEndDate = null }));

        result.Value.Should().Be(20m);
    }

    public static TheoryData<string> LockedZeroPercentChargeChanges => new() { "remove offer", "card", "invoice month", "date into the next statement", "round-up" };

    [Theory]
    [MemberData(nameof(LockedZeroPercentChargeChanges))]
    public async Task UpdateExpenseAsync_ZeroPercentChargeOnAPaidStatement_LockedChange_ThrowsAndChangesNothing(string change)
    {
        var added = await AddOfferChargeOnPaidStatementAsync();
        var request = OfferChargeRequestOnTrackedCards();
        request = change switch
        {
            "remove offer" => request with { OfferEndDate = null },
            "card" => request with { CardTag = "BarclaysPlatinumVisa8003" },
            "invoice month" => request with { InvoiceDate = new DateOnly(2026, 10, 1) },
            "date into the next statement" => request with { Date = new DateOnly(2026, 10, 4), InvoiceDate = null },
            "round-up" => request with { RoundUpAmount = 0.06m },
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        };
        var savesBefore = _repository.SaveChangesCallCount;

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        var expense = _repository.Expenses.Single();
        using (new AssertionScope())
        {
            expense.OfferEndDate.Should().Be(OfferEnd);
            expense.CreditCard!.Name.Should().Be("BaAmex");
            expense.InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_AddingAnOfferToAChargeOnAPaidStatement_Throws()
    {
        var request = OfferChargeRequestOnTrackedCards();
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, request with { OfferEndDate = null }));
        MarkStatementPaid("BaAmex", 2026, 9);
        var savesBefore = _repository.SaveChangesCallCount;

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        using (new AssertionScope())
        {
            _repository.Expenses.Single().OfferEndDate.Should().BeNull();
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_KeptOffer_DateMovedEarlierWithAnEndDateBeforeTheOldDate_Saves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, OfferChargeRequestOnTrackedCards()));
        var request = OfferChargeRequestOnTrackedCards() with
        {
            Date = new DateOnly(2026, 8, 1), InvoiceDate = new DateOnly(2026, 8, 1), OfferEndDate = new DateOnly(2026, 9, 2)
        };

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        using (new AssertionScope())
        {
            result.Date.Should().Be(new DateOnly(2026, 8, 1));
            result.OfferEndDate.Should().Be(new DateOnly(2026, 9, 2));
        }
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-09")]
    public async Task UpdateExpenseAsync_MovingAnUnpaidChargeIntoAPaidStatement_Throws()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 10, 1))));
        MarkStatementPaid("BaAmex", 2026, 9);

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 10, 1));
        _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
    }

    [Fact]
    public async Task UpdateExpenseAsync_BankExpenseBecomingAChargeOnAPaidStatement_Throws()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));
        MarkStatementPaid("BaAmex", 2026, 9);

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(11)]
    public async Task UpdateExpenseAsync_UnpaidCharge_MovesToAnEarlierOrLaterUnpaidStatement(int month)
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        MarkStatementPaid("BaAmex", 2026, 10);

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, month, 1))));

        result.InvoiceDate.Should().Be(new DateOnly(2026, month, 1));
    }

    [Fact]
    public async Task UpdateExpenseAsync_LegacySettledChargeOnAPaidStatement_DateChange_Throws()
    {
        var added = await AddChargeOnPaidStatementAsync();
        var expense = _repository.Expenses.Single();
        expense.Settle(_repository.Accounts.Single(a => a.Name == "Barclays"), new DateOnly(2026, 10, 3));
        var request = CardExpenseRequest(new DateOnly(2026, 9, 1)) with { Date = new DateOnly(2026, 10, 4), PaymentSource = "Barclays" };

        var act = async () => await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        expense.Date.Should().Be(new DateOnly(2026, 10, 3));
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-09")]
    public async Task DeleteExpenseAsync_ChargeOnAPaidStatement_ThrowsAndKeepsTheCharge()
    {
        var added = await AddChargeOnPaidStatementAsync();
        var savesBefore = _repository.SaveChangesCallCount;

        var act = async () => await _sut.DeleteExpenseAsync(added.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        using (new AssertionScope())
        {
            _repository.Expenses.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.DeleteExpense");
        }
    }

    [Fact]
    public async Task DeleteExpenseAsync_ChargeOnAnUnpaidStatement_IsDeleted()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        MarkStatementPaid("BaAmex", 2026, 10);

        await _sut.DeleteExpenseAsync(added.Id);

        _repository.Expenses.Should().BeEmpty();
    }

    [Fact]
    public async Task AddExpenseAsync_BankExpense_CreatesNoStatement()
    {
        await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));

        _repository.CardStatements.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateExpenseAsync_BankExpenseMovedOntoACard_CreatesTheStatement()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));

        await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 10, 1))));

        StatementMonthsOf("BaAmex").Should().Equal((2026, 10));
    }

    [Fact]
    public async Task UpdateExpenseAsync_InvoiceMonthChanged_CreatesTheStatementOfTheNewMonth()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));

        await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 10, 1))));
        await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, CardExpenseRequest(new DateOnly(2026, 10, 1)) with { Value = 7m }));

        StatementMonthsOf("BaAmex").Should().Equal((2026, 9), (2026, 10));
    }

    [Fact]
    public async Task UpdateExpenseAsync_DescriptionOfAChargeOnAPaidStatement_ReturnsStatementPaidStatus()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { PaymentSource = null, CardTag = "ChaseMaster4023" }));
        MarkStatementPaid("ChaseMaster4023", 2026, 7);

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, ValidCreateRequest() with
        {
            Description = "Renamed",
            PaymentSource = null,
            CardTag = "ChaseMaster4023",
            InvoiceDate = new DateOnly(2026, 7, 1)
        }));

        using (new AssertionScope())
        {
            result.Description.Should().Be("Renamed");
            result.PaymentStatus.Should().Be("CreditCardStatementPaid");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_LegacySettledChargeEditedFromMonthly_KeepsItsChargeDate()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest() with { PaymentSource = null, CardTag = "ChaseMaster4023" }));
        var charge = _repository.Expenses.Single(e => e.Id == added.Id);
        charge.Settle(_repository.Accounts.Single(a => a.Name == "Barclays"), new DateOnly(2026, 8, 4));
        MarkStatementPaid("ChaseMaster4023", 2026, 7);

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, ValidCreateRequest() with
        {
            Date = new DateOnly(2026, 8, 4),
            Description = "Renamed",
            PaymentSource = "Barclays",
            CardTag = "ChaseMaster4023"
        }));

        using (new AssertionScope())
        {
            result.Description.Should().Be("Renamed");
            result.PaymentStatus.Should().Be("CreditCardSettled");
            charge.ChargeDate.Should().Be(new DateOnly(2026, 7, 15));
            charge.Date.Should().Be(new DateOnly(2026, 8, 4));
            charge.InvoiceDate.Should().Be(new DateOnly(2026, 7, 1));
        }
    }

    private const string LaterUnpaidStatementMessage = "Charges can only move to a later, unpaid statement.";
    private const string InvalidStatementMonthMessage = "The statement month is not a valid month.";

    private Task<ExpenseDTO> MoveAsync(Guid id, int year, int month) =>
        _sut.MoveToStatementAsync(id, new MoveChargeToStatementDTO { Year = year, Month = month });

    [Fact]
    public async Task MoveToStatementAsync_UnpaidCharge_MovesToTheLaterStatementAndCreatesIt()
    {
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        _calendarSyncTrigger.InvoiceChecks.Clear();
        var savesBefore = _repository.SaveChangesCallCount;

        var result = await MoveAsync(added.Id, 2026, 12);

        using (new AssertionScope())
        {
            result.InvoiceDate.Should().Be(new DateOnly(2026, 12, 1));
            _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 12, 1));
            _repository.CardStatements.Should().ContainSingle(s => s.IsFor(card.Id, 2026, 12));
            _repository.SaveChangesCallCount.Should().Be(savesBefore + 1);
            _calendarSyncTrigger.InvoiceChecks.Should().Equal((card.Id, new DateOnly(2026, 9, 1)), (card.Id, new DateOnly(2026, 12, 1)));
            _tracer.ShouldHaveSucceededSpan("CashFlow.ExpenseService.MoveToStatement").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(added.Id.ToString());
        }
    }

    [Theory]
    [InlineData(2026, 9, LaterUnpaidStatementMessage)]
    [InlineData(2026, 8, LaterUnpaidStatementMessage)]
    [InlineData(2026, 13, InvalidStatementMonthMessage)]
    [InlineData(0, 10, InvalidStatementMonthMessage)]
    public async Task MoveToStatementAsync_TargetNotLaterOrInvalid_ThrowsAndChangesNothing(int year, int month, string message)
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        var savesBefore = _repository.SaveChangesCallCount;

        var act = async () => await MoveAsync(added.Id, year, month);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
        using (new AssertionScope())
        {
            _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.MoveToStatement");
        }
    }

    [Fact]
    public async Task MoveToStatementAsync_TargetStatementPaid_Throws()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        MarkStatementPaid("BaAmex", 2026, 10);

        var act = async () => await MoveAsync(added.Id, 2026, 10);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(LaterUnpaidStatementMessage);
        _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
        _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.MoveToStatement");
    }

    [Fact]
    public async Task MoveToStatementAsync_OtherCardsPaidStatementInTheTargetMonth_Moves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1))));
        MarkStatementPaid("BarclaysPlatinumVisa8003", 2026, 10);

        var result = await MoveAsync(added.Id, 2026, 10);

        result.InvoiceDate.Should().Be(new DateOnly(2026, 10, 1));
    }

    [Fact]
    public async Task MoveToStatementAsync_ChargeOnAPaidStatement_ThrowsTheLockMessage()
    {
        var added = await AddChargeOnPaidStatementAsync();

        var act = async () => await MoveAsync(added.Id, 2026, 10);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(PaidStatementMessage);
        _repository.Expenses.Single().InvoiceDate.Should().Be(new DateOnly(2026, 9, 1));
    }

    [Fact]
    public async Task MoveToStatementAsync_BankExpense_Throws()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, ValidCreateRequest()));

        var act = async () => await MoveAsync(added.Id, 2026, 12);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Only an unpaid card charge can move to another statement.");
    }

    [Fact]
    public async Task MoveToStatementAsync_UnknownExpense_ThrowsNotFound()
    {
        var act = async () => await MoveAsync(Guid.NewGuid(), 2026, 12);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    private ExpenseCreateRequest PendingChargeRequest()
    {
        _repository.CardAccounts.Single(card => card.Name == "BaAmex").SetTracksPendingCharges(true);
        return CardExpenseRequest(new DateOnly(2026, 9, 1)) with { IsPending = true };
    }

    [Fact]
    public async Task AddExpenseAsync_PendingOnACardThatDoesNotTrackIt_ThrowsAndSavesNothing()
    {
        var act = () => _sut.AddExpenseAsync(ToCreateDto(_repository, CardExpenseRequest(new DateOnly(2026, 9, 1)) with { IsPending = true }));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("This card doesn't track pending charges.");
        using (new AssertionScope())
        {
            _repository.Expenses.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.AddExpense");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_ConfirmAPendingChargeAndMoveItToABank_Saves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, PendingChargeRequest()));
        var request = PendingChargeRequest() with { IsPending = false, CardTag = null, InvoiceDate = null, PaymentSource = "Barclays" };

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        using (new AssertionScope())
        {
            result.IsPending.Should().BeFalse();
            result.PaymentSourceBankName.Should().Be("Barclays");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_RefundTurnedIntoAPendingCharge_Saves()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, PendingChargeRequest() with { Value = -40m, IsPending = false }));

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, PendingChargeRequest() with { Value = 40m }));

        result.IsPending.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateExpenseAsync_MarkedPendingOnAPaidStatement_ThrowsAndChangesNothing()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, PendingChargeRequest() with { IsPending = false }));
        MarkStatementPaid("BaAmex", 2026, 9);
        var savesBefore = _repository.SaveChangesCallCount;

        var act = () => _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, PendingChargeRequest()));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("A charge on a paid statement can't be pending.");
        using (new AssertionScope())
        {
            _repository.Expenses.Single().IsPending.Should().BeFalse();
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    public async Task UpdateExpenseAsync_AlreadyPendingOnAPaidStatement_CanStayPendingWhenRenamed()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, PendingChargeRequest()));
        MarkStatementPaid("BaAmex", 2026, 9);

        var result = await _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, PendingChargeRequest() with { Description = "Renamed" }));

        using (new AssertionScope())
        {
            result.Description.Should().Be("Renamed");
            result.IsPending.Should().BeTrue();
        }
    }

    [Fact]
    public async Task ConfirmExpenseAsync_OnAPaidStatement_ConfirmsWithoutNotifyingTheCalendar()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, PendingChargeRequest()));
        MarkStatementPaid("BaAmex", 2026, 9);
        _calendarSyncTrigger.InvoiceChecks.Clear();
        var savesBefore = _repository.SaveChangesCallCount;

        var result = await _sut.ConfirmExpenseAsync(added.Id);

        using (new AssertionScope())
        {
            result.IsPending.Should().BeFalse();
            _repository.Expenses.Single().IsPending.Should().BeFalse();
            _repository.SaveChangesCallCount.Should().Be(savesBefore + 1);
            _calendarSyncTrigger.InvoiceChecks.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task ConfirmExpenseAsync_AConfirmedCharge_ThrowsAndSavesNothing()
    {
        var added = await _sut.AddExpenseAsync(ToCreateDto(_repository, PendingChargeRequest() with { IsPending = false }));
        var savesBefore = _repository.SaveChangesCallCount;

        var act = () => _sut.ConfirmExpenseAsync(added.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("This charge is not pending.");
        using (new AssertionScope())
        {
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.ConfirmExpense");
        }
    }

    private async Task<ExpenseDTO> AddOfferChargeWithARefundAppliedToItAsync()
    {
        var added = await AddOfferChargeWithAPaymentTowardsItAsync();
        var card = _repository.CardAccounts.Single(c => c.Name == "BaAmex");
        var refund = Expense.Create(new DateOnly(2026, 9, 20), "Refund", -2.50m, MercadoFixture, null, card);
        refund.DecideRefund([RefundTarget.ForOffer(added.Id, 2.50m)]);
        _repository.Expenses.Add(refund);
        return added;
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-11")]
    [InlineData("delete")]
    [InlineData("remove the offer")]
    [InlineData("change card")]
    [InlineData("lower below what is covered")]
    public async Task PurchaseWithARefundApplied_IsProtected(string change)
    {
        var added = await AddOfferChargeWithARefundAppliedToItAsync();
        var savesBefore = _repository.SaveChangesCallCount;
        var original = OfferChargeRequestOnTrackedCards();
        var request = change switch
        {
            "remove the offer" => original with { OfferEndDate = null },
            "change card" => original with { CardTag = "BarclaysPlatinumVisa8003" },
            "lower below what is covered" => original with { Value = 102.49m },
            _ => original
        };

        Func<Task> act = change == "delete"
            ? () => _sut.DeleteExpenseAsync(added.Id)
            : () => _sut.UpdateExpenseAsync(added.Id, ToUpdateDto(_repository, request));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("A refund is applied to this offer. Change the refund first.");
        using (new AssertionScope())
        {
            var purchase = _repository.Expenses.Single(expense => expense.Id == added.Id);
            purchase.Value.Should().Be(102.94m);
            purchase.OfferEndDate.Should().Be(OfferEnd);
            purchase.CreditCard!.Name.Should().Be("BaAmex");
            _repository.SaveChangesCallCount.Should().Be(savesBefore);
            _tracer.ShouldHaveFailedSpan<ArgumentException>(
                change == "delete" ? "CashFlow.ExpenseService.DeleteExpense" : "CashFlow.ExpenseService.UpdateExpense");
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-11")]
    public async Task PurchaseWithARefundApplied_CanBeLoweredToWhatIsCovered()
    {
        var added = await AddOfferChargeWithARefundAppliedToItAsync();

        var result = await _sut.UpdateExpenseAsync(
            added.Id, ToUpdateDto(_repository, OfferChargeRequestOnTrackedCards() with { Value = 102.50m }));

        result.Value.Should().Be(102.50m);
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-11")]
    public async Task PurchaseWithARefundApplied_CanBeDeletedOnceTheChoiceIsRemoved()
    {
        var added = await AddOfferChargeWithARefundAppliedToItAsync();
        _repository.Expenses.Single(expense => expense.IsCardRefund).ClearRefundChoice();

        await _sut.DeleteExpenseAsync(added.Id);

        _repository.Expenses.Should().ContainSingle().Which.IsCardRefund.Should().BeTrue();
    }

    private static readonly DateOnly TrackedPaymentDate = new(2026, 10, 20);

    private Account Barclays => _repository.Accounts.First(account => account.Name == "Barclays");

    private (Account Card, PotOperation Withdrawal) SeedTrackedCardPaidWithAPotWithdrawal()
    {
        var card = TestAccounts.TrackedPaypal();
        _repository.Accounts.Add(card);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 10, 10), "Argos", 82.40m, MercadoFixture, null, card));
        _repository.Transfers.Add(Transfer.CreateCardPayment(TrackedPaymentDate, Barclays, card, 113.24m, null, TrackedPaymentDate));
        return (card, TestPotWithdrawals.SeedOnCard(_repository, card, 30.84m, new DateOnly(2026, 10, 12), new DateOnly(2026, 11, 1)));
    }

    private Expense SeedRecorded(PotOperation withdrawal) =>
        TestPotWithdrawals.SeedRecorded(_repository, withdrawal, Barclays, TrackedPaymentDate);

    private Expense SeedPurchaseBeforeThePayment(Account card)
    {
        var purchase = Expense.Create(new DateOnly(2026, 10, 14), "Tesco", 20m, _repository.Categories.First(), null, card);
        _repository.Expenses.Add(purchase);
        return purchase;
    }

    private Task<ExpenseDTO> AddPurchaseAsync(Account card, DateOnly date) =>
        _sut.AddExpenseAsync(new() { Date = date, Description = "Boots", Value = 20m, CategoryId = _repository.Categories.First().Id, CreditCardId = card.Id });

    private IEnumerable<Guid?> RecordedOperations() => TestPotWithdrawals.RecordedIn(_repository).Select(entry => entry.OperationId);

    [Theory]
    [Trait("AC", "P74-F06-pot-withdrawals-06")]
    [InlineData(25, true)]
    [InlineData(15, false)]
    public async Task TrackedCharge_SyncsThePotWithdrawals_PurchaseAfterOrBeforeThePayment(int day, bool isKept)
    {
        var (card, withdrawal) = SeedTrackedCardPaidWithAPotWithdrawal();
        var recorded = SeedRecorded(withdrawal);

        await AddPurchaseAsync(card, new DateOnly(2026, 10, day));

        TestPotWithdrawals.RecordedIn(_repository).Should().Equal(isKept ? [recorded] : []);
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-11")]
    public async Task TrackedCharge_SyncsThePotWithdrawals_PaidBeforeTheyWereRecorded()
    {
        var (card, withdrawal) = SeedTrackedCardPaidWithAPotWithdrawal();

        await AddPurchaseAsync(card, new DateOnly(2026, 11, 4));

        TestPotWithdrawals.RecordedIn(_repository).Select(entry => (entry.OperationId, entry.PaymentSourceAccount, entry.Date, entry.Value))
            .Should().Equal((withdrawal.OperationId, Barclays, TrackedPaymentDate, -30.84m));
    }

    [Theory]
    [InlineData("delete")]
    [InlineData("move to a later statement")]
    public async Task TrackedCharge_SyncsThePotWithdrawals_WhenAPurchaseLeavesTheStatement(string change)
    {
        var (card, withdrawal) = SeedTrackedCardPaidWithAPotWithdrawal();
        var purchase = SeedPurchaseBeforeThePayment(card);

        await (change == "delete" ? _sut.DeleteExpenseAsync(purchase.Id) : MoveAsync(purchase.Id, 2026, 12));

        RecordedOperations().Should().Equal(withdrawal.OperationId);
    }

    [Fact]
    public async Task TrackedCharge_SyncsThePotWithdrawals_OfBothCardsWhenItChangesCard()
    {
        var (from, withdrawalOnFrom) = SeedTrackedCardPaidWithAPotWithdrawal();
        var (to, withdrawalOnTo) = SeedTrackedCardPaidWithAPotWithdrawal();
        SeedRecorded(withdrawalOnTo);
        var purchase = SeedPurchaseBeforeThePayment(from);

        await _sut.UpdateExpenseAsync(
            purchase.Id,
            new() { Date = purchase.Date, Description = purchase.Description, Value = 20m, CategoryId = purchase.Category.Id, CreditCardId = to.Id });

        RecordedOperations().Should().Equal(withdrawalOnFrom.OperationId);
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-08")]
    public async Task MovePaidPotWithdrawal_IsRefused()
    {
        var (_, withdrawal) = SeedTrackedCardPaidWithAPotWithdrawal();
        var recorded = SeedRecorded(withdrawal);
        var charge = withdrawal.Expenses.Single();

        var act = () => MoveAsync(charge.Id, 2026, 12);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("This pot withdrawal is paid. Change or delete its card payment first.");
        using (new AssertionScope())
        {
            charge.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
            TestPotWithdrawals.RecordedIn(_repository).Should().Equal(recorded);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.ExpenseService.MoveToStatement");
        }
    }
}
