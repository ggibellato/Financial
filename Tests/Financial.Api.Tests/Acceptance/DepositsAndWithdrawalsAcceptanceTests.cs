using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class DepositsAndWithdrawalsAcceptanceTests : ApiEndpointTests
{
    private const string AssetsRoute = "/api/v1/financial/assets";
    private const string TransactionsRoute = "/api/v1/financial/transactions";
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string HoldingName = "GRAO69";
    private const string QuantityHoldingName = "SHARE69";

    private static readonly DateTime November1 = new(2026, 11, 1);
    private static readonly DateTime November3 = new(2026, 11, 3);
    private static readonly DateTime November5 = new(2026, 11, 5);

    public DepositsAndWithdrawalsAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 11, 10, 12, 0, 0, TimeSpan.Zero)))
    {
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-03")]
    public async Task Deposit_WithFees_RaisesInvestedByAmountPlusFees()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 1000m, fees: 5m);

        var details = await AddAsync("Withdrawal", November5, 1100m, balanceBefore: 1100m);

        using (new AssertionScope())
        {
            details.TotalBought.Should().Be(1005m);
            WithdrawalOf(details).RealisedGain.Should().Be(95m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-04")]
    public async Task Withdrawal_ProportionalCost_RemovesTwentyFiveHundredAndRealisesFiveHundred()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 10000m);

        var details = await AddAsync("Withdrawal", November5, 3000m, balanceBefore: 12000m);

        using (new AssertionScope())
        {
            details.RealisedGains.Single().CostBasis.Should().Be(2500m);
            WithdrawalOf(details).RealisedGain.Should().Be(500m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-05")]
    public async Task Withdrawal_WithIrWithheld_ShowsGrossAndNetGain()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 10000m);

        var details = await AddAsync("Withdrawal", November5, 3000m, withheld: 75m, balanceBefore: 12000m);

        var withdrawal = WithdrawalOf(details);
        using (new AssertionScope())
        {
            withdrawal.Amount.Should().Be(3000m);
            withdrawal.BalanceBefore.Should().Be(12000m);
            withdrawal.RealisedGain.Should().Be(500m);
            details.RealisedGains.Single(r => r.TransactionId == withdrawal.Id).GainLoss.Should().Be(425m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-06")]
    public async Task FullWithdrawal_ClosesThePosition_AndADepositReopensIt()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 1000m);

        var closed = await AddAsync("Withdrawal", November3, 1200m, balanceBefore: 1200m);
        var reopened = await AddAsync("Deposit", November5, 500m);

        using (new AssertionScope())
        {
            closed.PositionType.Should().Be(PositionType.Flat);
            reopened.PositionType.Should().Be(PositionType.Long);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-07")]
    public async Task Withdrawal_WritesNoBalanceEntry_AndTheNextDayBalanceIsBeforeMinusAmount()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await SaveBalanceAsync(new DateOnly(2026, 11, 1), 12000m);
        await AddAsync("Deposit", new DateTime(2026, 10, 1), 10000m);

        var details = await AddAsync("Withdrawal", November5, 3000m, balanceBefore: 12000m);

        using (new AssertionScope())
        {
            details.PriceSnapshots.Should().ContainSingle();
            details.MarketValue.Should().Be(9000m);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-11")]
    public async Task BackdatedWithdrawal_RecalculatesLaterWithdrawalsInDateOrder()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 10000m);
        await AddAsync("Withdrawal", November5, 5000m, balanceBefore: 10000m);

        var details = await AddAsync("Withdrawal", November3, 2000m, balanceBefore: 10000m);

        var active = details.RealisedGains.Where(r => r.Status == RealisedGainStatus.Active).OrderBy(r => r.Date).ToList();
        using (new AssertionScope())
        {
            active.Select(r => r.CostBasis).Should().Equal(2000m, 4000m);
            details.RealisedGains.Should().Contain(r => r.Status == RealisedGainStatus.Superseded);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-12")]
    public async Task SameDateDepositAndWithdrawal_AppliesTheDepositFirst()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 1000m);
        await AddAsync("Withdrawal", November5, 500m, balanceBefore: 2000m);

        var details = await AddAsync("Deposit", November5, 1000m);

        details.RealisedGains.Single(r => r.Status == RealisedGainStatus.Active).CostBasis.Should().Be(500m);
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-13")]
    public async Task DeletingTheOnlyEarlierDeposit_IsRejectedNamingTheWithdrawalDate_AndSavesNothing()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        var deposit = (await AddAsync("Deposit", November1, 1000m)).Transactions.Single();
        await AddAsync("Withdrawal", November5, 100m, balanceBefore: 1000m);

        var response = await Client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, TransactionsRoute)
        {
            Content = JsonContent.Create(new TransactionDeleteDTO { BrokerName = Broker, PortfolioName = Portfolio, AssetName = HoldingName, Id = deposit.Id })
        });

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await response.Content.ReadAsStringAsync()).Should().Contain("The withdrawal on 05/11/2026 would have no deposit before it.");
            (await GetDetailsAsync(HoldingName)).Transactions.Should().HaveCount(2);
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-14")]
    public async Task BuySellAndCredit_OnBalanceHolding_AreRejected_AndSaveNothing()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);

        var buy = await PostTransactionAsync(HoldingName, "Buy", November1, quantity: 1m, unitPrice: 10m);
        var sell = await PostTransactionAsync(HoldingName, "Sell", November1, quantity: 1m, unitPrice: 10m);
        var credit = await Client.PostAsJsonAsync("/api/v1/financial/credits", new CreditCreateDTO
        {
            BrokerName = Broker, PortfolioName = Portfolio, AssetName = HoldingName, Date = November1, Type = "Dividend", Value = 10m
        });

        var details = await GetDetailsAsync(HoldingName);
        using (new AssertionScope())
        {
            buy.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await buy.Content.ReadAsStringAsync()).Should().Contain(Asset.TrackedByBalanceMessage);
            sell.StatusCode.Should().Be(HttpStatusCode.Conflict);
            credit.StatusCode.Should().Be(HttpStatusCode.Conflict);
            details.Transactions.Should().BeEmpty();
            details.Credits.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-18")]
    public async Task Withdrawal_AppearsInRealisedGains_Unclassified()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 10000m);

        var details = await AddAsync("Withdrawal", November5, 3000m, balanceBefore: 12000m);

        var record = details.RealisedGains.Single();
        using (new AssertionScope())
        {
            record.Method.Should().Be(CostBasisMethod.ProportionalCost);
            record.CostBasis.Should().Be(2500m);
            record.QuantitySold.Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P69-CF-cross-feature-01")]
    public async Task BalanceHolding_AcceptsDepositsAndRejectsBuys_QuantityHoldingRejectsDeposits()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await CreateHoldingAsync(QuantityHoldingName, ValuationMethod.MarketPrice);

        var deposit = await PostTransactionAsync(HoldingName, "Deposit", November1, amount: 1000m);
        var buy = await PostTransactionAsync(HoldingName, "Buy", November1, quantity: 1m, unitPrice: 10m);
        var depositOnShares = await PostTransactionAsync(QuantityHoldingName, "Deposit", November1, amount: 1000m);

        using (new AssertionScope())
        {
            deposit.StatusCode.Should().Be(HttpStatusCode.OK);
            buy.StatusCode.Should().Be(HttpStatusCode.Conflict);
            depositOnShares.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await depositOnShares.Content.ReadAsStringAsync()).Should().Contain(Asset.TrackedByQuantityMessage);
        }
    }

    [Theory]
    [InlineData(0, null, "Enter an amount greater than 0.")]
    [InlineData(100.005, null, "Amounts can have up to 2 decimals.")]
    [InlineData(500, 400, "Balance before withdrawal must be at least the amount withdrawn.")]
    public async Task Withdrawal_InvalidAmounts_AreRejectedWithTheirMessage(double amount, int? balanceBefore, string message)
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 1000m);

        var response = await PostTransactionAsync(HoldingName, "Withdrawal", November5, amount: (decimal)amount, balanceBefore: balanceBefore);

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain(message);
        }
    }

    [Fact]
    public async Task Deposit_WithUnits_IsRejected()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);

        var response = await PostTransactionAsync(HoldingName, "Deposit", November1, quantity: 5m, unitPrice: 10m, amount: 1000m);

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await GetDetailsAsync(HoldingName)).Transactions.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Deposit_DatedTomorrow_IsRejected()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);

        var response = await PostTransactionAsync(HoldingName, "Deposit", new DateTime(2026, 11, 11), amount: 100m);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BalanceHolding_CurrentValueIsEntryPlusDepositsSince()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", new DateTime(2026, 10, 1), 10000m);
        await SaveBalanceAsync(new DateOnly(2026, 11, 1), 12000m);

        var details = await AddAsync("Deposit", November5, 1000m);

        details.MarketValue.Should().Be(13000m);
    }

    [Fact]
    public async Task BalanceHistory_NetFlowsSincePrevious_CountsRealFlows()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", new DateTime(2026, 10, 1), 10000m);
        await SaveBalanceAsync(new DateOnly(2026, 10, 15), 10200m);
        await AddAsync("Deposit", new DateTime(2026, 10, 20), 2000m);
        await AddAsync("Withdrawal", new DateTime(2026, 10, 25), 500m, balanceBefore: 12300m);
        await SaveBalanceAsync(new DateOnly(2026, 11, 1), 11900m);

        var latest = (await GetDetailsAsync(HoldingName)).PriceSnapshots.Single(p => p.Date == new DateOnly(2026, 11, 1));

        latest.NetFlowsSincePrevious.Should().Be(1500m);
    }

    [Fact]
    public async Task BrokerHoldings_ListABalanceHoldingWithMoneyInvested()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 1000m);

        var holdings = await Client.GetFromJsonAsync<BrokerHoldingsDTO>($"/api/v1/financial/summary/broker/{Broker}/holdings");

        holdings!.Groups.SelectMany(g => g.Holdings).Should().Contain(h => h.Asset.AssetName == HoldingName);
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-08")]
    [Trait("AC", "P69-CF-cross-feature-03")]
    public async Task Preview_PrefillsTheBalanceOnTheDate_AndNamesTheEntryDate()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", new DateTime(2026, 10, 1), 10000m);
        await SaveBalanceAsync(new DateOnly(2026, 11, 1), 12000m);
        await AddAsync("Deposit", November3, 1000m);

        var preview = await PreviewAsync(November5, amount: null, balanceBefore: null);

        using (new AssertionScope())
        {
            preview.BalanceOnDate.Should().Be(13000m);
            preview.BalanceEntryDate.Should().Be(new DateOnly(2026, 11, 1));
            preview.CostRemoved.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-09")]
    public async Task Preview_NoEntryBeforeTheDate_ReturnsNoBalance()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 10000m);
        await SaveBalanceAsync(new DateOnly(2026, 11, 8), 12000m);

        var preview = await PreviewAsync(November5, amount: 3000m, balanceBefore: null);

        using (new AssertionScope())
        {
            preview.BalanceOnDate.Should().BeNull();
            preview.BalanceEntryDate.Should().BeNull();
            preview.RealisedGain.Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-10")]
    public async Task Preview_ReturnsCostRemovedAndGrossAndNetGain_AndSavesNothing()
    {
        await CreateHoldingAsync(HoldingName, ValuationMethod.ProviderValue);
        await AddAsync("Deposit", November1, 10000m);

        var preview = await PreviewAsync(November5, amount: 3000m, balanceBefore: 12000m, withheld: 75m);

        using (new AssertionScope())
        {
            preview.CostRemoved.Should().Be(2500m);
            preview.RealisedGain.Should().Be(500m);
            preview.RealisedGainNet.Should().Be(425m);
            (await GetDetailsAsync(HoldingName)).Transactions.Should().ContainSingle();
        }
    }

    [Fact]
    public async Task Preview_QuantityHolding_Returns409()
    {
        await CreateHoldingAsync(QuantityHoldingName, ValuationMethod.MarketPrice);

        var response = await PostPreviewAsync(QuantityHoldingName, November5, 3000m, 12000m);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Preview_UnknownHolding_Returns400()
    {
        var response = await PostPreviewAsync("NOPE69", November5, 3000m, 12000m);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private async Task<WithdrawalPreviewDTO> PreviewAsync(DateTime date, decimal? amount, decimal? balanceBefore, decimal? withheld = null)
    {
        var response = await PostPreviewAsync(HoldingName, date, amount, balanceBefore, withheld);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<WithdrawalPreviewDTO>())!;
    }

    private Task<HttpResponseMessage> PostPreviewAsync(string assetName, DateTime date, decimal? amount, decimal? balanceBefore, decimal? withheld = null) =>
        Client.PostAsJsonAsync($"{TransactionsRoute}/withdrawal-preview", new WithdrawalPreviewRequestDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = assetName,
            Date = date,
            Amount = amount,
            Withheld = withheld,
            BalanceBefore = balanceBefore
        });

    private static TransactionDTO WithdrawalOf(AssetDetailsDTO details) =>
        details.Transactions.Single(t => t.Type == nameof(Transaction.TransactionType.Withdrawal));

    private async Task CreateHoldingAsync(string name, ValuationMethod method)
    {
        var response = await Client.PostAsJsonAsync(AssetsRoute, new AssetAdminCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            Name = name,
            Exchange = "BVMF",
            Ticker = name,
            Country = CountryCode.BR,
            Class = GlobalAssetClass.Pension,
            ValuationMethod = method
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<AssetDetailsDTO> AddAsync(string type, DateTime date, decimal amount, decimal fees = 0m, decimal withheld = 0m, decimal? balanceBefore = null)
    {
        var response = await PostTransactionAsync(HoldingName, type, date, amount: amount, fees: fees, withheld: withheld, balanceBefore: balanceBefore);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AssetDetailsDTO>())!;
    }

    private Task<HttpResponseMessage> PostTransactionAsync(
        string assetName, string type, DateTime date, decimal quantity = 0m, decimal unitPrice = 0m, decimal? amount = null,
        decimal fees = 0m, decimal withheld = 0m, decimal? balanceBefore = null) =>
        Client.PostAsJsonAsync(TransactionsRoute, new TransactionCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = assetName,
            Date = date,
            Type = type,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Fees = fees,
            Withheld = withheld,
            Amount = amount,
            BalanceBefore = balanceBefore
        });

    private async Task SaveBalanceAsync(DateOnly date, decimal balance)
    {
        var response = await Client.PutAsJsonAsync("/api/v1/financial/prices", new SetAssetPriceDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = HoldingName,
            Date = date,
            Price = balance
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<AssetDetailsDTO> GetDetailsAsync(string name) =>
        (await Client.GetFromJsonAsync<AssetDetailsDTO>($"{AssetsRoute}/{Broker}/{Portfolio}/{name}"))!;
}
