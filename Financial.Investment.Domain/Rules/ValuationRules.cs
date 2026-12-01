using System;
using System.Linq;
using Financial.Investment.Domain.Entities;

namespace Financial.Investment.Domain.Rules;

public abstract class ValuationRules
{
    public const int BalanceStaleAfterDays = 35;
    public const int MaxNoteLength = 100;
    public const string BalanceDecimalsMessage = "Enter a balance with up to 2 decimals.";
    public static readonly string NoteTooLongMessage = $"Keep the note to {MaxNoteLength} characters or fewer.";

    public static readonly ValuationRules PerUnit = new PerUnitRules();
    public static readonly ValuationRules PositionTotal = new PositionTotalRules();

    public static ValuationRules For(ValuationMethod method) =>
        method is ValuationMethod.ProviderValue or ValuationMethod.Manual ? PositionTotal : PerUnit;

    public abstract bool ForBalanceHoldings { get; }

    public abstract bool AllowsZeroPrice { get; }

    public abstract bool FetchesAutomatically { get; }

    public abstract PriceSource ManualEntrySource { get; }

    public abstract decimal ValueOn(Asset asset, AssetPriceSnapshot price, DateOnly date, Guid? excludingTransactionId = null);

    public abstract decimal ValueNow(Asset asset, AssetPriceSnapshot price);

    public abstract bool IsClosed(Asset asset);

    public abstract decimal? NetFlowsAfter(Asset asset, AssetPriceSnapshot price);

    public abstract MarketStatus StatusOn(DateOnly asOfDate, DateOnly valuationDate);

    public abstract decimal ValueOfPortion(decimal shares, decimal quantityHeld, AssetPriceSnapshot price);

    public virtual void ValidateManualEntry(decimal price, string? note)
    {
    }

    private sealed class PerUnitRules : ValuationRules
    {
        public override bool ForBalanceHoldings => false;

        public override bool AllowsZeroPrice => false;

        public override bool FetchesAutomatically => true;

        public override PriceSource ManualEntrySource => PriceSource.Manual;

        public override decimal ValueOn(Asset asset, AssetPriceSnapshot price, DateOnly date, Guid? excludingTransactionId = null) =>
            QuantityInPriceBasis(asset, date, price.Date) * price.Price;

        public override decimal ValueNow(Asset asset, AssetPriceSnapshot price) => asset.Quantity * price.Price;

        public override bool IsClosed(Asset asset) => asset.PositionType == PositionType.Flat;

        public override decimal? NetFlowsAfter(Asset asset, AssetPriceSnapshot price) => null;

        public override MarketStatus StatusOn(DateOnly asOfDate, DateOnly valuationDate) =>
            MarketStatusCalculator.For(asOfDate, valuationDate);

        public override decimal ValueOfPortion(decimal shares, decimal quantityHeld, AssetPriceSnapshot price) => shares * price.Price;


        private static decimal QuantityInPriceBasis(Asset asset, DateOnly date, DateOnly priceDate) =>
            asset.QuantityHeldOn(date) * SplitFactorBetween(asset, date, priceDate) / SplitFactorBetween(asset, priceDate, date);

        private static decimal SplitFactorBetween(Asset asset, DateOnly after, DateOnly upTo) =>
            asset.CorporateActions
                .Where(action => action.Type == CorporateAction.CorporateActionType.Split
                    && DateOnly.FromDateTime(action.EffectiveDate) > after
                    && DateOnly.FromDateTime(action.EffectiveDate) <= upTo)
                .Aggregate(1m, (factor, split) => factor * CorporateActionReplay.RequireRatioFactor(split));
    }

    private sealed class PositionTotalRules : ValuationRules
    {
        public override bool ForBalanceHoldings => true;

        public override bool AllowsZeroPrice => true;

        public override bool FetchesAutomatically => false;

        public override PriceSource ManualEntrySource => PriceSource.ProviderValuation;

        public override decimal ValueOn(Asset asset, AssetPriceSnapshot price, DateOnly date, Guid? excludingTransactionId = null) =>
            price.Price + BalanceFlowCalculator.NetBetween(asset.BalanceFlowsExcept(excludingTransactionId), price.Date, date);

        public override decimal ValueNow(Asset asset, AssetPriceSnapshot price) =>
            IsClosed(asset) ? 0m : ValueOn(asset, price, DateOnly.MaxValue);

        public override decimal? NetFlowsAfter(Asset asset, AssetPriceSnapshot price) =>
            IsClosed(asset) ? null : BalanceFlowCalculator.NetBetween(asset.BalanceFlows, price.Date, DateOnly.MaxValue);

        public override bool IsClosed(Asset asset) => asset.Transactions.Count > 0 && asset.PositionType == PositionType.Flat;

        public override MarketStatus StatusOn(DateOnly asOfDate, DateOnly valuationDate) =>
            valuationDate.DayNumber - asOfDate.DayNumber > BalanceStaleAfterDays ? MarketStatus.Stale : MarketStatus.Current;

        public override decimal ValueOfPortion(decimal shares, decimal quantityHeld, AssetPriceSnapshot price) =>
            price.Price * (shares / quantityHeld);

        public override void ValidateManualEntry(decimal price, string? note)
        {
            if (decimal.Round(price, 2) != price)
            {
                throw new ArgumentException(BalanceDecimalsMessage);
            }

            if (note?.Length > MaxNoteLength)
            {
                throw new ArgumentException(NoteTooLongMessage);
            }
        }
    }
}
