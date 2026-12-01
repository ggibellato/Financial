using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Money;

namespace Financial.Investment.Domain.Rules;

public enum MigratedQuantityBasis
{
    SnapshotDate,
    RetrievedAt
}

public sealed record ConversionBlockers(
    int Sells,
    int OtherTransactions,
    int PurchasesWithTaxWithheld,
    int Credits,
    int CorporateActions,
    int RealisedGains,
    IReadOnlyList<DateOnly> PurchasesWorthLessThanACent)
{
    public bool Any => Parts().Any();

    public string Describe() => string.Join(", ", Parts());

    private IEnumerable<string> Parts()
    {
        if (Sells > 0) yield return Counted(Sells, "sell", "sells");
        if (OtherTransactions > 0) yield return Counted(OtherTransactions, "other transaction", "other transactions");
        if (PurchasesWithTaxWithheld > 0) yield return Counted(PurchasesWithTaxWithheld, "purchase with tax withheld", "purchases with tax withheld");
        if (Credits > 0) yield return Counted(Credits, "credit", "credits");
        if (CorporateActions > 0) yield return Counted(CorporateActions, "corporate action", "corporate actions");
        if (RealisedGains > 0) yield return Counted(RealisedGains, "realised gain", "realised gains");
        foreach (var date in PurchasesWorthLessThanACent)
        {
            yield return $"a purchase worth less than 0.01 on {date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
        }
    }

    private static string Counted(int count, string singular, string plural) => $"{count} {(count == 1 ? singular : plural)}";
}

public sealed record ConvertedBalanceEntry(
    DateOnly Date,
    DateTimeOffset RetrievedAt,
    DateOnly RetrievedOn,
    string Currency,
    decimal UnitPrice,
    decimal UnitsOnDate,
    decimal UnitsOnRetrievedDate,
    decimal ValueAtSnapshotDate,
    decimal? ValueAtRetrievedAt,
    decimal DeductedDeposits,
    decimal Value,
    string SourceReference)
{
    public bool IsFlagged => ValueAtRetrievedAt is not null;
}

public sealed record BalanceHoldingConversionPlan(
    ConversionBlockers Blockers,
    IReadOnlyList<Transaction> Deposits,
    IReadOnlyList<ConvertedBalanceEntry> Entries,
    bool HasUnresolvedFlags);

public static class BalanceHoldingConversion
{
    private const string NumberFormat = "0.############################";

    public static BalanceHoldingConversionPlan Plan(Asset asset, MigratedQuantityBasis? basis, DateOnly today, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(zone);

        var blockers = BlockersOf(asset);
        if (blockers.Any)
        {
            return new BalanceHoldingConversionPlan(blockers, [], [], false);
        }

        var deposits = asset.Transactions.Select(buy => DepositFor(buy, today)).ToList();
        var entries = asset.PriceSnapshots
            .OrderBy(snapshot => snapshot.Date)
            .Select(snapshot => EntryFor(asset, snapshot, deposits, basis, zone))
            .ToList();

        return new BalanceHoldingConversionPlan(blockers, deposits, entries, basis is null && entries.Any(entry => entry.IsFlagged));
    }

    private static ConversionBlockers BlockersOf(Asset asset)
    {
        var buys = asset.Transactions.Where(transaction => transaction.Type == Transaction.TransactionType.Buy).ToList();
        return new ConversionBlockers(
            asset.Transactions.Count(transaction => transaction.Type == Transaction.TransactionType.Sell),
            asset.Transactions.Count(transaction => transaction.Type is not (Transaction.TransactionType.Buy or Transaction.TransactionType.Sell)),
            buys.Count(buy => buy.Withheld > 0m),
            asset.Credits.Count,
            asset.CorporateActions.Count,
            asset.RealisedGains.Count,
            buys.Where(buy => AmountOf(buy) == 0m).Select(buy => DateOnly.FromDateTime(buy.Date)).ToList());
    }

    private static decimal AmountOf(Transaction buy) => MoneyRounding.ToCents(buy.Quantity * buy.UnitPrice);

    private static Transaction DepositFor(Transaction buy, DateOnly today) =>
        Transaction.CreateBalanceFlow(
            buy.Id, buy.Date, Transaction.TransactionType.Deposit, AmountOf(buy),
            buy.Fees < 0.01m ? 0m : MoneyRounding.ToCents(buy.Fees), 0m, null, buy.Currency, buy.FxRateSnapshot, today);

    private static ConvertedBalanceEntry EntryFor(
        Asset asset, AssetPriceSnapshot snapshot, IReadOnlyList<Transaction> deposits, MigratedQuantityBasis? basis, TimeZoneInfo zone)
    {
        var retrievedOn = snapshot.RetrievedAt == default ? snapshot.Date : DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(snapshot.RetrievedAt, zone).DateTime);
        var unitsOnDate = asset.QuantityHeldOn(snapshot.Date);
        var unitsOnRetrievedDate = asset.QuantityHeldOn(retrievedOn);
        var valueAtSnapshotDate = MoneyRounding.ToCents(snapshot.Price * unitsOnDate);
        var isFlagged = retrievedOn > snapshot.Date && unitsOnRetrievedDate != unitsOnDate;
        var deducted = isFlagged ? DepositsBetween(deposits, snapshot.Date, retrievedOn) : 0m;
        decimal? valueAtRetrievedAt = isFlagged
            ? Math.Max(0m, MoneyRounding.ToCents(snapshot.Price * unitsOnRetrievedDate - deducted))
            : null;
        var usesRetrievedAt = isFlagged && basis == MigratedQuantityBasis.RetrievedAt;

        return new ConvertedBalanceEntry(
            snapshot.Date,
            snapshot.RetrievedAt,
            retrievedOn,
            snapshot.Currency,
            snapshot.Price,
            unitsOnDate,
            unitsOnRetrievedDate,
            valueAtSnapshotDate,
            valueAtRetrievedAt,
            deducted,
            usesRetrievedAt ? valueAtRetrievedAt!.Value : valueAtSnapshotDate,
            SourceReference(snapshot.Price, usesRetrievedAt ? unitsOnRetrievedDate : unitsOnDate, usesRetrievedAt ? deducted : null));
    }

    private static decimal DepositsBetween(IEnumerable<Transaction> deposits, DateOnly after, DateOnly onOrBefore) =>
        deposits
            .Where(deposit => DateOnly.FromDateTime(deposit.Date) > after && DateOnly.FromDateTime(deposit.Date) <= onOrBefore)
            .Sum(deposit => deposit.Amount ?? 0m);

    private static string SourceReference(decimal unitPrice, decimal units, decimal? deducted)
    {
        var suffix = deducted is { } amount ? $" − {amount.ToString("0.00", CultureInfo.InvariantCulture)}" : string.Empty;
        return $"migrated: unit value {unitPrice.ToString(NumberFormat, CultureInfo.InvariantCulture)} × {units.ToString(NumberFormat, CultureInfo.InvariantCulture)} units{suffix}";
    }
}
