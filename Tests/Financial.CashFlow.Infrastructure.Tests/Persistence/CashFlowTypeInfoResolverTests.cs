using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.CashFlow.Infrastructure.Persistence;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Financial.TestUtilities;

namespace Financial.CashFlow.Infrastructure.Tests.Persistence;

[Trait("Category", "Unit")]
public class CashFlowTypeInfoResolverTests
{
    private static JsonSerializerOptions CreateOptions(ReferenceResolutionContext? context = null) => new()
    {
        TypeInfoResolver = new CashFlowTypeInfoResolver(context)
    };

    public static TheoryData<Type, string, bool> ReferenceProperties => new()
    {
        { typeof(Income), "AccountId", true },
        { typeof(Income), "IncomeSourceId", true },
        { typeof(Expense), "PaymentSourceAccountId", true },
        { typeof(Transfer), "SourceAccountId", true },
        { typeof(Transfer), "DestinationAccountId", true },
        { typeof(BalanceAdjustment), "AccountId", true },
        { typeof(SettlementTransaction), "AccountId", true },
        { typeof(InvestmentSnapshot), "InvestmentAccountId", true },
        { typeof(PotTransaction), "BucketId", true },
        { typeof(Expense), "CreditCardId", true },
        { typeof(CardStatement), "CreditCardId", true },
        { typeof(Expense), "CategoryId", true },
        { typeof(PotTransaction), "IncomeId", false },
        { typeof(InvestmentAccount), "CreditCardId", false },
        { typeof(InvestmentAccount), "PotsAccountId", false },
        { typeof(IncomeSource), "PotsAccountId", false },
        { typeof(Income), "PotsAccountId", false }
    };

    [Theory]
    [MemberData(nameof(ReferenceProperties))]
    public void GetTypeInfo_ReferenceProperty_IsWrittenUnderItsWireNameAndRequiredOnlyWhenEveryRecordHasIt(Type owningType, string wireName, bool isRequired)
    {
        var options = CreateOptions();

        var typeInfo = options.TypeInfoResolver!.GetTypeInfo(owningType, options);

        typeInfo!.Properties.Should().ContainSingle(p => p.Name == wireName).Which.IsRequired.Should().Be(isRequired);
    }

    [Fact]
    public void GetTypeInfo_ForManagedType_EnablesPrivateConstructor()
    {
        var options = CreateOptions();

        var typeInfo = options.TypeInfoResolver!.GetTypeInfo(typeof(Expense), options);

        typeInfo!.CreateObject.Should().NotBeNull();
    }

    public static TheoryData<Type> ManagedTypes => new(CashFlowTypeInfoResolver.ManagedTypes);

    [Theory]
    [MemberData(nameof(ManagedTypes))]
    public void GetTypeInfo_ForManagedType_WritesExactlyThePropertiesWithASetter(Type type)
    {
        var options = CreateOptions();

        var typeInfo = options.TypeInfoResolver!.GetTypeInfo(type, options);

        StoredJsonProperties.Written(typeInfo!).Should().BeEquivalentTo(StoredJsonProperties.Settable(type));
    }

    [Fact]
    public void GetTypeInfo_ForManagedType_WiresSettableProperties()
    {
        var options = CreateOptions();

        var typeInfo = options.TypeInfoResolver!.GetTypeInfo(typeof(Expense), options);

        var descriptionProp = typeInfo!.Properties.Should().ContainSingle(p => p.Name == nameof(Expense.Description)).Subject;
        descriptionProp.Set.Should().NotBeNull();
    }

    [Fact]
    public void GetTypeInfo_ForUnmanagedType_ReturnsUnmodifiedTypeInfo()
    {
        var options = CreateOptions();

        var typeInfo = options.TypeInfoResolver!.GetTypeInfo(typeof(string), options);

        typeInfo.Should().NotBeNull();
        typeInfo!.Kind.Should().Be(JsonTypeInfoKind.None);
    }

    [Fact]
    public void GetTypeInfo_RoundTripsExpenseThroughPrivateConstructor()
    {
        var bank = TestAccounts.Bank("Barclays", roundUpEnabled: false);
        var category = Category.Create("Mercado");
        var context = new ReferenceResolutionContext();
        context.Accounts[bank.Id] = bank;
        context.Categories[category.Id] = category;
        var options = CreateOptions(context);
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Weekly groceries", 54.32m, category, bank, null);

        var json = JsonSerializer.Serialize(expense, CreateOptions());
        var deserialized = JsonSerializer.Deserialize<Expense>(json, options);

        deserialized.Should().NotBeNull();
        deserialized!.Id.Should().Be(expense.Id);
        deserialized.Description.Should().Be("Weekly groceries");
        deserialized.Value.Should().Be(54.32m);
        deserialized.Category.Should().BeSameAs(category);
        deserialized.PaymentSourceAccount.Should().BeSameAs(bank);
    }

    [Fact]
    [Trait("AC", "P65-F01-cashback-setting-05")]
    public void Serialize_ExpenseWithoutCashback_OmitsTheCashbackKey()
    {
        var bank = TestAccounts.Bank("Chase");
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Lunch", 12.50m, Category.Create("Mercado"), bank, null);

        JsonSerializer.Serialize(expense, CreateOptions()).Should().NotContain(nameof(Expense.CashbackAmount));
    }

    [Fact]
    public void GetTypeInfo_RoundTripsExpenseCashback()
    {
        var bank = TestAccounts.Bank("Chase", cashbackRatePercent: 2m);
        var category = Category.Create("Mercado");
        var context = new ReferenceResolutionContext();
        context.Accounts[bank.Id] = bank;
        context.Categories[category.Id] = category;
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Lunch", 12.50m, category, bank, null);
        expense.SetCashbackAmount(0.25m);

        var json = JsonSerializer.Serialize(expense, CreateOptions());
        var deserialized = JsonSerializer.Deserialize<Expense>(json, CreateOptions(context))!;

        deserialized.CashbackAmount.Should().Be(0.25m);
    }

    [Fact]
    public void Expense_OfferEndDate_RoundTrips_AndIsOmittedWhenNull()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        var category = Category.Create("Extras");
        var context = new ReferenceResolutionContext();
        context.Accounts[card.Id] = card;
        context.Categories[category.Id] = category;
        var withOffer = Expense.Create(new DateOnly(2026, 10, 4), "Robert Dyas", 102.94m, category, null, card);
        withOffer.SetOfferEndDate(new DateOnly(2027, 2, 4));
        var withoutOffer = Expense.Create(new DateOnly(2026, 10, 4), "Lunch", 12.50m, category, null, card);

        var json = JsonSerializer.Serialize(withOffer, CreateOptions());
        var deserialized = JsonSerializer.Deserialize<Expense>(json, CreateOptions(context))!;

        using (new AssertionScope())
        {
            json.Should().Contain("\"OfferEndDate\":\"2027-02-04\"");
            deserialized.OfferEndDate.Should().Be(new DateOnly(2027, 2, 4));
            JsonSerializer.Serialize(withoutOffer, CreateOptions()).Should().NotContain(nameof(Expense.OfferEndDate));
        }
    }

    [Fact]
    public void CardStatement_MinimumPayment_RoundTrips_AndIsOmittedWhenNull()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        var context = new ReferenceResolutionContext();
        context.Accounts[card.Id] = card;
        var typed = CardStatement.Create(card, 2026, 12);
        typed.SetMinimumPayment(7.50m);
        var estimated = CardStatement.Create(card, 2026, 12);

        var json = JsonSerializer.Serialize(typed, CreateOptions());
        var deserialized = JsonSerializer.Deserialize<CardStatement>(json, CreateOptions(context))!;

        using (new AssertionScope())
        {
            json.Should().Contain("\"MinimumPayment\":7.50");
            deserialized.MinimumPayment.Should().Be(7.50m);
            JsonSerializer.Serialize(estimated, CreateOptions()).Should().NotContain(nameof(CardStatement.MinimumPayment));
        }
    }

    [Fact]
    public void GetTypeInfo_RoundTripsExpense_RecomputesPaymentStatusFromCreditCardAndPaymentSource()
    {
        var creditCard = TestAccounts.CreditCard("Chase Mastercard 4023");
        var category = Category.Create("Extras");
        var context = new ReferenceResolutionContext();
        context.Accounts[creditCard.Id] = creditCard;
        context.Categories[category.Id] = category;
        var options = CreateOptions(context);
        var expense = Expense.Create(new DateOnly(2026, 7, 1), "Charge", 10m, category, null, creditCard);

        var json = JsonSerializer.Serialize(expense, CreateOptions());
        var deserialized = JsonSerializer.Deserialize<Expense>(json, options);

        deserialized.Should().NotBeNull();
        deserialized!.PaymentStatus.Should().Be(ExpensePaymentStatus.CreditCardCharge);
    }

    [Fact]
    public void Expense_IsPending_RoundTrips_AndIsOmittedWhenConfirmed()
    {
        var card = TestAccounts.CreditCard("Amex");
        card.SetTracksPendingCharges(true);
        var category = Category.Create("Extras");
        var context = new ReferenceResolutionContext();
        context.Accounts[card.Id] = card;
        context.Categories[category.Id] = category;
        var charge = Expense.Create(new DateOnly(2026, 12, 6), "Train tickets", 50m, category, null, card);
        var confirmedJson = JsonSerializer.Serialize(charge, CreateOptions());
        charge.SetPending(true);

        var pendingJson = JsonSerializer.Serialize(charge, CreateOptions());

        using (new AssertionScope())
        {
            pendingJson.Should().Contain("\"IsPending\":true");
            JsonSerializer.Deserialize<Expense>(pendingJson, CreateOptions(context))!.IsPending.Should().BeTrue();
            confirmedJson.Should().NotContain("IsPending");
            JsonSerializer.Deserialize<Expense>(confirmedJson, CreateOptions(context))!.IsPending.Should().BeFalse();
        }
    }

    private static (Expense Refund, ReferenceResolutionContext Context) RefundOnATrackedCard()
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        var category = Category.Create("Extras");
        var context = new ReferenceResolutionContext();
        context.Accounts[card.Id] = card;
        context.Categories[category.Id] = category;
        return (Expense.Create(new DateOnly(2026, 12, 8), "Refund", -80m, category, null, card), context);
    }

    [Fact]
    public void RefundTargets_Applied_RoundTripWithOnlyTheKeysOfEachKind()
    {
        var (refund, context) = RefundOnATrackedCard();
        RefundTarget[] targets =
        [
            RefundTarget.ForOffer(new Guid("6f1e0000-0000-0000-0000-000000000001"), 15m),
            RefundTarget.ForStatement(2026, 12, 60m),
            RefundTarget.ForCardCredit(2.50m)
        ];
        refund.DecideRefund(targets);

        var json = JsonSerializer.Serialize(refund, CreateOptions());

        using (new AssertionScope())
        {
            json.Should().Contain(
                """
                "RefundTargets":[{"ChargeId":"6f1e0000-0000-0000-0000-000000000001","Amount":15},{"StatementMonth":"2026-12-01","Amount":60},{"Amount":2.50}]
                """);
            JsonSerializer.Deserialize<Expense>(json, CreateOptions(context))!.RefundTargets.Should().Equal(targets);
        }
    }

    [Fact]
    public void RefundTargets_LeftNotApplied_IsAnEmptyListAndNotAnAbsentKey()
    {
        var (refund, context) = RefundOnATrackedCard();
        refund.DecideRefund([]);

        var json = JsonSerializer.Serialize(refund, CreateOptions());

        using (new AssertionScope())
        {
            json.Should().Contain("\"RefundTargets\":[]");
            JsonSerializer.Deserialize<Expense>(json, CreateOptions(context))!.RefundTargets.Should().NotBeNull().And.BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-04")]
    public void RefundTargets_NotDecidedOrChoiceRemoved_LeavesTheEntryAsItWas()
    {
        var (refund, context) = RefundOnATrackedCard();
        var before = JsonSerializer.Serialize(refund, CreateOptions());

        refund.DecideRefund([RefundTarget.ForCardCredit(10m)]);
        refund.ClearRefundChoice();

        var loaded = JsonSerializer.Deserialize<Expense>(before, CreateOptions(context))!;
        using (new AssertionScope())
        {
            before.Should().NotContain("RefundTargets");
            JsonSerializer.Serialize(refund, CreateOptions()).Should().Be(before);
            loaded.RefundTargets.Should().BeNull();
            JsonSerializer.Serialize(loaded, CreateOptions()).Should().Be(before);
        }
    }
}
