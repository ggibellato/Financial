using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.TestUtilities;

public static class AssetTestExtensions
{
    public static void RecordTransaction(
        this Asset asset,
        Transaction transaction,
        CostBasisMethod method = CostBasisMethod.AverageCost,
        IReadOnlyList<SpecificLotAllocation>? allocation = null) =>
        asset.RecordTransaction(transaction, TestClock.Default, method, allocation);

    public static bool ReviseTransaction(
        this Asset asset,
        Transaction transaction,
        CostBasisMethod method = CostBasisMethod.AverageCost) =>
        asset.ReviseTransaction(transaction, TestClock.Default, method);

    public static bool RetractTransaction(
        this Asset asset,
        Guid transactionId,
        CostBasisMethod method = CostBasisMethod.AverageCost) =>
        asset.RetractTransaction(transactionId, TestClock.Default, method);

    public static void RecordCorporateAction(
        this Asset asset,
        CorporateAction corporateAction,
        CostBasisMethod method = CostBasisMethod.AverageCost,
        Currency? brokerCurrency = null) =>
        asset.RecordCorporateAction(corporateAction, TestClock.Default, method, brokerCurrency);

    public static bool ReviseCorporateAction(
        this Asset asset,
        CorporateAction corporateAction,
        CostBasisMethod method = CostBasisMethod.AverageCost,
        Currency? brokerCurrency = null) =>
        asset.ReviseCorporateAction(corporateAction, TestClock.Default, method, brokerCurrency);

    public static bool RetractCorporateAction(
        this Asset asset,
        Guid corporateActionId,
        CostBasisMethod method = CostBasisMethod.AverageCost) =>
        asset.RetractCorporateAction(corporateActionId, TestClock.Default, method);

    public static void AddCredit(this Asset asset, Credit credit) =>
        asset.AddCredit(credit, TestClock.Default);

    public static bool UpdateCredit(this Asset asset, Credit credit) =>
        asset.UpdateCredit(credit, TestClock.Default);

    // today = date: fixtures never trip the future-date rule; call the 7-argument SetPrice to test it.
    public static void SetPrice(this Asset asset, DateOnly date, decimal price, bool isManual) =>
        asset.SetPrice(date, price, isManual ? PriceSource.Manual : PriceSource.Unknown, string.Empty, null, TestClock.Default, date);

    public static Asset RegisterAsset(this Investments investments, string brokerName, string portfolioName, string assetName, ValuationMethod valuationMethod)
    {
        var asset = Asset.Create(assetName, string.Empty, "BVMF", assetName);
        asset.SetValuationMethod(valuationMethod);
        investments.GetBroker(brokerName, preferHistoric: false).GetPortfolio(portfolioName).RegisterAsset(asset);
        return asset;
    }
}
