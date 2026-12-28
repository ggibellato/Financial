using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Persistence;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Financial.CashFlow.Infrastructure.Persistence;

public class CashFlowTypeInfoResolver : DefaultJsonTypeInfoResolver
{
    internal static readonly IReadOnlySet<Type> ManagedTypes = new HashSet<Type>
    {
        typeof(CashFlowData),
        typeof(Expense),
        typeof(RefundTarget),
        typeof(PotTransaction),
        typeof(CardStatement),
        typeof(RecurringBill),
        typeof(SettlementTransaction),
        typeof(InvestmentSnapshot),
        typeof(InvestmentAccount),
        typeof(Account),
        typeof(IncomeSource),
        typeof(Pot),
        typeof(Category),
        typeof(Income),
        typeof(Transfer),
        typeof(BalanceAdjustment),
        typeof(ExternalPayment),
        typeof(AssetLine),
        typeof(BrokerPortfolios),
        typeof(AssetRecord),
        typeof(AssetValue),
        typeof(TitheCarryForward)
    };

    // Maps each reference-typed property to its wire name and whether the key must be present in
    // JSON; the reference converter itself is resolved separately per-property since it needs the
    // resolver's own context instance. IsRequired is true for every property that was already
    // present (even if null-valued) in every pre-existing record the day it was introduced -
    // PotTransaction.Income is the first exception: a brand-new key with zero prior occurrences,
    // so an absent key must be tolerated (it just means "not linked") rather than rejected.
    private static readonly Dictionary<(Type OwningType, string PropertyName), (string WireName, bool IsRequired)> ReferenceProperties = new()
    {
        [(typeof(Income), nameof(Income.Account))] = ("AccountId", true),
        [(typeof(Income), nameof(Income.IncomeSource))] = ("IncomeSourceId", true),
        [(typeof(Expense), nameof(Expense.PaymentSourceAccount))] = ("PaymentSourceAccountId", true),
        [(typeof(Transfer), nameof(Transfer.SourceAccount))] = ("SourceAccountId", true),
        [(typeof(Transfer), nameof(Transfer.DestinationAccount))] = ("DestinationAccountId", true),
        [(typeof(BalanceAdjustment), nameof(BalanceAdjustment.Account))] = ("AccountId", true),
        [(typeof(ExternalPayment), nameof(ExternalPayment.Account))] = ("AccountId", true),
        [(typeof(SettlementTransaction), nameof(SettlementTransaction.Account))] = ("AccountId", true),
        [(typeof(InvestmentSnapshot), nameof(InvestmentSnapshot.Account))] = ("InvestmentAccountId", true),
        [(typeof(PotTransaction), nameof(PotTransaction.Pot))] = ("BucketId", true),
        [(typeof(Expense), nameof(Expense.CreditCard))] = ("CreditCardId", true),
        [(typeof(CardStatement), nameof(CardStatement.CreditCard))] = ("CreditCardId", true),
        [(typeof(Expense), nameof(Expense.Category))] = ("CategoryId", true),
        [(typeof(PotTransaction), nameof(PotTransaction.Income))] = ("IncomeId", false),
        [(typeof(InvestmentAccount), nameof(InvestmentAccount.CreditCard))] = ("CreditCardId", false),
        [(typeof(InvestmentAccount), nameof(InvestmentAccount.PotsAccount))] = ("PotsAccountId", false),
        [(typeof(InvestmentAccount), nameof(InvestmentAccount.SavingsAccount))] = ("SavingsAccountId", false),
        [(typeof(IncomeSource), nameof(IncomeSource.PotsAccount))] = ("PotsAccountId", false),
        [(typeof(Income), nameof(Income.PotsAccount))] = ("PotsAccountId", false),
        [(typeof(Category), nameof(Category.Parent))] = ("ParentId", false),
        [(typeof(AssetValue), nameof(AssetValue.Line))] = ("AssetLineId", true),
        [(typeof(AssetLine), nameof(AssetLine.SourceAccount))] = ("SourceAccountId", false),
    };

    private static readonly HashSet<(Type OwningType, string PropertyName)> PropertiesOmittedWhenNull =
    [
        (typeof(Transfer), nameof(Transfer.DestinationAmount)),
        (typeof(CardStatement), nameof(CardStatement.PaymentTransferId)),
        (typeof(CardStatement), nameof(CardStatement.SettledOn)),
        (typeof(CardStatement), nameof(CardStatement.MinimumPayment)),
        (typeof(Expense), nameof(Expense.OperationId)),
        (typeof(Expense), nameof(Expense.ReportingMonth)),
        (typeof(Expense), nameof(Expense.CashbackAmount)),
        (typeof(Expense), nameof(Expense.OfferEndDate)),
        (typeof(Expense), nameof(Expense.RefundTargets)),
        (typeof(RefundTarget), nameof(RefundTarget.ChargeId)),
        (typeof(RefundTarget), nameof(RefundTarget.StatementMonth)),
        (typeof(PotTransaction), nameof(PotTransaction.OperationId)),
        (typeof(RecurringBill), nameof(RecurringBill.LastPaidCategoryId)),
        (typeof(InvestmentAccount), nameof(InvestmentAccount.SavingsAccount)),
        (typeof(Category), nameof(Category.Parent)),
        (typeof(AssetLine), nameof(AssetLine.Note)),
        (typeof(AssetLine), nameof(AssetLine.SourceAccount)),
        (typeof(AssetLine), nameof(AssetLine.SourceBroker))
    ];

    // A category's parent may come later in the same list, so CashFlowDataConverter applies it in a second pass.
    private static readonly HashSet<(Type OwningType, string PropertyName)> PropertiesNotRead =
    [
        (typeof(Category), nameof(Category.Parent))
    ];

    private static readonly HashSet<(Type OwningType, string PropertyName)> PropertiesOmittedWhenFalse =
    [
        (typeof(Expense), nameof(Expense.IsPending))
    ];

    private readonly ReferenceResolutionContext? _context;

    public CashFlowTypeInfoResolver(ReferenceResolutionContext? context = null)
    {
        _context = context;
    }

    public override JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        var typeInfo = base.GetTypeInfo(type, options);

        if (!ManagedTypes.Contains(type) || typeInfo.Kind != JsonTypeInfoKind.Object)
            return typeInfo;

        ReflectionJsonTypeInfoHelpers.EnablePrivateConstructor(type, typeInfo);
        ReflectionJsonTypeInfoHelpers.RemoveSetterlessProperties(typeInfo);
        ConfigureProperties(type, typeInfo);

        return typeInfo;
    }

    private void ConfigureProperties(Type type, JsonTypeInfo typeInfo)
    {
        foreach (var jsonProp in typeInfo.Properties)
        {
            ReflectionJsonTypeInfoHelpers.WirePropertySetter(type, jsonProp);
            OmitWhenNull(type, jsonProp);
            OmitWhenFalse(type, jsonProp);
            SkipOnRead(type, jsonProp);
            ConfigureReferenceProperty(type, jsonProp);
        }
    }

    private static void SkipOnRead(Type type, JsonPropertyInfo jsonProp)
    {
        if (PropertiesNotRead.Contains((type, jsonProp.Name)))
            jsonProp.Set = null;
    }

    private static void OmitWhenNull(Type type, JsonPropertyInfo jsonProp)
    {
        if (PropertiesOmittedWhenNull.Contains((type, jsonProp.Name)))
            jsonProp.ShouldSerialize = static (_, value) => value is not null;
    }

    private static void OmitWhenFalse(Type type, JsonPropertyInfo jsonProp)
    {
        if (PropertiesOmittedWhenFalse.Contains((type, jsonProp.Name)))
            jsonProp.ShouldSerialize = static (_, value) => value is true;
    }

    private void ConfigureReferenceProperty(Type type, JsonPropertyInfo jsonProp)
    {
        if (!ReferenceProperties.TryGetValue((type, jsonProp.Name), out var reference))
            return;

        jsonProp.Name = reference.WireName;
        jsonProp.IsRequired = reference.IsRequired;
        jsonProp.CustomConverter = CreateReferenceConverter(jsonProp.PropertyType);
    }

    private JsonConverter CreateReferenceConverter(Type propertyType)
    {
        if (propertyType == typeof(Account))
            return new AccountReferenceConverter(_context?.Accounts);

        if (propertyType == typeof(IncomeSource))
            return new IncomeSourceReferenceConverter(_context?.IncomeSources);

        if (propertyType == typeof(InvestmentAccount))
            return new InvestmentAccountReferenceConverter(_context?.InvestmentAccounts);

        if (propertyType == typeof(Pot))
            return new PotReferenceConverter(_context?.Pots);

        if (propertyType == typeof(Category))
            return new CategoryReferenceConverter(_context?.Categories);

        if (propertyType == typeof(AssetLine))
            return new AssetLineReferenceConverter(_context?.AssetLines);

        if (propertyType == typeof(Income))
            return new IncomeReferenceConverter(_context?.Incomes);

        throw new InvalidOperationException($"No reference converter registered for type {propertyType}.");
    }
}
