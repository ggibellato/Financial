using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using FluentAssertions;
using FluentAssertions.Execution;
using Financial.TestUtilities;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class BalanceHoldingConversionTests
{
    private static readonly DateOnly Today = new(2026, 11, 10);
    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

    [Fact]
    public void Plan_BuysOnly_IsConvertible()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m));

        var plan = BalanceHoldingConversion.Plan(asset, null, Today, London);

        using (new AssertionScope())
        {
            plan.Blockers.Any.Should().BeFalse();
            plan.Deposits.Should().ContainSingle();
            plan.HasUnresolvedFlags.Should().BeFalse();
        }
    }

    [Fact]
    public void Plan_Blockers_AreCountedAndDescribedInOrder()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 3m, 100m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 2), Transaction.TransactionType.Sell, 1m, 110m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 3), Transaction.TransactionType.Sell, 1m, 110m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 4), Transaction.TransactionType.Fee, 0m, 0m, 2m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 9, 5), Transaction.TransactionType.Buy, 1m, 100m, 0m, 1m));
        asset.AddCredit(Credit.Create(new DateTime(2026, 9, 6), Credit.CreditType.Dividend, 5m), TestClock.Default);
        asset.RecordCorporateAction(CorporateAction.CreateSplit(new DateTime(2026, 9, 7), 2m));

        var plan = BalanceHoldingConversion.Plan(asset, null, Today, London);

        using (new AssertionScope())
        {
            plan.Blockers.Any.Should().BeTrue();
            plan.Blockers.Describe().Should().Be("2 sells, 1 other transaction, 1 purchase with tax withheld, 1 credit, 1 corporate action");
            plan.Deposits.Should().BeEmpty();
            plan.Entries.Should().BeEmpty();
        }
    }

    [Fact]
    public void Plan_PurchaseWorthLessThanACent_Blocks()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 0.004m, 0m));

        BalanceHoldingConversion.Plan(asset, null, Today, London).Blockers.Describe()
            .Should().Be("a purchase worth less than 0.01 on 01/09/2026");
    }

    [Fact]
    public void Plan_Deposit_KeepsIdDateAndRoundsAmountAndFees()
    {
        var asset = Holding((new DateTime(2026, 9, 1, 14, 5, 0), 3m, 333.335m, 0.004m), (new DateTime(2026, 9, 2), 1m, 10m, 1.235m));
        var buys = asset.Transactions.ToList();

        var plan = BalanceHoldingConversion.Plan(asset, null, Today, London);

        plan.Deposits.Select(d => (d.Id, d.Date, d.Type, d.Amount, d.Fees, d.Quantity, d.UnitPrice, d.Withheld)).Should().Equal(
            (buys[0].Id, new DateTime(2026, 9, 1, 14, 5, 0), Transaction.TransactionType.Deposit, (decimal?)1000.01m, 0m, 0m, 0m, 0m),
            (buys[1].Id, new DateTime(2026, 9, 2), Transaction.TransactionType.Deposit, (decimal?)10m, 1.24m, 0m, 0m, 0m));
    }

    [Fact]
    public void Plan_Entry_IsUnitValueTimesUnitsOnItsDate()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m), (new DateTime(2026, 10, 1), 1m, 1000m, 0m));
        Price(asset, new DateOnly(2026, 9, 15), 1050m, new DateOnly(2026, 9, 15));

        var entry = BalanceHoldingConversion.Plan(asset, null, Today, London).Entries.Single();

        using (new AssertionScope())
        {
            entry.Value.Should().Be(1050m);
            entry.UnitsOnDate.Should().Be(1m);
            entry.IsFlagged.Should().BeFalse();
            entry.SourceReference.Should().Be("migrated: unit value 1050 × 1 units");
        }
    }

    [Fact]
    public void Plan_SnapshotBeforeFirstBuy_IsZero()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m));
        Price(asset, new DateOnly(2026, 8, 1), 990m, new DateOnly(2026, 8, 1));

        var entry = BalanceHoldingConversion.Plan(asset, null, Today, London).Entries.Single();

        entry.Value.Should().Be(0m);
    }

    [Fact]
    public void Plan_RetrievedAfterADeposit_IsFlaggedWithBothValues()
    {
        var plan = BalanceHoldingConversion.Plan(FlaggedHolding(), null, Today, London);

        var entry = plan.Entries.Single();
        using (new AssertionScope())
        {
            entry.IsFlagged.Should().BeTrue();
            entry.RetrievedOn.Should().Be(new DateOnly(2026, 11, 5));
            entry.UnitsOnDate.Should().Be(10m);
            entry.UnitsOnRetrievedDate.Should().Be(11m);
            entry.ValueAtSnapshotDate.Should().Be(10045.45m);
            entry.DeductedDeposits.Should().Be(1000m);
            entry.ValueAtRetrievedAt.Should().Be(10050m);
            entry.Value.Should().Be(10045.45m);
            plan.HasUnresolvedFlags.Should().BeTrue();
        }
    }

    [Fact]
    public void Plan_RetrievedInTheEarlyHoursAfterMidnightLondon_UsesTheLondonDate()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m), (new DateTime(2026, 9, 16), 1m, 1000m, 0m));
        asset.SetPrice(new DateOnly(2026, 9, 15), 1000m, PriceSource.Manual, "BRL", null, new DateTimeOffset(2026, 9, 15, 23, 30, 0, TimeSpan.Zero), Today);

        var entry = BalanceHoldingConversion.Plan(asset, null, Today, London).Entries.Single();

        using (new AssertionScope())
        {
            entry.RetrievedOn.Should().Be(new DateOnly(2026, 9, 16));
            entry.IsFlagged.Should().BeTrue();
        }
    }

    [Fact]
    public void Plan_SnapshotWithNoRetrievedAt_IsNotFlagged()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m), (new DateTime(2026, 9, 16), 1m, 1000m, 0m));
        asset.SetPrice(new DateOnly(2026, 9, 15), 1000m, PriceSource.Manual, "BRL", null, default, Today);

        var entry = BalanceHoldingConversion.Plan(asset, null, Today, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).Entries.Single();

        using (new AssertionScope())
        {
            entry.RetrievedOn.Should().Be(new DateOnly(2026, 9, 15));
            entry.IsFlagged.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(20)]
    public void Plan_RetrievedSameDayOrNoUnitChange_IsNotFlagged(int retrievedDay)
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m), (new DateTime(2026, 10, 1), 1m, 1000m, 0m));
        Price(asset, new DateOnly(2026, 9, 15), 1000m, new DateOnly(2026, 9, retrievedDay));

        var plan = BalanceHoldingConversion.Plan(asset, null, Today, London);

        using (new AssertionScope())
        {
            plan.Entries.Single().IsFlagged.Should().BeFalse();
            plan.HasUnresolvedFlags.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(MigratedQuantityBasis.SnapshotDate, 10045.45, "migrated: unit value 1004.545454 × 10 units")]
    [InlineData(MigratedQuantityBasis.RetrievedAt, 10050, "migrated: unit value 1004.545454 × 11 units − 1000.00")]
    public void Plan_Basis_ChoosesTheValueAndTheReference(MigratedQuantityBasis basis, decimal expectedValue, string expectedReference)
    {
        var plan = BalanceHoldingConversion.Plan(FlaggedHolding(), basis, Today, London);

        using (new AssertionScope())
        {
            plan.Entries.Single().Value.Should().Be(expectedValue);
            plan.Entries.Single().SourceReference.Should().Be(expectedReference);
            plan.HasUnresolvedFlags.Should().BeFalse();
        }
    }

    [Fact]
    public void Plan_LongUnitValue_ReferenceFitsTheNoteLimit()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 1m, 1000m, 0m));
        Price(asset, new DateOnly(2026, 9, 15), 1234.5678901234567890123456789m, new DateOnly(2026, 9, 15));

        var reference = BalanceHoldingConversion.Plan(asset, null, Today, London).Entries.Single().SourceReference;

        using (new AssertionScope())
        {
            reference.Length.Should().BeLessThanOrEqualTo(ValuationRules.MaxNoteLength);
            reference.Should().Be("migrated: unit value 1234.5678901234567890123456789 × 1 units");
        }
    }

    private static Asset FlaggedHolding()
    {
        var asset = Holding((new DateTime(2026, 9, 1), 10m, 1000m, 0m), (new DateTime(2026, 11, 3), 1m, 1000m, 0m));
        Price(asset, new DateOnly(2026, 10, 31), 1004.545454m, new DateOnly(2026, 11, 5));
        return asset;
    }

    private static Asset Holding(params (DateTime Date, decimal Quantity, decimal UnitPrice, decimal Fees)[] buys)
    {
        var asset = Asset.Create("GRAO", "", "BVMF", "GRAO");
        foreach (var (date, quantity, unitPrice, fees) in buys)
        {
            asset.AddTransaction(Transaction.Create(date, Transaction.TransactionType.Buy, quantity, unitPrice, fees));
        }

        return asset;
    }

    private static void Price(Asset asset, DateOnly date, decimal unitPrice, DateOnly retrievedOn) =>
        asset.SetPrice(date, unitPrice, PriceSource.Manual, "BRL", null, new DateTimeOffset(retrievedOn.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), Today);
}
