using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class TransferTests
{
    private static readonly DateOnly Today = TestClock.Today;
    private static readonly DateOnly Date = new(2026, 7, 25);

    private readonly Account _barclays = TestAccounts.Bank("Barclays", roundUpEnabled: false);
    private readonly Account _trading212 = TestAccounts.Bank("Trading212", roundUpEnabled: true);
    private readonly Account _chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private readonly Account _itau = TestAccounts.Bank("Itaú", currency: Currency.BRL);
    private readonly Account _closed = Account.CreateWithCapabilities(
        "Closed", Currency.GBP, AccountTemplates.CapabilitiesOf(AccountTemplate.Bank), isActive: false);

    private Transfer CreateValidTransfer() =>
        Transfer.Create(Date, _barclays, _trading212, 500m, destinationAmount: null, "Round-up top-up", Today);

    private Transfer CreateCrossCurrencyTransfer() =>
        Transfer.Create(Date, _barclays, _itau, 100m, destinationAmount: 640.50m, note: null, Today);

    [Fact]
    public void Create_AssignsAllFieldsAndANewId()
    {
        var transfer = Transfer.Create(Date, _barclays, _trading212, 500m, destinationAmount: null, "Round-up top-up", Today);

        using (new AssertionScope())
        {
            transfer.Id.Should().NotBeEmpty();
            transfer.Date.Should().Be(Date);
            transfer.SourceAccount.Should().Be(_barclays);
            transfer.DestinationAccount.Should().Be(_trading212);
            transfer.Amount.Should().Be(500m);
            transfer.DestinationAmount.Should().BeNull();
            transfer.Note.Should().Be("Round-up top-up");
        }
    }

    [Fact]
    public void Create_WithoutNote_AllowsNullNote()
    {
        var transfer = Transfer.Create(Date, _barclays, _trading212, 500m, destinationAmount: null, note: null, Today);

        transfer.Note.Should().BeNull();
    }

    [Fact]
    public void Create_WithoutSource_Throws()
    {
        var act = () => Transfer.Create(Date, null!, _trading212, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Source account is required.");
    }

    [Fact]
    public void Create_WithoutDestination_Throws()
    {
        var act = () => Transfer.Create(Date, _barclays, null!, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Destination account is required.");
    }

    [Fact]
    public void Create_WithSameSourceAndDestination_Throws()
    {
        var act = () => Transfer.Create(Date, _barclays, _barclays, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Source and destination must be different accounts.");
    }

    [Fact]
    public void Create_PairNotAllowed_Throws()
    {
        var receiver = Account.CreateWithCapabilities("Receiver", Currency.GBP, new HashSet<Capability> { Capability.CanReceiveTransfers });

        var act = () => Transfer.Create(Date, receiver, _barclays, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfers from Receiver to Barclays are not allowed.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_InactiveAccount_Throws(bool inactiveSource)
    {
        var (source, destination) = inactiveSource ? (_closed, _barclays) : (_barclays, _closed);

        var act = () => Transfer.Create(Date, source, destination, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveAmount_Throws(decimal amount)
    {
        var act = () => Transfer.Create(Date, _barclays, _trading212, amount, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfer amount must be greater than zero.");
    }

    [Fact]
    public void Create_CrossCurrencyWithoutDestinationAmount_Throws()
    {
        var act = () => Transfer.Create(Date, _barclays, _itau, 100m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Enter the amount received in BRL.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_CrossCurrencyWithNonPositiveDestinationAmount_Throws(decimal destinationAmount)
    {
        var act = () => Transfer.Create(Date, _barclays, _itau, 100m, destinationAmount, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Destination amount must be greater than zero.");
    }

    [Fact]
    public void Create_SameCurrencyWithDestinationAmount_Throws()
    {
        var act = () => Transfer.Create(Date, _barclays, _trading212, 100m, destinationAmount: 100m, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Destination amount only applies when the currencies differ.");
    }

    [Fact]
    public void Create_CrossCurrencyWithDestinationAmount_StoresIt()
    {
        var transfer = CreateCrossCurrencyTransfer();

        transfer.DestinationAmount.Should().Be(640.50m);
    }

    [Fact]
    public void Create_CrossCurrencyEqualAmounts_StoresDestinationAmount()
    {
        var transfer = Transfer.Create(Date, _barclays, _itau, 100m, destinationAmount: 100m, note: null, Today);

        using (new AssertionScope())
        {
            transfer.DestinationAmount.Should().Be(100m);
            transfer.ContributionTo(_itau).Should().Be(100m);
        }
    }

    [Fact]
    public void Create_DatedToday_Succeeds()
    {
        var transfer = Transfer.Create(Today, _barclays, _trading212, 500m, destinationAmount: null, note: null, Today);

        transfer.Date.Should().Be(Today);
    }

    [Fact]
    public void Create_DatedTomorrow_Throws()
    {
        var act = () => Transfer.Create(Today.AddDays(1), _barclays, _trading212, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Date must not be in the future.");
    }

    [Fact]
    public void Create_NoteOf200Characters_Succeeds()
    {
        var note = new string('a', 200);

        var transfer = Transfer.Create(Date, _barclays, _trading212, 500m, destinationAmount: null, note, Today);

        transfer.Note.Should().Be(note);
    }

    [Fact]
    public void Create_NoteOf201Characters_Throws()
    {
        var act = () => Transfer.Create(Date, _barclays, _trading212, 500m, destinationAmount: null, new string('a', 201), Today);

        act.Should().Throw<ArgumentException>().WithMessage("Note must be 200 characters or fewer.");
    }

    [Fact]
    public void Create_SeveralRulesBroken_ReportsTheFirstInRuleOrder()
    {
        var act = () => Transfer.Create(Today.AddDays(1), _barclays, _itau, 0m, destinationAmount: null, new string('a', 201), Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfer amount must be greater than zero.");
    }

    [Fact]
    public void UpdateDetails_MutatesEveryFieldWithoutChangingId()
    {
        var transfer = CreateValidTransfer();
        var originalId = transfer.Id;
        var newDate = new DateOnly(2026, 8, 1);

        transfer.UpdateDetails(newDate, _chase, _trading212, 250m, destinationAmount: null, "Updated note", Today);

        using (new AssertionScope())
        {
            transfer.Id.Should().Be(originalId);
            transfer.Date.Should().Be(newDate);
            transfer.SourceAccount.Should().Be(_chase);
            transfer.DestinationAccount.Should().Be(_trading212);
            transfer.Amount.Should().Be(250m);
            transfer.Note.Should().Be("Updated note");
        }
    }

    [Fact]
    public void UpdateDetails_WithSameSourceAndDestination_Throws()
    {
        var transfer = CreateValidTransfer();

        var act = () => transfer.UpdateDetails(transfer.Date, _chase, _chase, 100m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Source and destination must be different accounts.");
    }

    [Fact]
    public void UpdateDetails_WithNonPositiveAmount_Throws()
    {
        var transfer = CreateValidTransfer();

        var act = () => transfer.UpdateDetails(transfer.Date, _barclays, _trading212, 0m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfer amount must be greater than zero.");
    }

    [Fact]
    public void UpdateDetails_DatedTomorrow_ThrowsAndKeepsStoredValues()
    {
        var transfer = CreateValidTransfer();

        var act = () => transfer.UpdateDetails(Today.AddDays(1), _barclays, _trading212, 250m, destinationAmount: null, note: null, Today);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Date must not be in the future.");
            transfer.Date.Should().Be(Date);
            transfer.Amount.Should().Be(500m);
        }
    }

    [Fact]
    public void UpdateDetails_UnchangedInactiveAccount_Succeeds()
    {
        var transfer = CreateValidTransfer();
        _barclays.SetActive(false);
        _trading212.SetActive(false);

        transfer.UpdateDetails(Date, _barclays, _trading212, 250m, destinationAmount: null, "Corrected", Today);

        transfer.Amount.Should().Be(250m);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UpdateDetails_SwitchToInactiveAccount_Throws(bool inactiveSource)
    {
        var transfer = CreateValidTransfer();
        var (source, destination) = inactiveSource ? (_closed, _trading212) : (_barclays, _closed);

        var act = () => transfer.UpdateDetails(Date, source, destination, 500m, destinationAmount: null, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
    }

    [Fact]
    public void UpdateDetails_OntoSameCurrencyPair_ClearsDestinationAmount()
    {
        var transfer = CreateCrossCurrencyTransfer();

        transfer.UpdateDetails(Date, _barclays, _chase, 100m, destinationAmount: null, note: null, Today);

        transfer.DestinationAmount.Should().BeNull();
    }

    [Fact]
    public void UpdateDetails_OntoSameCurrencyPairWithDestinationAmount_Throws()
    {
        var transfer = CreateCrossCurrencyTransfer();

        var act = () => transfer.UpdateDetails(Date, _barclays, _chase, 100m, destinationAmount: 640.50m, note: null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Destination amount only applies when the currencies differ.");
    }

    [Fact]
    public void AmountReceived_SameCurrencyTransfer_IsTheAmount()
    {
        CreateValidTransfer().AmountReceived().Should().Be(500m);
    }

    [Fact]
    public void AmountReceived_CrossCurrencyTransfer_IsTheDestinationAmount()
    {
        CreateCrossCurrencyTransfer().AmountReceived().Should().Be(640.50m);
    }

    [Fact]
    public void ContributionTo_SameCurrencyTransfer_MovesBothSidesByTheAmount()
    {
        var transfer = CreateValidTransfer();

        using (new AssertionScope())
        {
            transfer.ContributionTo(_barclays).Should().Be(-500m);
            transfer.ContributionTo(_trading212).Should().Be(500m);
            transfer.ContributionTo(_chase).Should().Be(0m);
        }
    }

    [Fact]
    public void ContributionTo_CrossCurrencyTransfer_CreditsTheDestinationAmount()
    {
        var transfer = CreateCrossCurrencyTransfer();

        using (new AssertionScope())
        {
            transfer.ContributionTo(_barclays).Should().Be(-100m);
            transfer.ContributionTo(_itau).Should().Be(640.50m);
        }
    }

    [Fact]
    public void CreateStatementPayment_BankToCard_AssignsFieldsWithNoNoteOrDestinationAmount()
    {
        var card = TestAccounts.CreditCard("Amex");

        var payment = Transfer.CreateStatementPayment(Date, _barclays, card, 512.30m, Today);

        using (new AssertionScope())
        {
            payment.Id.Should().NotBeEmpty();
            payment.Date.Should().Be(Date);
            payment.SourceAccount.Should().Be(_barclays);
            payment.DestinationAccount.Should().Be(card);
            payment.Amount.Should().Be(512.30m);
            payment.Note.Should().BeNull();
            payment.DestinationAmount.Should().BeNull();
            payment.IsStatementPayment.Should().BeTrue();
        }
    }

    [Fact]
    public void CreateStatementPayment_InactiveCard_Succeeds()
    {
        var closedCard = TestAccounts.CreditCard("Closed card", isActive: false);

        var payment = Transfer.CreateStatementPayment(Date, _barclays, closedCard, 40m, Today);

        payment.DestinationAccount.Should().Be(closedCard);
    }

    [Fact]
    public void CreateStatementPayment_InactiveBank_Throws()
    {
        var act = () => Transfer.CreateStatementPayment(Date, _closed, TestAccounts.CreditCard("Amex"), 40m, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
    }

    [Fact]
    public void CreateStatementPayment_BankToBank_Throws()
    {
        var act = () => Transfer.CreateStatementPayment(Date, _barclays, _chase, 40m, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfers from Barclays to Chase are not allowed.");
    }

    [Fact]
    public void CreateStatementPayment_CardAsPayer_Throws()
    {
        var amex = TestAccounts.CreditCard("Amex");
        var visa = TestAccounts.CreditCard("Visa");

        var act = () => Transfer.CreateStatementPayment(Date, amex, visa, 40m, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfers from Amex to Visa are not allowed.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateStatementPayment_NonPositiveAmount_Throws(decimal amount)
    {
        var act = () => Transfer.CreateStatementPayment(Date, _barclays, TestAccounts.CreditCard("Amex"), amount, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfer amount must be greater than zero.");
    }

    [Fact]
    public void CreateStatementPayment_DatedTomorrow_Throws()
    {
        var act = () => Transfer.CreateStatementPayment(Today.AddDays(1), _barclays, TestAccounts.CreditCard("Amex"), 40m, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Date must not be in the future.");
    }

    [Fact]
    public void IsStatementPayment_BankToBankTransfer_IsFalse()
    {
        CreateValidTransfer().IsStatementPayment.Should().BeFalse();
    }

    [Fact]
    public void CreateStatementPayment_BankInAnotherCurrency_ThrowsWithTheCardsCurrency()
    {
        var itauPayer = Account.CreateWithCapabilities("Itaú payer", Currency.BRL, AccountTemplates.CapabilitiesOf(AccountTemplate.Bank));

        var act = () => Transfer.CreateStatementPayment(Date, itauPayer, TestAccounts.CreditCard("Amex"), 40m, Today);

        act.Should().Throw<ArgumentException>().WithMessage("The paying account must be in the card's currency (GBP).");
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-05")]
    public void CreateCreditRefund_CardToBank_AssignsFieldsAndIsACreditRefund()
    {
        var card = TestAccounts.CreditCard("Amex");

        var refund = Transfer.CreateCreditRefund(Date, card, _barclays, 35m, "Issuer refund", Today);

        using (new AssertionScope())
        {
            refund.Id.Should().NotBeEmpty();
            refund.Date.Should().Be(Date);
            refund.SourceAccount.Should().Be(card);
            refund.DestinationAccount.Should().Be(_barclays);
            refund.Amount.Should().Be(35m);
            refund.DestinationAmount.Should().BeNull();
            refund.Note.Should().Be("Issuer refund");
            refund.IsCreditRefund.Should().BeTrue();
            refund.IsStatementPayment.Should().BeFalse();
        }
    }

    [Fact]
    public void CreateCreditRefund_InactiveCard_Succeeds()
    {
        var closedCard = Account.CreateWithCapabilities(
            "Closed card", Currency.GBP, AccountTemplates.CapabilitiesOf(AccountTemplate.CreditCard), isActive: false);

        Transfer.CreateCreditRefund(Date, closedCard, _barclays, 35m, null, Today).IsCreditRefund.Should().BeTrue();
    }

    [Fact]
    public void CreateCreditRefund_InactiveBank_Throws()
    {
        var act = () => Transfer.CreateCreditRefund(Date, TestAccounts.CreditCard("Amex"), _closed, 35m, null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
    }

    [Fact]
    public void CreateCreditRefund_BankToBank_Throws()
    {
        var act = () => Transfer.CreateCreditRefund(Date, _barclays, _chase, 35m, null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfers from Barclays to Chase are not allowed.");
    }

    [Fact]
    public void CreateCreditRefund_BankInAnotherCurrency_ThrowsWithTheCardsCurrency()
    {
        var act = () => Transfer.CreateCreditRefund(Date, TestAccounts.CreditCard("Amex"), _itau, 35m, null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("The receiving account must be in the card's currency (GBP).");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateCreditRefund_NonPositiveAmount_Throws(decimal amount)
    {
        var act = () => Transfer.CreateCreditRefund(Date, TestAccounts.CreditCard("Amex"), _barclays, amount, null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfer amount must be greater than zero.");
    }

    [Fact]
    public void CreateCreditRefund_DatedTomorrow_Throws()
    {
        var act = () => Transfer.CreateCreditRefund(Today.AddDays(1), TestAccounts.CreditCard("Amex"), _barclays, 35m, null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Date must not be in the future.");
    }

    [Fact]
    public void CreateCreditRefund_NoteTooLong_Throws()
    {
        var act = () => Transfer.CreateCreditRefund(Date, TestAccounts.CreditCard("Amex"), _barclays, 35m, new string('x', 201), Today);

        act.Should().Throw<ArgumentException>().WithMessage("Note must be 200 characters or fewer.");
    }

    [Fact]
    public void IsCreditRefund_BankToBankAndStatementPayment_IsFalse()
    {
        using (new AssertionScope())
        {
            CreateValidTransfer().IsCreditRefund.Should().BeFalse();
            Transfer.CreateStatementPayment(Date, _barclays, TestAccounts.CreditCard("Amex"), 40m, Today).IsCreditRefund.Should().BeFalse();
        }
    }

    private static Account TrackedCard(bool isActive = true) =>
        TestAccounts.CreditCard("Paypal Credit", isActive, ZeroPercentOfferRule.Create(99m, 4));

    [Fact]
    public void CreateCardPayment_BankToTrackedCard_AssignsFieldsAndNote()
    {
        var card = TrackedCard();

        var payment = Transfer.CreateCardPayment(Date, _barclays, card, 78.01m, "Part payment", Today);

        using (new AssertionScope())
        {
            payment.Id.Should().NotBeEmpty();
            payment.Date.Should().Be(Date);
            payment.SourceAccount.Should().Be(_barclays);
            payment.DestinationAccount.Should().Be(card);
            payment.Amount.Should().Be(78.01m);
            payment.Note.Should().Be("Part payment");
            payment.DestinationAmount.Should().BeNull();
        }
    }

    public static TheoryData<string, string> RejectedCardPayments => new()
    {
        { "untracked card", "Only a card that tracks part payments can record a payment." },
        { "inactive bank", "Closed is inactive." },
        { "other currency", "The paying account must be in the card's currency (GBP)." },
        { "zero amount", "Transfer amount must be greater than zero." },
        { "future date", "Date must not be in the future." },
        { "long note", "Note must be 200 characters or fewer." },
        { "card to card", "Transfers from Amex to Paypal Credit are not allowed." }
    };

    [Theory]
    [Trait("AC", "P74-F03-part-payments-17")]
    [MemberData(nameof(RejectedCardPayments))]
    public void CreateCardPayment_Rejected(string scenario, string message)
    {
        var card = TrackedCard();
        Action act = scenario switch
        {
            "untracked card" => () => Transfer.CreateCardPayment(Date, _barclays, TestAccounts.CreditCard("Amex"), 40m, null, Today),
            "inactive bank" => () => Transfer.CreateCardPayment(Date, _closed, card, 40m, null, Today),
            "other currency" => () => Transfer.CreateCardPayment(Date, _itau, card, 40m, null, Today),
            "zero amount" => () => Transfer.CreateCardPayment(Date, _barclays, card, 0m, null, Today),
            "future date" => () => Transfer.CreateCardPayment(Today.AddDays(1), _barclays, card, 40m, null, Today),
            "long note" => () => Transfer.CreateCardPayment(Date, _barclays, card, 40m, new string('x', 201), Today),
            _ => () => Transfer.CreateCardPayment(Date, TestAccounts.CreditCard("Amex"), card, 40m, null, Today)
        };

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Fact]
    public void UpdateCardPayment_ChangesDateBankAmountAndNote()
    {
        var card = TrackedCard();
        var payment = Transfer.CreateCardPayment(Date, _barclays, card, 78.01m, null, Today);

        payment.UpdateCardPayment(Date.AddDays(1), _chase, 5m, "Minimum", Today);

        using (new AssertionScope())
        {
            payment.Date.Should().Be(Date.AddDays(1));
            payment.SourceAccount.Should().Be(_chase);
            payment.DestinationAccount.Should().Be(card);
            payment.Amount.Should().Be(5m);
            payment.Note.Should().Be("Minimum");
        }
    }

    [Fact]
    public void UpdateCardPayment_FromAnotherInactiveBank_ThrowsAndKeepsThePayment()
    {
        var payment = Transfer.CreateCardPayment(Date, _barclays, TrackedCard(), 78.01m, null, Today);

        var act = () => payment.UpdateCardPayment(Date, _closed, 5m, null, Today);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Closed is inactive.");
            payment.SourceAccount.Should().Be(_barclays);
            payment.Amount.Should().Be(78.01m);
        }
    }

    [Fact]
    public void UpdateCardPayment_NegativeAmount_Throws()
    {
        var payment = Transfer.CreateCardPayment(Date, _barclays, TrackedCard(), 78.01m, null, Today);

        var act = () => payment.UpdateCardPayment(Date, _barclays, -1m, null, Today);

        act.Should().Throw<ArgumentException>().WithMessage("Transfer amount must be greater than zero.");
    }
}
