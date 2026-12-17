using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.Tests;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AccountTransferServiceTests
{
    private static readonly DateOnly Date = new(2026, 9, 10);

    private readonly StubCashFlowRepository _repository;
    private readonly FakeTimeProvider _clock;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AccountTransferService> _logger;
    private readonly FakeCreditCardCalendarSyncService _calendarSync;
    private readonly AccountTransferService _sut;
    private readonly Account _itau = TestAccounts.Bank("Itaú", currency: Currency.BRL);

    public AccountTransferServiceTests()
    {
        _repository = new StubCashFlowRepository(seedDefaultBanks: true);
        _repository.Accounts.Add(_itau);
        _clock = TestClock.At();
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AccountTransferService>();
        _calendarSync = new FakeCreditCardCalendarSyncService();
        _sut = new AccountTransferService(_repository, _clock, _tracer, _logger, _calendarSync);
    }

    private Account Named(string name) => _repository.Accounts.First(a => a.Name == name);

    private Guid IdOf(string name) => Named(name).Id;

    private AccountTransferCreateDTO CreateRequest(
        string source = "Barclays", string destination = "Chase", decimal? destinationAmount = null, DateOnly? date = null) => new()
    {
        Date = date ?? Date,
        SourceAccountId = IdOf(source),
        DestinationAccountId = IdOf(destination),
        Amount = 100m,
        DestinationAmount = destinationAmount,
        Note = "Top-up"
    };

    private AccountTransferUpdateDTO UpdateRequest(
        string source, string destination, decimal amount, decimal? destinationAmount = null) => new()
    {
        Date = Date,
        SourceAccountId = IdOf(source),
        DestinationAccountId = IdOf(destination),
        Amount = amount,
        DestinationAmount = destinationAmount,
        Note = "Corrected"
    };

    private Account AddMinimal(string name, Capability capability)
    {
        var account = Account.CreateWithCapabilities(name, Currency.GBP, new HashSet<Capability> { capability });
        _repository.Accounts.Add(account);
        return account;
    }

    private Transfer SeedTransfer(Account source, Account destination, decimal amount)
    {
        var transfer = Transfer.Create(Date, source, destination, amount, null, note: null, TestClock.Today);
        _repository.Transfers.Add(transfer);
        return transfer;
    }

    private void ShouldHaveRejected(string operation, int transfersBefore = 0)
    {
        using (new AssertionScope())
        {
            _repository.Transfers.Should().HaveCount(transfersBefore);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>($"CashFlow.AccountTransferService.{operation}");
            _logger.Entries.Should().NotContain(entry => entry.Exception != null || entry.Level >= LogLevel.Warning);
        }
    }

    [Fact]
    public async Task AddAsync_SameCurrency_SavesAndReturnsTheAmountOnBothSides()
    {
        var result = await _sut.AddAsync(CreateRequest());

        using (new AssertionScope())
        {
            result.Date.Should().Be(Date);
            result.SourceAccountName.Should().Be("Barclays");
            result.SourceCurrency.Should().Be("GBP");
            result.DestinationAccountName.Should().Be("Chase");
            result.DestinationCurrency.Should().Be("GBP");
            result.Amount.Should().Be(100m);
            result.DestinationAmount.Should().Be(100m);
            result.Note.Should().Be("Top-up");
            _repository.Transfers.Should().ContainSingle().Which.DestinationAmount.Should().BeNull();
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.AddTransfer").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        }
    }

    [Fact]
    public async Task AddAsync_CrossCurrency_StoresAndReturnsTheDestinationAmount()
    {
        var result = await _sut.AddAsync(CreateRequest(destination: "Itaú", destinationAmount: 640.50m));

        using (new AssertionScope())
        {
            result.DestinationCurrency.Should().Be("BRL");
            result.DestinationAmount.Should().Be(640.50m);
            _repository.Transfers.Should().ContainSingle().Which.DestinationAmount.Should().Be(640.50m);
        }
    }

    [Fact]
    [Trait("AC", "P60-F03-generic-account-to-account-transfer-02")]
    public async Task AddAsync_SourceWithoutCanSendTransfers_RejectedAndNothingSaved()
    {
        AddMinimal("Receiver", Capability.CanReceiveTransfers);

        var act = () => _sut.AddAsync(CreateRequest(source: "Receiver", destination: "Barclays"));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Transfers from Receiver to Barclays are not allowed.");
        ShouldHaveRejected("AddTransfer");
    }

    [Fact]
    [Trait("AC", "P60-F03-generic-account-to-account-transfer-02")]
    public async Task AddAsync_DestinationWithoutCanReceiveTransfers_RejectedAndNothingSaved()
    {
        AddMinimal("Sender", Capability.CanSendTransfers);

        var act = () => _sut.AddAsync(CreateRequest(source: "Barclays", destination: "Sender"));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Transfers from Barclays to Sender are not allowed.");
        ShouldHaveRejected("AddTransfer");
    }

    [Fact]
    public async Task AddAsync_UnknownAccount_RejectedWithAccountMessage()
    {
        var unknownId = Guid.NewGuid();
        var request = new AccountTransferCreateDTO
        {
            Date = Date,
            SourceAccountId = IdOf("Barclays"),
            DestinationAccountId = unknownId,
            Amount = 100m
        };

        var act = () => _sut.AddAsync(request);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage($"Account '{unknownId}' was not found.");
        ShouldHaveRejected("AddTransfer");
    }

    [Fact]
    public async Task AddAsync_DatedAfterToday_RejectedAndNothingSaved()
    {
        var act = () => _sut.AddAsync(CreateRequest(date: TestClock.Today.AddDays(1)));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Date must not be in the future.");
        ShouldHaveRejected("AddTransfer");
    }

    [Fact]
    public async Task AddAsync_WhenSaveFails_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextSave = true;

        var act = () => _sut.AddAsync(CreateRequest());

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AccountTransferService.AddTransfer");
    }

    [Fact]
    public async Task UpdateAsync_ExistingTransfer_UpdatesInPlace()
    {
        var transfer = SeedTransfer(Named("Barclays"), Named("Chase"), 50m);

        var result = await _sut.UpdateAsync(transfer.Id, UpdateRequest("Chase", "Itaú", 80m, destinationAmount: 512.40m));

        using (new AssertionScope())
        {
            result.Id.Should().Be(transfer.Id);
            transfer.SourceAccount.Name.Should().Be("Chase");
            transfer.DestinationAccount.Name.Should().Be("Itaú");
            transfer.Amount.Should().Be(80m);
            transfer.DestinationAmount.Should().Be(512.40m);
            transfer.Note.Should().Be("Corrected");
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.UpdateTransfer").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(transfer.Id.ToString());
        }
    }

    [Fact]
    public async Task UpdateAsync_PairNotAllowed_KeepsTheStoredTransfer()
    {
        var transfer = SeedTransfer(Named("Barclays"), Named("Chase"), 50m);
        AddMinimal("Receiver", Capability.CanReceiveTransfers);

        var act = () => _sut.UpdateAsync(transfer.Id, UpdateRequest("Receiver", "Chase", 50m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Transfers from Receiver to Chase are not allowed.");
        using (new AssertionScope())
        {
            transfer.SourceAccount.Name.Should().Be("Barclays");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountTransferService.UpdateTransfer");
        }
    }

    [Fact]
    public async Task UpdateAsync_UnknownTransfer_ThrowsKeyNotFound()
    {
        var act = () => _sut.UpdateAsync(Guid.NewGuid(), UpdateRequest("Barclays", "Chase", 50m));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AccountTransferService.UpdateTransfer");
    }

    [Fact]
    public async Task DeleteAsync_ExistingTransfer_RemovesAndSaves()
    {
        var transfer = SeedTransfer(Named("Barclays"), Named("Chase"), 50m);

        await _sut.DeleteAsync(transfer.Id);

        using (new AssertionScope())
        {
            _repository.Transfers.Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.DeleteTransfer").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(transfer.Id.ToString());
        }
    }

    [Fact]
    public async Task DeleteAsync_UnknownTransfer_ThrowsKeyNotFound()
    {
        var act = () => _sut.DeleteAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AccountTransferService.DeleteTransfer");
    }

    [Fact]
    public void GetDestinations_Bank_ListsOtherActiveAccountsByName()
    {
        _repository.Accounts.Add(Account.CreateWithCapabilities(
            "Closed", Currency.GBP, AccountTemplates.CapabilitiesOf(AccountTemplate.Bank), isActive: false));

        var result = _sut.GetDestinations(IdOf("Barclays"));

        using (new AssertionScope())
        {
            result.Select(option => option.Name).Should().Equal("Chase", "Itaú", "Trading212");
            result.Single(option => option.Name == "Itaú").Currency.Should().Be("BRL");
            result.Single(option => option.Name == "Itaú").Id.Should().Be(_itau.Id);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.GetTransferDestinations").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(IdOf("Barclays").ToString());
        }
    }

    [Fact]
    public void GetDestinations_AccountThatCannotSend_ReturnsEmpty()
    {
        var receiver = AddMinimal("Receiver", Capability.CanReceiveTransfers);

        _sut.GetDestinations(receiver.Id).Should().BeEmpty();
    }

    [Fact]
    public void GetSources_Bank_ListsOtherActiveAccountsByName()
    {
        var result = _sut.GetSources(_itau.Id);

        result.Select(option => option.Name).Should().Equal("Barclays", "Chase", "Trading212");
    }

    [Fact]
    public void GetSources_AccountThatCannotReceive_ReturnsEmpty()
    {
        var sender = AddMinimal("Sender", Capability.CanSendTransfers);

        _sut.GetSources(sender.Id).Should().BeEmpty();
    }

    [Fact]
    public void GetDestinations_UnknownAccount_ThrowsKeyNotFound()
    {
        var act = () => _sut.GetDestinations(Guid.NewGuid());

        act.Should().Throw<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AccountTransferService.GetTransferDestinations");
    }

    [Fact]
    public void GetSources_UnknownAccount_ThrowsKeyNotFound()
    {
        var act = () => _sut.GetSources(Guid.NewGuid());

        act.Should().Throw<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AccountTransferService.GetTransferSources");
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-10")]
    public async Task UpdateAsync_StatementPayment_ThrowsConflictAndChangesNothing()
    {
        var payment = SeedStatementPayment();

        var act = () => _sut.UpdateAsync(payment.Id, UpdateRequest("Barclays", "Chase", 50m));

        await act.Should().ThrowAsync<StatementPaymentConflictException>()
            .WithMessage("This transfer pays a card statement; unmark the statement instead.");
        using (new AssertionScope())
        {
            payment.Amount.Should().Be(40m);
            payment.DestinationAccount.Name.Should().Be("Amex");
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<StatementPaymentConflictException>("CashFlow.AccountTransferService.UpdateTransfer");
        }
    }

    [Fact]
    [Trait("AC", "P60-F08-statement-payment-and-card-screen-10")]
    public async Task DeleteAsync_StatementPayment_ThrowsConflictAndKeepsIt()
    {
        var payment = SeedStatementPayment();

        var act = () => _sut.DeleteAsync(payment.Id);

        await act.Should().ThrowAsync<StatementPaymentConflictException>()
            .WithMessage("This transfer pays a card statement; unmark the statement instead.");
        using (new AssertionScope())
        {
            _repository.Transfers.Should().ContainSingle().Which.Should().BeSameAs(payment);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<StatementPaymentConflictException>("CashFlow.AccountTransferService.DeleteTransfer");
        }
    }

    [Fact]
    public void GetDestinations_FromABank_NeverOffersACard()
    {
        _repository.Accounts.Add(TestAccounts.CreditCard("Amex"));

        _sut.GetDestinations(IdOf("Barclays")).Select(option => option.Name).Should().NotContain("Amex");
    }

    private Transfer SeedStatementPayment() => TestTransfers.SeedStatementPayment(_repository, Named("Barclays"), Date);

    private Account SeedCardWithCredit(decimal credit)
    {
        var card = TestAccounts.CreditCard("Amex");
        _repository.Accounts.Add(card);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 8, 5), "Refund", -credit, Category.Create("Mercado"), null, card));
        return card;
    }

    private Task<AccountTransferDTO> AddCreditRefund(decimal amount, decimal? destinationAmount = null, DateOnly? date = null, string card = "Amex") =>
        _sut.AddCreditRefundAsync(new AccountTransferCreateDTO
        {
            Date = date ?? Date,
            SourceAccountId = IdOf(card),
            DestinationAccountId = IdOf("Barclays"),
            Amount = amount,
            DestinationAmount = destinationAmount,
            Note = "Issuer refund"
        });

    private async Task ShouldRefuseCreditRefund(Func<Task> act, string message, int transfersBefore = 0)
    {
        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
        ShouldHaveRejected("AddCreditRefund", transfersBefore);
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public async Task AddCreditRefundAsync_WithinCredit_WritesOneTransferOnOneSave()
    {
        SeedCardWithCredit(60m);

        var result = await AddCreditRefund(35m);

        using (new AssertionScope())
        {
            result.SourceAccountName.Should().Be("Amex");
            result.DestinationAccountName.Should().Be("Barclays");
            result.Amount.Should().Be(35m);
            result.DestinationAmount.Should().Be(35m);
            result.Note.Should().Be("Issuer refund");
            _repository.Transfers.Should().ContainSingle().Which.IsCreditRefund.Should().BeTrue();
            _repository.CardStatements.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Year = 2026, Month = 9, IsPaid = false });
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.AddCreditRefund").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.Id.ToString());
        }
    }

    [Fact]
    public async Task AddCreditRefundAsync_MonthAlreadyHasAStatement_KeepsIt()
    {
        var card = SeedCardWithCredit(60m);
        var september = CardStatement.Create(card, 2026, 9);
        _repository.CardStatements.Add(september);

        await AddCreditRefund(35m);

        _repository.CardStatements.Should().ContainSingle().Which.Should().BeSameAs(september);
    }

    [Fact]
    public async Task AddCreditRefundAsync_InactiveCard_IsAllowed()
    {
        SeedCardWithCredit(60m).SetActive(false);

        await AddCreditRefund(60m);

        _repository.Transfers.Should().ContainSingle();
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public async Task AddCreditRefundAsync_AboveTheCredit_ThrowsWithTheFigure()
    {
        SeedCardWithCredit(35m);

        await ShouldRefuseCreditRefund(() => AddCreditRefund(35.01m), "The card's credit is 35.00 GBP.");
    }

    [Fact]
    [UseCulture("pt-BR")]
    public async Task AddCreditRefundAsync_AboveTheCredit_FormatsTheFigureWithInvariantCulture()
    {
        SeedCardWithCredit(1234.5m);

        await ShouldRefuseCreditRefund(() => AddCreditRefund(2000m), "The card's credit is 1,234.50 GBP.");
    }

    [Fact]
    public async Task AddCreditRefundAsync_DatedBeforeTheCreditArose_IsRefusedByTheLedgerGuard()
    {
        SeedCardWithCredit(60m);

        await ShouldRefuseCreditRefund(
            () => AddCreditRefund(35m, date: new DateOnly(2026, 7, 15)),
            "On that date the card had less credit than this refund; choose a later date.");
    }

    private void SeedTrackedCardOverpaidByForty()
    {
        var paypal = TestAccounts.TrackedPaypal();
        _repository.Accounts.Add(paypal);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 8, 20), "Argos", 60m, Category.Create("Mercado"), null, paypal));
        var firstDate = new DateOnly(2026, 9, 6);
        _repository.Transfers.Add(Transfer.CreateCardPayment(firstDate, Named("Barclays"), paypal, 70m, null, firstDate));
        _repository.Transfers.Add(Transfer.CreateCardPayment(Date, Named("Barclays"), paypal, 30m, null, Date));
    }

    [Theory]
    [InlineData(10, 40)]
    [InlineData(6, 10)]
    public async Task CreditRefund_OnATrackedCard_SendsTheCreditItsPaymentsLeftOnThatDate(int day, decimal amount)
    {
        SeedTrackedCardOverpaidByForty();

        await AddCreditRefund(amount, date: new DateOnly(2026, 9, day), card: "Paypal Credit");

        _repository.Transfers.Should().ContainSingle(transfer => transfer.IsCreditRefund).Which.Amount.Should().Be(amount);
    }

    [Fact]
    public async Task CreditRefund_OnATrackedCard_SendsTheCreditOfARefundOnAnOpenStatement()
    {
        var paypal = TestAccounts.TrackedPaypal();
        _repository.Accounts.Add(paypal);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 8), "Refund", -30m, Category.Create("Mercado"), null, paypal));

        await AddCreditRefund(30m, date: new DateOnly(2026, 10, 2), card: "Paypal Credit");

        _repository.Transfers.Should().ContainSingle(transfer => transfer.IsCreditRefund).Which.Amount.Should().Be(30m);
    }

    [Theory]
    [InlineData(6, 10.01)]
    [InlineData(5, 10)]
    public async Task CreditRefund_OnATrackedCard_AboveTheCreditOnThatDate_IsRefused(int day, decimal amount)
    {
        SeedTrackedCardOverpaidByForty();

        await ShouldRefuseCreditRefund(
            () => AddCreditRefund(amount, date: new DateOnly(2026, 9, day), card: "Paypal Credit"),
            "On that date the card had less credit than this refund; choose a later date.",
            transfersBefore: 2);
    }

    [Fact]
    public async Task AddCreditRefundAsync_WithADestinationAmount_Throws()
    {
        SeedCardWithCredit(60m);

        await ShouldRefuseCreditRefund(() => AddCreditRefund(35m, destinationAmount: 35m), "A card credit refund has no destination amount.");
    }

    [Fact]
    public async Task AddCreditRefundAsync_UnknownAccount_Throws()
    {
        var unknown = Guid.NewGuid();

        var act = () => _sut.AddCreditRefundAsync(new AccountTransferCreateDTO
        {
            Date = Date,
            SourceAccountId = unknown,
            DestinationAccountId = IdOf("Barclays"),
            Amount = 10m
        });

        await ShouldRefuseCreditRefund(act, $"Account '{unknown}' was not found.");
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public async Task UpdateAsync_CreditRefund_ThrowsConflictAndChangesNothing()
    {
        var refund = TestTransfers.SeedCreditRefund(_repository, Named("Barclays"), Date);

        var act = () => _sut.UpdateAsync(refund.Id, UpdateRequest("Barclays", "Chase", 10m));

        await act.Should().ThrowAsync<StatementPaymentConflictException>()
            .WithMessage("This transfer refunds card credit; delete it from the card or bank screen instead.");
        using (new AssertionScope())
        {
            refund.Amount.Should().Be(40m);
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<StatementPaymentConflictException>("CashFlow.AccountTransferService.UpdateTransfer");
        }
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public async Task DeleteAsync_CreditRefund_ThrowsConflictAndKeepsIt()
    {
        var refund = TestTransfers.SeedCreditRefund(_repository, Named("Barclays"), Date);

        var act = () => _sut.DeleteAsync(refund.Id);

        await act.Should().ThrowAsync<StatementPaymentConflictException>()
            .WithMessage("This transfer refunds card credit; delete it from the card or bank screen instead.");
        using (new AssertionScope())
        {
            _repository.Transfers.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<StatementPaymentConflictException>("CashFlow.AccountTransferService.DeleteTransfer");
        }
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public async Task DeleteCreditRefundAsync_CreditRefund_RestoresTheCreditKeepsTheStatementAndTriggersTheCardSync()
    {
        var card = SeedCardWithCredit(60m);
        await AddCreditRefund(35m);
        var saveCountBefore = _repository.SaveChangesCallCount;
        var refundId = _repository.Transfers.Single().Id;

        await _sut.DeleteCreditRefundAsync(refundId);

        using (new AssertionScope())
        {
            _repository.Transfers.Should().BeEmpty();
            _repository.CardStatements.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Year = 2026, Month = 9, IsPaid = false });
            _repository.SaveChangesCallCount.Should().Be(saveCountBefore + 1);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(card.Id);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.DeleteCreditRefund").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(refundId.ToString());
        }

        var refundOfTheWholeCredit = await AddCreditRefund(60m);
        refundOfTheWholeCredit.Amount.Should().Be(60m);
    }

    [Fact]
    public async Task DeleteCreditRefundAsync_InactiveCard_IsAllowed()
    {
        var card = SeedCardWithCredit(60m);
        await AddCreditRefund(35m);
        card.SetActive(false);

        await _sut.DeleteCreditRefundAsync(_repository.Transfers.Single().Id);

        using (new AssertionScope())
        {
            _repository.Transfers.Should().BeEmpty();
            _calendarSync.TriggeredCreditCardIds.Should().Equal(card.Id);
        }
    }

    [Fact]
    public async Task DeleteCreditRefundAsync_OrdinaryTransfer_ThrowsAndKeepsIt()
    {
        var transfer = SeedTransfer(Named("Barclays"), Named("Chase"), 50m);

        var act = () => _sut.DeleteCreditRefundAsync(transfer.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("This transfer is not a card credit refund.");
        using (new AssertionScope())
        {
            _repository.Transfers.Should().ContainSingle();
            _repository.SaveChangesCallCount.Should().Be(0);
            _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountTransferService.DeleteCreditRefund");
        }
    }

    [Fact]
    public async Task DeleteCreditRefundAsync_UnknownId_ThrowsKeyNotFound()
    {
        var act = () => _sut.DeleteCreditRefundAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.AccountTransferService.DeleteCreditRefund");
    }

    [Fact]
    public async Task DeleteCreditRefundAsync_WhenSaveFails_DoesNotTriggerTheCardSync()
    {
        var refund = TestTransfers.SeedCreditRefund(_repository, Named("Barclays"), Date);
        _repository.ThrowOnNextSave = true;

        var act = () => _sut.DeleteCreditRefundAsync(refund.Id);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AccountTransferService.DeleteCreditRefund");
    }

    private Account SeedCard(string name, decimal credit, Currency currency = Currency.GBP, bool isActive = true)
    {
        var card = Account.CreateWithCapabilities(name, currency, AccountTemplates.CapabilitiesOf(AccountTemplate.CreditCard));
        _repository.Accounts.Add(card);
        if (credit != 0m)
        {
            _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 8, 5), "Charge", -credit, Category.Create("Mercado"), null, card));
        }

        card.SetActive(isActive);
        return card;
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public void GetCardsInCredit_ListsEveryCardInCreditByName_InactiveAndOtherCurrenciesIncluded()
    {
        var visa = SeedCard("Visa", 35m);
        var amex = SeedCard("amex", 12.5m, isActive: false);
        var nubank = SeedCard("Nubank", 80m, Currency.BRL);
        SeedCard("Owing", -40m);
        SeedCard("Settled", 0m);

        var result = _sut.GetCardsInCredit();

        using (new AssertionScope())
        {
            result.Should().BeEquivalentTo(
                [
                    new { AccountId = amex.Id, Name = "amex", Currency = "GBP", IsActive = false, Credit = 12.5m },
                    new { AccountId = nubank.Id, Name = "Nubank", Currency = "BRL", IsActive = true, Credit = 80m },
                    new { AccountId = visa.Id, Name = "Visa", Currency = "GBP", IsActive = true, Credit = 35m }
                ],
                options => options.WithStrictOrdering());
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.GetCardsInCredit");
        }
    }

    [Fact]
    public void GetCardsInCredit_CreditPartlyRefundedToABank_ListsWhatIsLeft()
    {
        var visa = SeedCard("Visa", 35m);
        _repository.Transfers.Add(Transfer.CreateCreditRefund(Date, visa, Named("Barclays"), 20m, null, TestClock.Today));

        _sut.GetCardsInCredit().Should().ContainSingle().Which.Credit.Should().Be(15m);
    }

    [Fact]
    public void GetCardsInCredit_NoCards_ReturnsEmpty()
    {
        _sut.GetCardsInCredit().Should().BeEmpty();
    }

    [Fact]
    public void GetCardsInCredit_WhenTheRepositoryThrows_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        var act = () => _sut.GetCardsInCredit();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AccountTransferService.GetCardsInCredit");
    }

    private Account SeedTrackedCardWithAStatementAndAnOffer()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        _repository.Accounts.Add(card);
        var offer = Expense.Create(new DateOnly(2026, 9, 4), "Robert Dyas", 102.94m, Category.Create("Mercado"), null, card);
        offer.SetOfferEndDate(new DateOnly(2027, 1, 4));
        _repository.Expenses.AddRange([offer, Expense.Create(new DateOnly(2026, 9, 3), "Argos", 52.93m, Category.Create("Mercado"), null, card)]);
        return card;
    }

    private CardPaymentRequestDTO CardPaymentRequest(Account card, decimal amount, string bank = "Barclays") => new()
    {
        CardId = card.Id,
        BankId = IdOf(bank),
        Date = new DateOnly(2026, 10, 2),
        Amount = amount,
        Note = null
    };

    private Transfer SeedRecordedPayment(Account card, decimal amount)
    {
        var payment = Transfer.CreateCardPayment(new DateOnly(2026, 10, 2), Named("Barclays"), card, amount, null, TestClock.Today);
        _repository.Transfers.Add(payment);
        return payment;
    }

    private Transfer SeedLinkedPayment(Account card)
    {
        var payment = Transfer.CreateStatementPayment(new DateOnly(2026, 10, 2), Named("Barclays"), card, 52.93m, TestClock.Today);
        var september = CardStatement.Create(card, 2026, 9);
        september.MarkPaidBy(payment.Id);
        _repository.CardStatements.Add(september);
        _repository.Transfers.Add(payment);
        return payment;
    }

    [Fact]
    public async Task AddCardPaymentAsync_TrackedCard_SavesThePaymentAndReturnsItsAllocation()
    {
        var card = SeedTrackedCardWithAStatementAndAnOffer();

        var result = await _sut.AddCardPaymentAsync(CardPaymentRequest(card, 78.01m));

        using (new AssertionScope())
        {
            result.Amount.Should().Be(78.01m);
            result.Lines.Should().BeEquivalentTo(new object[]
            {
                new { Kind = "Statement", Year = 2026, Month = 9, Amount = 52.93m },
                new { Kind = "Offer", Description = "Robert Dyas", OfferEndDate = new DateOnly(2027, 1, 4), OfferOwedAfter = 77.86m, Amount = 25.08m }
            }, options => options.WithStrictOrdering());
            _repository.Transfers.Should().ContainSingle().Which.Id.Should().Be(result.TransferId);
            _repository.SaveChangesCallCount.Should().Be(1);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(card.Id);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.AddCardPayment").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(result.TransferId.ToString());
        }
    }

    [Fact]
    public async Task AddCardPaymentAsync_UntrackedCard_IsRefusedAndNothingSaved()
    {
        var card = TestAccounts.CreditCard("Amex");
        _repository.Accounts.Add(card);

        var act = () => _sut.AddCardPaymentAsync(CardPaymentRequest(card, 20m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(Transfer.CardDoesNotTrackPartPaymentsMessage);
        ShouldHaveRejected("AddCardPayment");
    }

    [Fact]
    public async Task UpdateCardPaymentAsync_RecordedPayment_SavesAndReturnsTheNewAllocation()
    {
        var card = SeedTrackedCardWithAStatementAndAnOffer();
        var payment = SeedRecordedPayment(card, 78.01m);

        var result = await _sut.UpdateCardPaymentAsync(payment.Id, CardPaymentRequest(card, 52.93m));

        using (new AssertionScope())
        {
            result.Lines.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Kind = "Statement", Amount = 52.93m });
            payment.Amount.Should().Be(52.93m);
            _repository.SaveChangesCallCount.Should().Be(1);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(card.Id);
        }
    }

    [Fact]
    public async Task UpdateCardPaymentAsync_StatementLinkedTransfer_IsNotFoundAndKept()
    {
        var card = SeedTrackedCardWithAStatementAndAnOffer();
        var linked = SeedLinkedPayment(card);

        var act = () => _sut.UpdateCardPaymentAsync(linked.Id, CardPaymentRequest(card, 10m));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        using (new AssertionScope())
        {
            linked.Amount.Should().Be(52.93m);
            _repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public async Task UpdateCardPaymentAsync_RequestNamesAnotherCard_IsNotFound()
    {
        var card = SeedTrackedCardWithAStatementAndAnOffer();
        var payment = SeedRecordedPayment(card, 78.01m);
        var other = TestAccounts.CreditCard("Amex", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        _repository.Accounts.Add(other);

        var act = () => _sut.UpdateCardPaymentAsync(payment.Id, CardPaymentRequest(other, 10m));

        await act.Should().ThrowAsync<KeyNotFoundException>();
        payment.Amount.Should().Be(78.01m);
    }

    [Fact]
    public async Task DeleteCardPaymentAsync_RecordedPayment_RemovesItAndTriggersTheCardSync()
    {
        var card = SeedTrackedCardWithAStatementAndAnOffer();
        var payment = SeedRecordedPayment(card, 78.01m);

        await _sut.DeleteCardPaymentAsync(payment.Id);

        using (new AssertionScope())
        {
            _repository.Transfers.Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(1);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(card.Id);
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountTransferService.DeleteCardPayment");
        }
    }

    [Fact]
    public async Task DeleteCardPaymentAsync_OfAStatementPayment_IsNotFound()
    {
        var card = SeedTrackedCardWithAStatementAndAnOffer();
        var linked = SeedLinkedPayment(card);

        var act = () => _sut.DeleteCardPaymentAsync(linked.Id);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repository.Transfers.Should().ContainSingle();
    }

    [Fact]
    public async Task DeleteCardPaymentAsync_OrdinaryTransfer_IsNotFound()
    {
        var transfer = SeedTransfer(Named("Barclays"), Named("Chase"), 10m);

        var act = () => _sut.DeleteCardPaymentAsync(transfer.Id);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _repository.Transfers.Should().ContainSingle();
    }

    private static readonly DateOnly PayPalPaymentDate = new(2026, 12, 30);

    private Account SeedPayPalDecember2026()
    {
        _clock.SetUtcNow(new DateTimeOffset(2027, 1, 20, 12, 0, 0, TimeSpan.Zero));
        var paypal = TestAccounts.TrackedPaypal();
        _repository.Accounts.Add(paypal);
        var extras = Category.Create("Extras");
        _repository.Expenses.AddRange([
            Expense.Create(new DateOnly(2026, 11, 8), "Argos", 60m, extras, null, paypal),
            Expense.Create(new DateOnly(2026, 11, 22), "Tesco", 22.40m, extras, null, paypal)]);
        var december = new DateOnly(2026, 12, 1);
        TestPotWithdrawals.SeedOnCard(_repository, paypal, 1.36m, new DateOnly(2026, 11, 28), december, "Boots");
        TestPotWithdrawals.SeedOnCard(_repository, paypal, 29.48m, new DateOnly(2026, 12, 3), december);
        return paypal;
    }

    private CardPaymentRequestDTO PayPalPayment(Account card, decimal amount, string bank = "Barclays", DateOnly? date = null, string? note = null) => new()
    {
        CardId = card.Id,
        BankId = IdOf(bank),
        Date = date ?? PayPalPaymentDate,
        Amount = amount,
        Note = note
    };

    private IReadOnlyList<Expense> RecordedWithdrawals() => TestPotWithdrawals.RecordedIn(_repository);

    private decimal BalanceOf(string bank) =>
        AccountBalanceRule.Balance(Named(bank), TestClock.Today.AddYears(1), [.. _repository.Expenses, .. _repository.Transfers]);

    private decimal FromPots(Account card) => CardChargeFilter.PotLinkedOwed(card, _repository.Expenses, _repository.CardStatements);

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-02")]
    [Trait("AC", "P74-F06-pot-withdrawals-03")]
    public async Task CardPayment_RecordsThePotWithdrawals_ThatItsStatementIncludes()
    {
        var paypal = SeedPayPalDecember2026();

        await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 113.24m));

        using (new AssertionScope())
        {
            RecordedWithdrawals()
                .Select(entry => (entry.Description, entry.Value, entry.Date, entry.PaymentSourceAccount!.Name, entry.Category.Name, entry.ReportingMonth))
                .Should().BeEquivalentTo([
                    ("Boots", -1.36m, PayPalPaymentDate, "Barclays", "Reserva", (DateOnly?)new DateOnly(2026, 12, 1)),
                    ("Dentist", -29.48m, PayPalPaymentDate, "Barclays", "Reserva", (DateOnly?)new DateOnly(2026, 12, 1))]);
            BalanceOf("Barclays").Should().Be(-82.40m);
            FromPots(paypal).Should().Be(0m);
            AccountBalanceRule.PotBalance(_repository.ReservaPots.Single(), DateOnly.MaxValue, _repository.PotTransactions).Should().Be(-30.84m);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-11")]
    public async Task CardPayment_RecordsThePotWithdrawals_OfAnEarlierPaymentWithItsOwnBankAndDate()
    {
        var paypal = SeedPayPalDecember2026();
        _repository.Transfers.Add(Transfer.CreateCardPayment(PayPalPaymentDate, Named("Barclays"), paypal, 113.24m, null, PayPalPaymentDate));

        await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 10m, "Chase", new DateOnly(2027, 1, 15)));

        using (new AssertionScope())
        {
            RecordedWithdrawals().Should().HaveCount(2)
                .And.OnlyContain(entry => entry.PaymentSourceAccount == Named("Barclays") && entry.Date == PayPalPaymentDate);
            BalanceOf("Barclays").Should().Be(-82.40m);
            BalanceOf("Chase").Should().Be(-10m);
            FromPots(paypal).Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-04")]
    public async Task CardPayment_RecordsThePotWithdrawals_OnlyFromThePaymentThatCompletesTheStatement()
    {
        var paypal = SeedPayPalDecember2026();

        await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 50m));
        var (recordedAfterPartial, fromPotsAfterPartial) = (RecordedWithdrawals().Count, FromPots(paypal));
        var chaseDate = new DateOnly(2027, 1, 4);
        await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 63.24m, "Chase", chaseDate));

        using (new AssertionScope())
        {
            recordedAfterPartial.Should().Be(0);
            fromPotsAfterPartial.Should().Be(30.84m);
            RecordedWithdrawals().Should().OnlyContain(entry => entry.PaymentSourceAccount == Named("Chase") && entry.Date == chaseDate);
            RecordedWithdrawals().Sum(entry => entry.Value).Should().Be(-30.84m);
            BalanceOf("Chase").Should().Be(-32.40m);
            FromPots(paypal).Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-12")]
    public async Task CardPayment_RecordsThePotWithdrawals_NeverOnAnUntrackedCard()
    {
        var amex = SeedCardWithCredit(60m);
        TestPotWithdrawals.SeedOnCard(_repository, amex, 10m, Date, new DateOnly(2026, 9, 1));

        await AddCreditRefund(10m);

        using (new AssertionScope())
        {
            _repository.SaveChangesCallCount.Should().Be(1);
            RecordedWithdrawals().Should().BeEmpty();
            FromPots(amex).Should().Be(10m);
        }
    }

    [Theory]
    [Trait("AC", "P74-F06-pot-withdrawals-05")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CardPaymentChanged_CorrectsThePotWithdrawals_RemovedWhenNoLongerCovered(bool isDeleted)
    {
        var paypal = SeedPayPalDecember2026();
        var payment = await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 113.24m));

        await (isDeleted
            ? _sut.DeleteCardPaymentAsync(payment.TransferId)
            : _sut.UpdateCardPaymentAsync(payment.TransferId, PayPalPayment(paypal, 113.23m)));

        using (new AssertionScope())
        {
            RecordedWithdrawals().Should().BeEmpty();
            FromPots(paypal).Should().Be(30.84m);
            _repository.SaveChangesCallCount.Should().Be(2);
        }
    }

    [Theory]
    [Trait("AC", "P74-F06-pot-withdrawals-05")]
    [InlineData("Chase", 30)]
    [InlineData("Barclays", 31)]
    public async Task CardPaymentChanged_CorrectsThePotWithdrawals_ReplacedWhenTheBankOrDateChanges(string bank, int day)
    {
        var paypal = SeedPayPalDecember2026();
        var payment = await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 113.24m));
        var date = new DateOnly(2026, 12, day);

        await _sut.UpdateCardPaymentAsync(payment.TransferId, PayPalPayment(paypal, 113.24m, bank, date));

        RecordedWithdrawals().Select(entry => (entry.PaymentSourceAccount!.Name, entry.Date, entry.Value))
            .Should().BeEquivalentTo([(bank, date, -1.36m), (bank, date, -29.48m)]);
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-05")]
    public async Task CardPaymentChanged_CorrectsThePotWithdrawals_KeptWhenOnlyTheNoteChanges()
    {
        var paypal = SeedPayPalDecember2026();
        var payment = await _sut.AddCardPaymentAsync(PayPalPayment(paypal, 113.24m));
        var recorded = RecordedWithdrawals();

        await _sut.UpdateCardPaymentAsync(payment.TransferId, PayPalPayment(paypal, 113.24m, note: "December"));

        RecordedWithdrawals().Should().HaveCount(2).And.Equal(recorded);
    }

    [Fact]
    public async Task CardPayment_WithoutAPotsCategory_SavesNothing()
    {
        var paypal = SeedPayPalDecember2026();
        var uncategorised = TestAccounts.Pots("Reserva");
        uncategorised.AddPot(_repository.ReservaPots.Single());
        _repository.Accounts.Remove(_repository.EnsureReserva());
        _repository.Accounts.Add(uncategorised);

        var act = () => _sut.AddCardPaymentAsync(PayPalPayment(paypal, 113.24m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Set a category on Reserva first.");
        using (new AssertionScope())
        {
            RecordedWithdrawals().Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.AccountTransferService.AddCardPayment");
        }
    }

    [Fact]
    public async Task CreditRefund_OnATrackedCard_RecordsThePotWithdrawalsOfAnEarlierPayment()
    {
        var paypal = SeedPayPalDecember2026();
        _repository.Transfers.Add(Transfer.CreateCardPayment(PayPalPaymentDate, Named("Barclays"), paypal, 133.24m, null, PayPalPaymentDate));

        await AddCreditRefund(20m, date: new DateOnly(2027, 1, 15), card: "Paypal Credit");

        RecordedWithdrawals().Should().HaveCount(2).And.OnlyContain(entry => entry.Date == PayPalPaymentDate);
    }

    [Fact]
    public async Task DeleteCreditRefund_OnATrackedCard_RecordsThePotWithdrawalsItLeavesCovered()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 11, 5, 12, 0, 0, TimeSpan.Zero));
        var paypal = TestAccounts.TrackedPaypal();
        _repository.Accounts.Add(paypal);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 10, 10), "Refund", -30m, Category.Create("Extras"), null, paypal));
        var sentToBankDate = new DateOnly(2026, 10, 12);
        var sentToBank = Transfer.CreateCreditRefund(sentToBankDate, paypal, Named("Barclays"), 30m, null, sentToBankDate);
        var paymentDate = new DateOnly(2026, 10, 20);
        _repository.Transfers.AddRange([sentToBank, Transfer.CreateCardPayment(paymentDate, Named("Barclays"), paypal, 5m, null, paymentDate)]);
        TestPotWithdrawals.SeedOnCard(_repository, paypal, 10m, new DateOnly(2026, 10, 15), new DateOnly(2026, 11, 1));

        await _sut.DeleteCreditRefundAsync(sentToBank.Id);

        RecordedWithdrawals().Select(entry => (entry.Value, entry.Date)).Should().Equal((-10m, paymentDate));
    }
}
