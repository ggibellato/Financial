using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Globalization;

namespace Financial.CashFlow.Domain.Tests;

[Trait("Category", "Unit")]
public class AccountTests
{
    private static Account CreateBank() => Account.Create("Chase", AccountTemplate.Bank, Currency.GBP);

    private static Account CreateSettlement() => Account.Create("Mãe", AccountTemplate.Settlement, Currency.GBP);

    private static Account CreateMinimal(params Capability[] capabilities) =>
        Account.CreateWithCapabilities("Minimal", Currency.GBP, capabilities.ToHashSet());

    [Fact]
    public void Create_WithBankTemplate_HasAllTenCapabilitiesAndIsActive()
    {
        var account = CreateBank();

        using (new AssertionScope())
        {
            Enum.GetValues<Capability>().Count(account.Has).Should().Be(10);
            account.Has(Capability.HasStatements).Should().BeFalse();
            account.IsActive.Should().BeTrue();
            account.OpeningBalance.Should().Be(OpeningBalance.Create(0m, new DateOnly(1, 1, 1)));
            account.RoundUp.Should().Be(new RoundUpSetting(false));
            account.Cashback.Should().Be(CashbackSetting.Off);
        }
    }

    [Fact]
    public void Create_AssignsIdNameTemplateAndCurrency()
    {
        var account = Account.Create("Chase", AccountTemplate.Bank, Currency.GBP);

        using (new AssertionScope())
        {
            account.Id.Should().NotBeEmpty();
            account.Name.Should().Be("Chase");
            account.Template.Should().Be(AccountTemplate.Bank);
            account.Currency.Should().Be(Currency.GBP);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutAName_Throws(string? name)
    {
        var act = () => Account.Create(name!, AccountTemplate.Bank, Currency.GBP);

        act.Should().Throw<ArgumentException>().WithMessage("Account name is required.");
    }

    [Fact]
    public void Create_WithUndefinedTemplate_Throws()
    {
        var act = () => Account.Create("Chase", (AccountTemplate)99, Currency.GBP);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithBankTemplate_IsNamedBankAndJoinsTheDefaultGroup()
    {
        var account = CreateBank();

        using (new AssertionScope())
        {
            account.TemplateName.Should().Be("Bank");
            account.JoinsDefaultGroup.Should().BeTrue();
            account.BalanceIsOwed.Should().BeFalse();
        }
    }

    [Fact]
    public void IsSetUpAs_WithTheOwnTemplateAndCurrencies_IsTrue()
    {
        CreateBank().IsSetUpAs(AccountTemplate.Bank, [Currency.GBP]).Should().BeTrue();
    }

    [Fact]
    public void IsSetUpAs_WithAnotherTemplate_IsFalse()
    {
        CreateBank().IsSetUpAs(AccountTemplate.Settlement, [Currency.GBP]).Should().BeFalse();
    }

    [Theory]
    [InlineData(Currency.BRL)]
    [InlineData(Currency.GBP, Currency.BRL)]
    public void IsSetUpAs_WithOtherCurrencies_IsFalse(params Currency[] currencies)
    {
        CreateBank().IsSetUpAs(AccountTemplate.Bank, currencies).Should().BeFalse();
    }

    [Theory]
    [InlineData(new[] { Currency.BRL, Currency.GBP }, true)]
    [InlineData(new[] { Currency.GBP, Currency.BRL }, false)]
    public void IsSetUpAs_WithSeveralCurrencies_ComparesThemInOrder(Currency[] currencies, bool expected)
    {
        var account = CreateSettlement();
        account.SetCurrencies([Currency.GBP, Currency.BRL]);

        account.IsSetUpAs(AccountTemplate.Settlement, currencies).Should().Be(expected);
    }

    [Fact]
    public void CreateWithCapabilities_WithTemplateOutsideTheDefaultGroup_DoesNotJoinIt()
    {
        var account = Account.CreateWithCapabilities("Pots", Currency.GBP, new HashSet<Capability>(), template: (AccountTemplate)99);

        account.JoinsDefaultGroup.Should().BeFalse();
    }

    [Fact]
    public void CreateWithCapabilities_WithoutOpeningBalanceOrRoundUp_LeavesBothNull()
    {
        var account = CreateMinimal(Capability.ReceivesIncome);

        using (new AssertionScope())
        {
            account.OpeningBalance.Should().BeNull();
            account.RoundUp.Should().BeNull();
            account.Has(Capability.ReceivesIncome).Should().BeTrue();
            account.Has(Capability.HasCategories).Should().BeFalse();
        }
    }

    [Fact]
    public void SetOpeningBalance_ReplacesAmountAndStartDate()
    {
        var account = CreateBank();

        account.SetOpeningBalance(1250.75m, new DateOnly(2026, 7, 1));

        account.OpeningBalance.Should().Be(OpeningBalance.Create(1250.75m, new DateOnly(2026, 7, 1)));
    }

    [Theory]
    [InlineData("2026-06-30", true)]
    [InlineData("2026-07-01", false)]
    public void BalanceStartsAfter_IsTrueOnlyBeforeTheStartDate(string date, bool expected)
    {
        var account = TestAccounts.Bank("Barclays");
        account.SetOpeningBalance(100m, new DateOnly(2026, 7, 1));

        account.BalanceStartsAfter(DateOnly.Parse(date, CultureInfo.InvariantCulture)).Should().Be(expected);
    }

    [Fact]
    public void BalanceStartsAfter_WithNoStartDateSetOrNoOpeningBalance_IsFalse()
    {
        TestAccounts.Bank("Barclays").BalanceStartsAfter(DateOnly.MinValue).Should().BeFalse();
        TestAccounts.Pots("Reserva").BalanceStartsAfter(DateOnly.MinValue).Should().BeFalse();
    }

    [Fact]
    public void SetOpeningBalance_Negative_ThrowsArgumentException()
    {
        var account = CreateBank();
        account.SetOpeningBalance(100m, new DateOnly(2026, 7, 1));

        var act = () => account.SetOpeningBalance(-1m, new DateOnly(2026, 8, 1));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Opening balance cannot be negative.");
            account.OpeningBalance.Should().Be(OpeningBalance.Create(100m, new DateOnly(2026, 7, 1)));
        }
    }

    [Fact]
    public void SetOpeningBalance_WithoutCapability_ThrowsArgumentException()
    {
        var account = CreateMinimal(Capability.SupportsRoundUp);

        var act = () => account.SetOpeningBalance(100m, new DateOnly(2026, 7, 1));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Minimal has no opening balance.");
            account.OpeningBalance.Should().BeNull();
        }
    }

    [Fact]
    public void SetOpeningBalance_WithOnlyThatCapability_Succeeds()
    {
        var account = CreateMinimal(Capability.HasOpeningBalance);

        account.SetOpeningBalance(10m, new DateOnly(2026, 9, 1));

        account.OpeningBalance.Should().Be(OpeningBalance.Create(10m, new DateOnly(2026, 9, 1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetRoundUp_ReplacesTheSetting(bool enabled)
    {
        var account = CreateBank();

        account.SetRoundUp(enabled);

        account.RoundUp.Should().Be(new RoundUpSetting(enabled));
    }

    [Fact]
    public void SetRoundUp_WithoutCapability_ThrowsArgumentException()
    {
        var account = CreateMinimal(Capability.HasOpeningBalance);

        var act = () => account.SetRoundUp(true);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Minimal does not support round-up.");
            account.RoundUp.Should().BeNull();
        }
    }

    [Fact]
    public void SetCashback_OnABank_ReplacesTheSetting()
    {
        var account = CreateBank();

        account.SetCashback(CashbackSetting.On(2m));

        using (new AssertionScope())
        {
            account.Cashback.Should().Be(CashbackSetting.On(2m));
            account.EarnsCashback.Should().BeTrue();
        }
    }

    [Fact]
    public void SetStatementSchedule_OnACard_KeepsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");

        card.SetStatementSchedule(StatementSchedule.Create(5, 25));

        card.StatementSchedule.Should().Be(StatementSchedule.Create(5, 25));
    }

    [Fact]
    public void SetStatementSchedule_Null_ClearsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetStatementSchedule(StatementSchedule.Create(5, 25));

        card.SetStatementSchedule(null);

        card.StatementSchedule.Should().BeNull();
    }

    [Theory]
    [InlineData(5, 5, 11)]
    [InlineData(5, 6, 12)]
    [InlineData(null, 30, 11)]
    public void StatementMonthOf_FollowsTheClosingDayOrTheCalendarMonth(int? closingDay, int day, int statementMonth)
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetStatementSchedule(StatementSchedule.Create(closingDay, null));

        card.StatementMonthOf(new DateOnly(2026, 11, day)).Should().Be(new DateOnly(2026, statementMonth, 1));
    }

    [Fact]
    public void SetStatementSchedule_OnANonCardTemplate_Throws()
    {
        var account = CreateBank();

        var act = () => account.SetStatementSchedule(StatementSchedule.Create(5, null));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Only credit cards have a statement closing day.");
            account.StatementSchedule.Should().BeNull();
        }
    }

    [Fact]
    public void SetStatementSchedule_TemplateChangeAwayFromCard_ClearsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetStatementSchedule(StatementSchedule.Create(5, 25));

        card.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        card.StatementSchedule.Should().BeNull();
    }

    [Fact]
    public void SetZeroPercentOffers_OnACard_TracksOffers()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");

        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));

        using (new AssertionScope())
        {
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(99m, 4));
            card.TracksZeroPercentOffers.Should().BeTrue();
        }
    }

    [Fact]
    public void SetZeroPercentOffers_Null_StopsTracking()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));

        card.SetZeroPercentOffers(null);

        card.TracksZeroPercentOffers.Should().BeFalse();
    }

    [Fact]
    public void SetZeroPercentOffers_OnANonCardTemplate_Throws()
    {
        var account = CreateBank();

        var act = () => account.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Only credit cards can track 0% offers.");
            account.ZeroPercentOffers.Should().BeNull();
        }
    }

    [Fact]
    public void SetZeroPercentOffers_TemplateChangeAwayFromCard_ClearsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));

        card.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        card.ZeroPercentOffers.Should().BeNull();
    }

    [Fact]
    public void SetMinimumPayment_OnATrackedCard_KeepsTheRule()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));

        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        card.MinimumPayment.Should().Be(MinimumPaymentRule.Create(2m, 5m));
    }

    [Fact]
    public void SetMinimumPayment_OnAnUntrackedCard_Throws()
    {
        var card = TestAccounts.CreditCard("Platinum Visa 8003");

        var act = () => card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Only a card that tracks part payments has a minimum payment rule.");
            card.MinimumPayment.Should().BeNull();
        }
    }

    [Fact]
    public void SetMinimumPayment_TrackingCleared_ClearsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        card.SetZeroPercentOffers(null);

        card.MinimumPayment.Should().BeNull();
    }

    [Fact]
    public void SetMinimumPayment_OfferRuleChanged_KeepsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(150m, 6));

        card.MinimumPayment.Should().Be(MinimumPaymentRule.Create(2m, 5m));
    }

    [Fact]
    public void SetMinimumPayment_TemplateChangeAwayFromCard_ClearsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));

        card.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        card.MinimumPayment.Should().BeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetTracksPendingCharges_OnACard_LeavesTheZeroPercentOfferRule(bool tracks)
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        card.SetTracksPendingCharges(!tracks);

        card.SetTracksPendingCharges(tracks);

        using (new AssertionScope())
        {
            card.TracksPendingCharges.Should().Be(tracks);
            card.ZeroPercentOffers.Should().Be(ZeroPercentOfferRule.Create(99m, 4));
        }
    }

    [Fact]
    public void SetZeroPercentOffers_Null_KeepsTrackingPendingCharges()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        card.SetTracksPendingCharges(true);

        card.SetZeroPercentOffers(null);

        card.TracksPendingCharges.Should().BeTrue();
    }

    [Fact]
    public void SetTracksPendingCharges_OnANonCardTemplate_Throws()
    {
        var account = CreateBank();

        var act = () => account.SetTracksPendingCharges(true);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Only credit cards can track pending charges.");
            account.TracksPendingCharges.Should().BeFalse();
        }
    }

    [Fact]
    public void SetTracksPendingCharges_TemplateChangeAwayFromCard_ClearsIt()
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetTracksPendingCharges(true);

        card.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        card.TracksPendingCharges.Should().BeFalse();
    }

    [Fact]
    [Trait("AC", "P65-F01-cashback-setting-03")]
    public void SetCashback_WithoutCapability_ThrowsArgumentException()
    {
        var account = CreateSettlement();

        var act = () => account.SetCashback(CashbackSetting.On(2m));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Mãe does not support cashback.");
            account.Cashback.Should().BeNull();
        }
    }

    [Fact]
    public void SetRoundUp_WithOnlyThatCapability_Succeeds()
    {
        var account = CreateMinimal(Capability.SupportsRoundUp);

        account.SetRoundUp(true);

        account.RoundUp.Should().Be(new RoundUpSetting(true));
    }

    [Fact]
    public void Update_ChangesNameAndKeepsOpeningBalanceAndRoundUp()
    {
        var account = CreateBank();
        account.SetOpeningBalance(100m, new DateOnly(2026, 7, 1));
        account.SetRoundUp(true);

        account.Update("Barclays");

        using (new AssertionScope())
        {
            account.Name.Should().Be("Barclays");
            account.OpeningBalance.Should().Be(OpeningBalance.Create(100m, new DateOnly(2026, 7, 1)));
            account.RoundUp.Should().Be(new RoundUpSetting(true));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_WithoutAName_ThrowsAndLeavesNameUntouched(string? name)
    {
        var account = CreateBank();

        var act = () => account.Update(name!);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Account name is required.");
            account.Name.Should().Be("Chase");
        }
    }

    [Fact]
    public void Create_TrimsTheName()
    {
        var account = Account.Create("  Monzo  ", AccountTemplate.Bank, Currency.GBP);

        account.Name.Should().Be("Monzo");
    }

    [Fact]
    public void Create_WithASixtyCharacterName_Succeeds()
    {
        var name = new string('a', 60);

        var account = Account.Create(name, AccountTemplate.Bank, Currency.GBP);

        account.Name.Should().Be(name);
    }

    [Fact]
    public void Create_WithASixtyOneCharacterName_Throws()
    {
        var act = () => Account.Create(new string('a', 61), AccountTemplate.Bank, Currency.GBP);

        act.Should().Throw<ArgumentException>().WithMessage("Account name must be 60 characters or fewer.");
    }

    [Theory]
    [InlineData(Currency.BRL)]
    [InlineData(Currency.USD)]
    public void Create_BankInAnotherCurrency_Throws(Currency currency)
    {
        var act = () => Account.Create("Itaú", AccountTemplate.Bank, currency);

        act.Should().Throw<ArgumentException>().WithMessage("Bank accounts must be GBP.");
    }

    [Fact]
    public void CreateWithCapabilities_InAnyCurrency_Succeeds()
    {
        var account = Account.CreateWithCapabilities("Itaú", Currency.BRL, new HashSet<Capability>());

        account.Currency.Should().Be(Currency.BRL);
    }

    [Fact]
    public void Update_TrimsTheName()
    {
        var account = CreateBank();

        account.Update(" Barclays ");

        account.Name.Should().Be("Barclays");
    }

    [Fact]
    public void Update_WithASixtyOneCharacterName_ThrowsAndLeavesNameUntouched()
    {
        var account = CreateBank();

        var act = () => account.Update(new string('a', 61));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Account name must be 60 characters or fewer.");
            account.Name.Should().Be("Chase");
        }
    }

    [Fact]
    public void SetActive_DeactivatesAndReactivates()
    {
        var account = CreateBank();

        account.SetActive(false);
        var afterDeactivate = account.IsActive;
        account.SetActive(true);

        using (new AssertionScope())
        {
            afterDeactivate.Should().BeFalse();
            account.IsActive.Should().BeTrue();
        }
    }

    [Fact]
    public void ChangeSetup_ToATemplateWithMoreCapabilities_DefaultsTheGainedFields()
    {
        var account = Account.CreateWithCapabilities(
            "Minimal", Currency.GBP, new HashSet<Capability> { Capability.ReceivesIncome }, template: AccountTemplate.Pots);

        account.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            account.Template.Should().Be(AccountTemplate.Bank);
            Enum.GetValues<Capability>().Count(account.Has).Should().Be(10);
            account.OpeningBalance.Should().Be(OpeningBalance.Create(0m, default));
            account.RoundUp.Should().Be(new RoundUpSetting(false));
        }
    }

    [Fact]
    public void ChangeSetup_ToAnUndefinedTemplate_ThrowsAndLeavesTheAccountUntouched()
    {
        var account = Account.CreateWithCapabilities(
            "Pots", Currency.GBP, new HashSet<Capability> { Capability.HasOpeningBalance, Capability.SupportsRoundUp });

        var act = () => account.ChangeSetup((AccountTemplate)99, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Account template '99' is not defined.");
            account.Has(Capability.ReceivesIncome).Should().BeFalse();
            account.OpeningBalance.Should().NotBeNull();
        }
    }

    [Fact]
    public void ChangeSetup_ToTheSameSetup_KeepsOpeningBalanceAndRoundUp()
    {
        var account = CreateBank();
        account.SetOpeningBalance(100m, new DateOnly(2026, 7, 1));
        account.SetRoundUp(true);

        account.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            account.OpeningBalance.Should().Be(OpeningBalance.Create(100m, new DateOnly(2026, 7, 1)));
            account.RoundUp.Should().Be(new RoundUpSetting(true));
        }
    }

    [Fact]
    public void ChangeSetup_ToANotAllowedCurrency_ThrowsAndLeavesTheAccountUntouched()
    {
        var account = CreateBank();

        var act = () => account.ChangeSetup(AccountTemplate.Bank, [Currency.BRL], hasRecords: false);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Bank accounts must be GBP.");
            account.Currency.Should().Be(Currency.GBP);
        }
    }

    [Fact]
    public void ChangeSetup_ToSettlementWithSeveralCurrencies_SetsThemAll()
    {
        var account = CreateBank();

        account.ChangeSetup(AccountTemplate.Settlement, [Currency.BRL, Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            account.Template.Should().Be(AccountTemplate.Settlement);
            account.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            account.Currency.Should().Be(Currency.BRL);
        }
    }

    [Fact]
    public void ChangeSetup_WithRecordsToAnotherTemplate_ThrowsAndChangesNothing()
    {
        var account = CreateBank();
        account.SetOpeningBalance(100m, new DateOnly(2026, 7, 1));

        var act = () => account.ChangeSetup(AccountTemplate.Pots, [Currency.GBP], hasRecords: true);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Template and currency can't change once the account has transactions or is linked.");
            account.Template.Should().Be(AccountTemplate.Bank);
            account.OpeningBalance.Should().Be(OpeningBalance.Create(100m, new DateOnly(2026, 7, 1)));
        }
    }

    [Fact]
    public void ChangeSetup_WithRecordsToAnotherCurrency_ThrowsAndChangesNothing()
    {
        var account = CreateSettlement();
        account.SetCurrencies([Currency.GBP]);

        var act = () => account.ChangeSetup(AccountTemplate.Settlement, [Currency.BRL, Currency.GBP], hasRecords: true);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Template and currency can't change once the account has transactions or is linked.");
            account.Currencies.Should().Equal(Currency.GBP);
        }
    }

    [Fact]
    public void ChangeSetup_WithRecordsToTheSameSetup_KeepsTheAccountAsItWas()
    {
        var account = CreateBank();
        account.SetRoundUp(true);

        account.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: true);

        using (new AssertionScope())
        {
            account.Template.Should().Be(AccountTemplate.Bank);
            account.RoundUp.Should().Be(new RoundUpSetting(true));
        }
    }

    [Fact]
    public void ApplyCurrencies_MultiCurrencyAccount_SetsThem()
    {
        var account = CreateSettlement();

        account.ApplyCurrencies([Currency.GBP, Currency.BRL]);

        account.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
    }

    [Fact]
    public void ApplyCurrencies_SingleCurrencyAccount_KeepsItsCurrency()
    {
        var account = CreateBank();

        account.ApplyCurrencies([Currency.BRL]);

        using (new AssertionScope())
        {
            account.Currencies.Should().Equal(Currency.GBP);
            account.Currency.Should().Be(Currency.GBP);
        }
    }

    [Fact]
    public void EnsureMultiCurrency_SingleCurrencyCapabilities_Throws()
    {
        var act = () => Account.EnsureMultiCurrency(_ => false, "Monzo");

        act.Should().Throw<ArgumentException>().WithMessage("Monzo has one currency.");
    }

    [Fact]
    public void EnsureMultiCurrency_MultiCurrencyCapabilities_DoesNotThrow()
    {
        var act = () => Account.EnsureMultiCurrency(capability => capability == Capability.MultiCurrency, "Mãe");

        act.Should().NotThrow();
    }

    [Fact]
    public void ChosenCurrencies_RepeatedAndUnordered_AreDistinctAndOrdered()
    {
        Account.ChosenCurrencies([Currency.GBP, Currency.BRL, Currency.GBP]).Should().Equal(Currency.BRL, Currency.GBP);
    }

    [Fact]
    public void ChosenCurrencies_None_Throws()
    {
        var act = () => Account.ChosenCurrencies([]);

        act.Should().Throw<ArgumentException>().WithMessage("Choose at least one currency.");
    }

    [Fact]
    public void EnsureHasParticipants_WithoutTheCapability_Throws()
    {
        var act = () => Account.EnsureHasParticipants(_ => false, "Barclays");

        act.Should().Throw<ArgumentException>().WithMessage("Barclays has no participants.");
    }

    [Fact]
    public void EnsureHasParticipants_WithTheCapability_DoesNotThrow()
    {
        var act = () => Account.EnsureHasParticipants(capability => capability == Capability.HasParticipants, "Mãe");

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureHasCategorySetting_WithoutPots_Throws()
    {
        var act = () => Account.EnsureHasCategorySetting(_ => false, "Monzo");

        act.Should().Throw<ArgumentException>().WithMessage("Monzo has no category setting.");
    }

    [Fact]
    public void EnsureHasCategorySetting_WithPots_DoesNotThrow()
    {
        var act = () => Account.EnsureHasCategorySetting(capability => capability == Capability.HasPots, "Reserva");

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureSetupCanChange_WithRecordsToAnotherTemplate_ThrowsAndChangesNothing()
    {
        var account = CreateBank();

        var act = () => account.EnsureSetupCanChange(AccountTemplate.Pots, [Currency.GBP], hasRecords: true);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Template and currency can't change once the account has transactions or is linked.");
            account.Template.Should().Be(AccountTemplate.Bank);
        }
    }

    [Fact]
    public void EnsureSetupCanChange_WithoutRecordsToAnotherTemplate_DoesNotThrowOrChangeAnything()
    {
        var account = CreateBank();

        var act = () => account.EnsureSetupCanChange(AccountTemplate.Pots, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            act.Should().NotThrow();
            account.Template.Should().Be(AccountTemplate.Bank);
        }
    }

    [Fact]
    public void Create_WithCreditCardTemplate_HasTheCardCapabilitiesAndNoOpeningBalanceOrRoundUp()
    {
        var account = Account.Create("BA Amex", AccountTemplate.CreditCard, Currency.GBP);

        using (new AssertionScope())
        {
            account.Has(Capability.HasStatements).Should().BeTrue();
            account.Has(Capability.HasCategories).Should().BeTrue();
            account.Has(Capability.ReceivesPayments).Should().BeTrue();
            account.Has(Capability.CanPayBills).Should().BeFalse();
            account.OpeningBalance.Should().BeNull();
            account.RoundUp.Should().BeNull();
            account.JoinsDefaultGroup.Should().BeTrue();
            account.BalanceIsOwed.Should().BeTrue();
        }
    }

    [Fact]
    public void Create_CreditCardInAnotherCurrency_Throws()
    {
        var act = () => Account.Create("BA Amex", AccountTemplate.CreditCard, Currency.BRL);

        act.Should().Throw<ArgumentException>().WithMessage("CreditCard accounts must be GBP.");
    }

    [Fact]
    public void Pots_PotsAccount_StartsEmpty_OtherTemplatesHaveNone()
    {
        using (new AssertionScope())
        {
            Account.Create("Reserva", AccountTemplate.Pots, Currency.GBP).Pots.Should().BeEmpty();
            CreateBank().Pots.Should().BeNull();
            Account.Create("BA Amex", AccountTemplate.CreditCard, Currency.GBP).Pots.Should().BeNull();
        }
    }

    [Fact]
    public void AddPot_PotsAccount_KeepsThePotsInOrderAndOwnsThem()
    {
        var reserva = Account.Create("Reserva", AccountTemplate.Pots, Currency.GBP);
        var investimento = Pot.Create("Investimento", 50m);
        var ariana = Pot.Create("Ariana", 50m);

        reserva.AddPot(investimento);
        reserva.AddPot(ariana);

        using (new AssertionScope())
        {
            reserva.Pots.Should().Equal(investimento, ariana);
            reserva.OwnsPot(ariana.Id).Should().BeTrue();
            reserva.OwnsPot(Guid.NewGuid()).Should().BeFalse();
        }
    }

    [Fact]
    public void AddPot_AccountWithoutPots_Throws()
    {
        var act = () => CreateBank().AddPot(Pot.Create("Investimento", 50m));

        act.Should().Throw<ArgumentException>().WithMessage("Chase has no pots.");
    }

    [Fact]
    public void AddPot_NameAlreadyUsedInAnyCase_ThrowsAndKeepsThePots()
    {
        var reserva = Account.Create("Reserva", AccountTemplate.Pots, Currency.GBP);
        reserva.AddPot(Pot.Create("Investimento", 50m));

        var act = () => reserva.AddPot(Pot.Create("INVESTIMENTO", 10m));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("A pot named \"INVESTIMENTO\" already exists.");
            reserva.Pots.Should().ContainSingle();
        }
    }

    private static (Account Reserva, Pot Investimento, Pot Ariana) ReservaWithTwoPots()
    {
        var reserva = Account.Create("Reserva", AccountTemplate.Pots, Currency.GBP);
        var investimento = Pot.Create("Investimento", 60m);
        var ariana = Pot.Create("Ariana", 40m);
        reserva.AddPot(investimento);
        reserva.AddPot(ariana);
        return (reserva, investimento, ariana);
    }

    private static void ShouldKeepThePots(Account reserva, Pot investimento, Pot ariana)
    {
        reserva.Pots.Should().Equal(investimento, ariana);
        (investimento.Name, investimento.SplitPercentage, investimento.IsActive).Should().Be(("Investimento", 60m, true));
        (ariana.Name, ariana.SplitPercentage, ariana.IsActive).Should().Be(("Ariana", 40m, true));
    }

    [Fact]
    public void ReplacePots_RenameSplitDeactivateAndAdd_AppliesAllAndKeepsExistingOrder()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        reserva.ReplacePots(
        [
            new PotChange(null, " Holidays ", 16.67m, true),
            new PotChange(ariana.Id, " Ari ", 33.33m, true),
            new PotChange(investimento.Id, "Investimento", 50m, true),
            new PotChange(null, "Old", 10m, false)
        ]);

        using (new AssertionScope())
        {
            reserva.Pots!.Select(pot => (pot.Name, pot.SplitPercentage, pot.IsActive)).Should().Equal(
                ("Investimento", 50m, true), ("Ari", 33.33m, true), ("Holidays", 16.67m, true), ("Old", 10m, false));
            reserva.Pots![0].Should().BeSameAs(investimento);
            reserva.Pots![1].Should().BeSameAs(ariana);
        }
    }

    [Fact]
    public void ReplacePots_SwappingTwoNames_IsAllowed()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        reserva.ReplacePots([new PotChange(investimento.Id, "Ariana", 60m, true), new PotChange(ariana.Id, "Investimento", 40m, true)]);

        reserva.Pots!.Select(pot => pot.Name).Should().Equal("Ariana", "Investimento");
    }

    [Theory]
    [InlineData(55, 40, "Active pots must total 100% (now 95%).")]
    [InlineData(59.99, 40, "Active pots must total 100% (now 99.99%).")]
    [InlineData(60, 40.5, "Active pots must total 100% (now 100.5%).")]
    [InlineData(60.004, 40, "Active pots must total 100% (now 100.004%).")]
    public void ReplacePots_ActiveSplitNot100_ThrowsAndChangesNothing(double first, double second, string message)
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots(
        [
            new PotChange(investimento.Id, "Renamed", (decimal)first, true),
            new PotChange(ariana.Id, "Ariana", (decimal)second, true)
        ]);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            ShouldKeepThePots(reserva, investimento, ariana);
        }
    }

    [Fact]
    public void ReplacePots_EveryPotInactive_Throws()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots([new PotChange(investimento.Id, "Investimento", 60m, false), new PotChange(ariana.Id, "Ariana", 40m, false)]);

        act.Should().Throw<ArgumentException>().WithMessage("Active pots must total 100% (now 0%).");
    }

    [Fact]
    public void ReplacePots_InactivePotsSplit_DoesNotCountTowardTheTotal()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        reserva.ReplacePots([new PotChange(investimento.Id, "Investimento", 100m, true), new PotChange(ariana.Id, "Ariana", 40m, false)]);

        ariana.IsActive.Should().BeFalse();
    }

    [Fact]
    public void ReplacePots_PotMissingFromTheList_ThrowsAndChangesNothing()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots([new PotChange(investimento.Id, "Renamed", 100m, true)]);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Every pot must be in the list; pots can't be deleted.");
            ShouldKeepThePots(reserva, investimento, ariana);
        }
    }

    [Fact]
    public void ReplacePots_PotListedTwice_Throws()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots(
        [
            new PotChange(investimento.Id, "One", 30m, true),
            new PotChange(investimento.Id, "Two", 30m, true),
            new PotChange(ariana.Id, "Ariana", 40m, true)
        ]);

        act.Should().Throw<ArgumentException>().WithMessage("Every pot must be in the list; pots can't be deleted.");
    }

    [Fact]
    public void ReplacePots_PotOfAnotherAccount_Throws()
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots(
        [
            new PotChange(investimento.Id, "Investimento", 60m, true),
            new PotChange(ariana.Id, "Ariana", 40m, true),
            new PotChange(Guid.NewGuid(), "Foreign", 0m, false)
        ]);

        act.Should().Throw<ArgumentException>().WithMessage("That pot isn't in Reserva.");
    }

    [Fact]
    public void FindPot_OwnPot_ReturnsIt()
    {
        var (reserva, _, ariana) = ReservaWithTwoPots();

        reserva.FindPot(ariana.Id).Should().BeSameAs(ariana);
    }

    [Fact]
    public void FindPot_PotOfAnotherAccount_Throws()
    {
        var (reserva, _, _) = ReservaWithTwoPots();

        var act = () => reserva.FindPot(Guid.NewGuid());

        act.Should().Throw<ArgumentException>().WithMessage("That pot isn't in Reserva.");
    }

    [Fact]
    public void EnsureOwnsPot_OwnPot_DoesNotThrow()
    {
        var (reserva, investimento, _) = ReservaWithTwoPots();

        var act = () => reserva.EnsureOwnsPot(investimento.Id);

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureOwnsPot_PotOfAnotherAccount_Throws()
    {
        var (reserva, _, _) = ReservaWithTwoPots();

        var act = () => reserva.EnsureOwnsPot(Guid.NewGuid());

        act.Should().Throw<ArgumentException>().WithMessage("That pot isn't in Reserva.");
    }

    [Theory]
    [InlineData("ARIANA")]
    [InlineData(" ariana ")]
    public void ReplacePots_DuplicateNameInAnyCase_ThrowsAndChangesNothing(string newName)
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots(
        [
            new PotChange(investimento.Id, "Investimento", 60m, true),
            new PotChange(ariana.Id, "Ariana", 40m, true),
            new PotChange(null, newName, 0m, false)
        ]);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("A pot named \"Ariana\" already exists.");
            ShouldKeepThePots(reserva, investimento, ariana);
        }
    }

    [Theory]
    [InlineData("  ", 40, "Pot name is required.")]
    [InlineData("Ariana", 101, "Split percentage must be between 0 and 100.")]
    [InlineData("Ariana", -1, "Split percentage must be between 0 and 100.")]
    public void ReplacePots_InvalidPotAfterAValidOne_ThrowsAndChangesNothing(string name, double split, string message)
    {
        var (reserva, investimento, ariana) = ReservaWithTwoPots();

        var act = () => reserva.ReplacePots(
        [
            new PotChange(investimento.Id, "Renamed", 60m, true),
            new PotChange(ariana.Id, name, (decimal)split, true)
        ]);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            ShouldKeepThePots(reserva, investimento, ariana);
        }
    }

    [Fact]
    public void ReplacePots_AccountWithoutPots_Throws()
    {
        var act = () => CreateBank().ReplacePots([]);

        act.Should().Throw<ArgumentException>().WithMessage("Chase has no pots.");
    }

    [Fact]
    public void ChangeSetup_AwayFromPots_DropsThePots()
    {
        var account = Account.Create("Holiday", AccountTemplate.Pots, Currency.GBP);
        account.AddPot(Pot.Create("Trip", 100m));

        account.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            account.Pots.Should().BeNull();
            account.ChangeSetup(AccountTemplate.Pots, [Currency.GBP], hasRecords: false);
            account.Pots.Should().BeEmpty();
        }
    }

    [Fact]
    public void SetCategory_PotsAccount_SetsIt()
    {
        var reserva = Account.Create("Reserva", AccountTemplate.Pots, Currency.GBP);
        var category = Category.Create("Reserva");

        reserva.SetCategory(category);

        reserva.Category.Should().BeSameAs(category);
    }

    [Fact]
    public void SetCategory_AccountWithoutPots_ThrowsAndLeavesItUnset()
    {
        var bank = CreateBank();

        var act = () => bank.SetCategory(Category.Create("Reserva"));

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Chase has no category setting.");
            bank.Category.Should().BeNull();
        }
    }

    [Fact]
    public void ChangeSetup_AwayFromPots_DropsTheCategory()
    {
        var account = Account.Create("Holiday", AccountTemplate.Pots, Currency.GBP);
        account.SetCategory(Category.Create("Holidays"));

        account.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        account.Category.Should().BeNull();
    }

    [Fact]
    public void Create_Settlement_StartsWithItsCurrencyAndNoOtherParticipant()
    {
        var account = CreateSettlement();

        using (new AssertionScope())
        {
            account.Currencies.Should().Equal(Currency.GBP);
            account.OtherParticipant.Should().BeNull();
        }
    }

    [Fact]
    public void Currencies_AccountWithoutMultiCurrency_IsItsOneCurrency()
    {
        CreateBank().Currencies.Should().Equal(Currency.GBP);
    }

    [Fact]
    public void SetCurrencies_GivenOutOfOrderWithDuplicates_StoresThemOnceInCodeOrderAndCurrencyIsTheFirst()
    {
        var account = CreateSettlement();

        account.SetCurrencies([Currency.GBP, Currency.BRL, Currency.GBP]);

        using (new AssertionScope())
        {
            account.Currencies.Should().Equal(Currency.BRL, Currency.GBP);
            account.Currency.Should().Be(Currency.BRL);
        }
    }

    [Fact]
    public void SetCurrencies_None_ThrowsAndKeepsTheCurrencies()
    {
        var account = CreateSettlement();

        var act = () => account.SetCurrencies([]);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Choose at least one currency.");
            account.Currencies.Should().Equal(Currency.GBP);
        }
    }

    [Fact]
    public void SetCurrencies_ACurrencyTheTemplateDoesNotAllow_ThrowsAndKeepsTheCurrencies()
    {
        var account = CreateSettlement();

        var act = () => account.SetCurrencies([Currency.BRL, Currency.USD]);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Settlement accounts must be BRL or GBP.");
            account.Currencies.Should().Equal(Currency.GBP);
            account.Currency.Should().Be(Currency.GBP);
        }
    }

    [Fact]
    public void SetCurrencies_AccountWithoutMultiCurrency_Throws()
    {
        var act = () => CreateBank().SetCurrencies([Currency.GBP]);

        act.Should().Throw<ArgumentException>().WithMessage("Chase has one currency.");
    }

    [Fact]
    public void Create_SettlementInUsd_ThrowsWithTheTemplatesCurrencies()
    {
        var act = () => Account.Create("Mãe", AccountTemplate.Settlement, Currency.USD);

        act.Should().Throw<ArgumentException>().WithMessage("Settlement accounts must be BRL or GBP.");
    }

    [Fact]
    public void SetOtherParticipant_PaddedName_StoresItTrimmed()
    {
        var account = CreateSettlement();

        account.SetOtherParticipant("  Mãe  ");

        account.OtherParticipant.Should().Be("Mãe");
    }

    [Fact]
    public void SetOtherParticipant_SixtyCharacters_IsAccepted()
    {
        var account = CreateSettlement();
        var name = new string('a', Account.MaxOtherParticipantLength);

        account.SetOtherParticipant(name);

        account.OtherParticipant.Should().Be(name);
    }

    [Theory]
    [InlineData("", "Enter the other participant's name.")]
    [InlineData("   ", "Enter the other participant's name.")]
    [InlineData(null, "Enter the other participant's name.")]
    [InlineData("you", "The other participant can't be called You.")]
    [InlineData(" YOU ", "The other participant can't be called You.")]
    public void SetOtherParticipant_InvalidName_ThrowsAndKeepsTheName(string? name, string message)
    {
        var account = CreateSettlement();
        account.SetOtherParticipant("Mãe");

        var act = () => account.SetOtherParticipant(name!);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(message);
            account.OtherParticipant.Should().Be("Mãe");
        }
    }

    [Fact]
    public void SetOtherParticipant_SixtyOneCharacters_Throws()
    {
        var act = () => CreateSettlement().SetOtherParticipant(new string('a', Account.MaxOtherParticipantLength + 1));

        act.Should().Throw<ArgumentException>().WithMessage("The other participant's name must be 60 characters or fewer.");
    }

    [Fact]
    public void SetOtherParticipant_AccountWithoutParticipants_Throws()
    {
        var act = () => CreateBank().SetOtherParticipant("Mãe");

        act.Should().Throw<ArgumentException>().WithMessage("Chase has no participants.");
    }

    [Fact]
    public void ChangeSetup_AwayFromSettlement_ClearsTheCurrenciesAndTheOtherParticipant()
    {
        var account = CreateSettlement();
        account.SetCurrencies([Currency.BRL, Currency.GBP]);
        account.SetOtherParticipant("Mãe");

        account.ChangeSetup(AccountTemplate.Pots, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            account.Currencies.Should().Equal(Currency.GBP);
            account.Currency.Should().Be(Currency.GBP);
            account.OtherParticipant.Should().BeNull();
        }
    }

    [Fact]
    public void ChangeSetup_ToSettlement_StartsWithTheGivenCurrencyAndNoOtherParticipant()
    {
        var account = CreateBank();

        account.ChangeSetup(AccountTemplate.Settlement, [Currency.BRL], hasRecords: false);

        using (new AssertionScope())
        {
            account.Currencies.Should().Equal(Currency.BRL);
            account.Currency.Should().Be(Currency.BRL);
            account.OtherParticipant.Should().BeNull();
            account.OpeningBalance.Should().BeNull();
            account.RoundUp.Should().BeNull();
        }
    }

    [Fact]
    public void NullArguments_AreRejected()
    {
        var bank = TestAccounts.Bank("Barclays");
        var pots = TestAccounts.Pots("Reserva");

        using var _ = new AssertionScope();
        FluentActions.Invoking(() => Account.CreateWithCapabilities("Custom", Currency.GBP, null!)).Should().Throw<ArgumentNullException>().WithParameterName("capabilities");
        FluentActions.Invoking(() => bank.SetCurrencies(null!)).Should().Throw<ArgumentNullException>().WithParameterName("currencies");
        FluentActions.Invoking(() => pots.AddPot(null!)).Should().Throw<ArgumentNullException>().WithParameterName("pot");
        FluentActions.Invoking(() => pots.EnsureCanReplacePots(null!)).Should().Throw<ArgumentNullException>().WithParameterName("changes");
        FluentActions.Invoking(() => pots.SetCategory(null!)).Should().Throw<ArgumentNullException>().WithParameterName("category");
    }

    [Fact]
    public void ChangeSetup_SettlementCurrencies_KeepsTheOtherParticipant()
    {
        var account = TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], otherParticipant: "Mãe");

        account.ChangeSetup(AccountTemplate.Settlement, [Currency.GBP], hasRecords: false);

        account.OtherParticipant.Should().Be("Mãe");
    }

    private static SavingsTerms MonthlyTerms() =>
        SavingsTerms.Create(InterestFrequency.Monthly, 5, isTaxFree: false, [InterestRate.Create(4.5m, new DateOnly(2026, 9, 1))]);

    [Fact]
    public void Create_WithSavingsTemplate_KeepsTheTermsAndCanPayExpensesButNotBillsOrRoundUp()
    {
        var terms = MonthlyTerms();

        var account = Account.Create("Chase Save", AccountTemplate.Savings, Currency.GBP, terms);

        using (new AssertionScope())
        {
            account.Savings.Should().BeSameAs(terms);
            account.OpeningBalance.Should().NotBeNull();
            account.RoundUp.Should().BeNull();
            account.CanPay.Should().BeTrue();
            account.Invoking(a => a.EnsureCanPayBills()).Should().Throw<ArgumentException>()
                .WithMessage(Account.PaysExpensesOnlyMessage("Chase Save"));
        }
    }

    [Fact]
    public void Create_WithSavingsTemplateWithoutTerms_Throws()
    {
        var act = () => Account.Create("Chase Save", AccountTemplate.Savings, Currency.GBP);

        act.Should().Throw<ArgumentException>().WithMessage(Account.MissingSavingsTermsMessage);
    }

    [Fact]
    public void Create_WithSavingsTemplateInBrl_Throws()
    {
        var act = () => Account.Create("Poupança", AccountTemplate.Savings, Currency.BRL, MonthlyTerms());

        act.Should().Throw<ArgumentException>().WithMessage("Savings accounts must be GBP.");
    }

    [Fact]
    public void Create_WithTermsForAnotherTemplate_Throws()
    {
        var act = () => Account.Create("Chase", AccountTemplate.Bank, Currency.GBP, MonthlyTerms());

        act.Should().Throw<ArgumentException>().WithMessage("Bank accounts don't earn interest.");
    }

    [Fact]
    public void SetSavings_OnASavingsAccount_ReplacesTheTerms()
    {
        var account = TestAccounts.Savings("Chase Save");
        var daily = SavingsTerms.Create(InterestFrequency.Daily, null, isTaxFree: true, [InterestRate.Create(3m, new DateOnly(2026, 1, 1))]);

        account.SetSavings(daily);

        account.Savings.Should().BeSameAs(daily);
    }

    [Fact]
    public void SetSavings_OnABankAccount_Throws()
    {
        var act = () => CreateBank().SetSavings(MonthlyTerms());

        act.Should().Throw<ArgumentException>().WithMessage("Bank accounts don't earn interest.");
    }

    [Fact]
    public void ChangeSetup_ToSavingsWithoutTerms_ThrowsAndLeavesTheAccountUntouched()
    {
        var account = CreateBank();

        var act = () => account.ChangeSetup(AccountTemplate.Savings, [Currency.GBP], hasRecords: false);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage(Account.MissingSavingsTermsMessage);
            account.Template.Should().Be(AccountTemplate.Bank);
            account.RoundUp.Should().NotBeNull();
        }
    }

    [Fact]
    public void ChangeSetup_ToSavingsWithTerms_SetsThemAndDropsRoundUp()
    {
        var account = CreateBank();
        var terms = MonthlyTerms();

        account.ChangeSetup(AccountTemplate.Savings, [Currency.GBP], hasRecords: false, terms);

        using (new AssertionScope())
        {
            account.Template.Should().Be(AccountTemplate.Savings);
            account.Savings.Should().BeSameAs(terms);
            account.RoundUp.Should().BeNull();
        }
    }

    [Fact]
    public void ChangeSetup_AwayFromSavings_DropsTheTerms()
    {
        var account = TestAccounts.Savings("Chase Save");

        account.ChangeSetup(AccountTemplate.Bank, [Currency.GBP], hasRecords: false);

        account.Savings.Should().BeNull();
    }
}
