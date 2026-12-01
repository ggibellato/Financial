using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BalanceHoldingValuationAcceptanceTests : ApiEndpointTests
{
    private const string HoldingName = "INCO69";
    private const string BrokerSummaryRoute = $"/api/v1/financial/summary/broker/{BalanceHoldingRequests.Broker}";
    private const string PortfolioSummaryRoute = $"/api/v1/financial/summary/portfolio/{BalanceHoldingRequests.Broker}/{BalanceHoldingRequests.Portfolio}";
    private const string HoldingsRoute = $"{BrokerSummaryRoute}/holdings";
    private const string DashboardRoute = "/api/v1/financial/dashboard?displayCurrency=GBP";
    private const decimal StubRate = 2m;

    private static readonly DateTime November5 = new(2026, 11, 5);
    private static readonly DateOnly Today = new(2026, 11, 10);

    public BalanceHoldingValuationAcceptanceTests()
        : base(exchangeRateProvider: new StubExchangeRateProvider(StubRate), timeProvider: TestClock.At(new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero)))
    {
    }

    private BalanceHoldingRequests Requests => new(Client);

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-01")]
    public async Task DepositAfterEntry_AddsToCurrentValue_AndReportsTheNetFlows()
    {
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 10, 1), 10000m);
        await SavePriceAsync(new DateOnly(2026, 11, 1), 12000m, HoldingName);

        var details = await Requests.AddAsync(HoldingName, "Deposit", November5, 1000m);

        using (new AssertionScope())
        {
            details.MarketValue.Should().Be(13000m);
            details.NetFlowsSinceBalance.Should().Be(1000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-CF-cross-feature-04")]
    public async Task F02Figures_AppearOnTheSummaryAndInTotals()
    {
        var before = await GetAsync<AggregatedSummaryDTO>(BrokerSummaryRoute);
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 10, 1), 1000m, fees: 5m);

        var details = await Requests.AddAsync(HoldingName, "Withdrawal", November5, 3000m, withheld: 75m, balanceBefore: 12000m);
        var after = await GetAsync<AggregatedSummaryDTO>(BrokerSummaryRoute);

        var withdrawal = details.Transactions.Single(t => t.Type == nameof(Transaction.TransactionType.Withdrawal));
        using (new AssertionScope())
        {
            details.TotalBought.Should().Be(1005m);
            details.TotalSold.Should().Be(3000m);
            details.CostOfUnitsHeld.Should().Be(753.75m);
            details.RealisedGainGross.Should().Be(withdrawal.RealisedGain);
            details.RealisedGainGross.Should().Be(2748.75m);
            details.RealisedGainLossSharesOnly.Should().Be(details.RealisedGains.Single().GainLoss);
            details.RealisedGainLossSharesOnly.Should().Be(2673.75m);
            (after.TotalInvested - before.TotalInvested).Should().Be(753.75m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-02")]
    public async Task ReinvestedPayouts_AreUnrealisedGain_NotInvested()
    {
        var details = await OpenHoldingWorthElevenAndAHalfThousandAsync();

        using (new AssertionScope())
        {
            details.CostOfUnitsHeld.Should().Be(10000m);
            details.UnrealisedGain.Should().Be(1500m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-03")]
    public async Task UnrealisedAndResult_FollowValueAndInvested_ResultUnavailableWhenClosed()
    {
        var open = await OpenHoldingWorthElevenAndAHalfThousandAsync();

        var closed = await Requests.AddAsync(HoldingName, "Withdrawal", November5, 11500m, balanceBefore: 11500m);

        using (new AssertionScope())
        {
            open.UnrealisedGain.Should().Be(1500m);
            open.ResultPercent.Should().Be(15m);
            closed.MarketValue.Should().Be(0m);
            closed.CostOfUnitsHeld.Should().Be(0m);
            closed.UnrealisedGain.Should().Be(0m);
            closed.ResultPercent.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-04")]
    public async Task Xirr_UsesDepositsWithdrawalsNetOfIrAndValue_AndEqualsXirrWithCredits()
    {
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2025, 11, 10), 10000m);
        await Requests.AddAsync(HoldingName, "Withdrawal", new DateTime(2026, 5, 10), 1100m, withheld: 100m, balanceBefore: 11000m);
        await SavePriceAsync(Today, 9900m, HoldingName);

        var details = await Requests.GetDetailsAsync(HoldingName);

        using (new AssertionScope())
        {
            details.PriceOnlyReturn.Should().BeApproximately(0.094665m, 0.000001m);
            details.TotalReturn.Should().Be(details.PriceOnlyReturn);
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-05")]
    public async Task UnitFields_AreNullForABalanceHolding_InDetailsAndHoldings()
    {
        var details = await OpenHoldingWorthElevenAndAHalfThousandAsync();

        var portfolioRow = (await GetAsync<List<PortfolioAssetSummaryItemDTO>>($"{PortfolioSummaryRoute}/assets")).Single(item => item.AssetName == HoldingName);
        var brokerRow = HoldingRow(await GetAsync<BrokerHoldingsDTO>(HoldingsRoute)).Asset;

        using (new AssertionScope())
        {
            details.Quantity.Should().BeNull();
            details.AveragePrice.Should().BeNull();
            portfolioRow.CurrentQuantity.Should().BeNull();
            portfolioRow.AveragePrice.Should().BeNull();
            portfolioRow.TotalInvested.Should().Be(10000m);
            brokerRow.CurrentQuantity.Should().BeNull();
            brokerRow.AveragePrice.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-06")]
    public async Task DepositsWithoutBalance_AreUnavailable_AndLeftOutOfValueTotals()
    {
        var before = await GetAsync<AggregatedSummaryDTO>(BrokerSummaryRoute);
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 10, 1), 10000m);

        var details = await Requests.GetDetailsAsync(HoldingName);
        var after = await GetAsync<AggregatedSummaryDTO>(BrokerSummaryRoute);

        using (new AssertionScope())
        {
            details.MarketValue.Should().BeNull();
            details.MarketStatus.Should().Be(MarketStatus.Unavailable);
            after.UnvaluedHoldingCount.Should().Be(before.UnvaluedHoldingCount + 1);
            after.MarketValue.Should().Be(before.MarketValue);
            after.TotalInvested.Should().Be(before.TotalInvested + 10000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-07")]
    public async Task MonthStart_IsBalanceOnTheFirst_ExcludingADepositOnTheSecond()
    {
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 10, 1), 10000m);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 11, 2), 1000m);
        await SavePriceAsync(new DateOnly(2026, 11, 3), 12000m, HoldingName);

        var row = HoldingRow(await GetAsync<BrokerHoldingsDTO>(HoldingsRoute));

        row.ThisMonthStart.Value.Should().Be(11000m);
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-08")]
    [Trait("AC", "P69-CF-cross-feature-06")]
    public async Task Totals_IncludeBalanceHoldings_InPortfolioBrokerDashboardAndHoldings()
    {
        await SavePriceAsync(Today, 100m);
        var before = await TotalsAsync();

        await OpenHoldingWorthElevenAndAHalfThousandAsync();
        var after = await TotalsAsync();

        using (new AssertionScope())
        {
            (after.Portfolio.MarketValue - before.Portfolio.MarketValue).Should().Be(11500m);
            (after.Portfolio.TotalInvested - before.Portfolio.TotalInvested).Should().Be(10000m);
            (after.Broker.MarketValue - before.Broker.MarketValue).Should().Be(11500m);
            (after.Broker.TotalInvested - before.Broker.TotalInvested).Should().Be(10000m);
            (after.Dashboard.MarketValue - before.Dashboard.MarketValue).Should().Be(11500m);
            (after.Dashboard.Invested - before.Dashboard.Invested).Should().Be(10000m);
            (after.Dashboard.UnrealisedGainLoss - before.Dashboard.UnrealisedGainLoss).Should().Be(1500m);
            (after.Dashboard.ConvertedMarketValue - before.Dashboard.ConvertedMarketValue).Should().Be(11500m * StubRate);
            (after.Holdings.Total.MarketValue - before.Holdings.Total.MarketValue).Should().Be(11500m);
            (after.Holdings.Total.Invested - before.Holdings.Total.Invested).Should().Be(10000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-09")]
    [Trait("AC", "P69-CF-cross-feature-06")]
    public async Task ArcaBucket_CountsTheBalanceHoldingsCurrentValue()
    {
        var update = await Client.PutAsJsonAsync(
            $"/api/v1/financial/portfolios/{BalanceHoldingRequests.Broker}/{BalanceHoldingRequests.Portfolio}",
            new PortfolioUpdateDTO { Name = BalanceHoldingRequests.Portfolio, ArcaBucket = nameof(ArcaBucket.Pension) });
        update.EnsureSuccessStatusCode();
        await SavePriceAsync(Today, 100m);
        var before = PensionBucket(await GetAsync<BrokerHoldingsDTO>(HoldingsRoute));

        await OpenHoldingWorthElevenAndAHalfThousandAsync();
        var after = PensionBucket(await GetAsync<BrokerHoldingsDTO>(HoldingsRoute));

        using (new AssertionScope())
        {
            (after.MarketValue - before.MarketValue).Should().Be(11500m);
            (after.Invested - before.Invested).Should().Be(10000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-CF-cross-feature-05")]
    public async Task BalanceOnADate_DrivesValueMonthStartAndStatus()
    {
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 9, 1), 10000m);
        await SavePriceAsync(new DateOnly(2026, 10, 5), 12000m, HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 10, 20), 1000m);

        var details = await Requests.GetDetailsAsync(HoldingName);
        var row = HoldingRow(await GetAsync<BrokerHoldingsDTO>(HoldingsRoute));

        using (new AssertionScope())
        {
            details.MarketValue.Should().Be(13000m);
            details.MarketStatus.Should().Be(MarketStatus.Stale);
            row.LastMonthStart.Value.Should().Be(12000m);
            row.Asset.MarketStatus.Should().Be(MarketStatus.Stale);
        }
    }

    private async Task<AssetDetailsDTO> OpenHoldingWorthElevenAndAHalfThousandAsync()
    {
        await Requests.CreateHoldingAsync(HoldingName);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 9, 1), 6000m);
        await Requests.AddAsync(HoldingName, "Deposit", new DateTime(2026, 10, 1), 4000m);
        await SavePriceAsync(new DateOnly(2026, 11, 1), 11500m, HoldingName);
        return await Requests.GetDetailsAsync(HoldingName);
    }

    private async Task<(AggregatedSummaryDTO Portfolio, AggregatedSummaryDTO Broker, PortfolioDashboardDTO Dashboard, BrokerHoldingsDTO Holdings)> TotalsAsync() =>
        (await GetAsync<AggregatedSummaryDTO>(PortfolioSummaryRoute),
            await GetAsync<AggregatedSummaryDTO>(BrokerSummaryRoute),
            await GetAsync<PortfolioDashboardDTO>(DashboardRoute),
            await GetAsync<BrokerHoldingsDTO>(HoldingsRoute));

    private async Task<T> GetAsync<T>(string route) => (await Client.GetFromJsonAsync<T>(route))!;

    private static HoldingRowDTO HoldingRow(BrokerHoldingsDTO holdings) =>
        holdings.Groups.SelectMany(group => group.Holdings).Single(row => row.Asset.AssetName == HoldingName);

    private static HoldingsTotalsDTO PensionBucket(BrokerHoldingsDTO holdings) =>
        holdings.Arca!.Buckets.Single(bucket => bucket.Bucket == ArcaBucket.Pension).Totals;
}
