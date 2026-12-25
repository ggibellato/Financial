using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Mvc;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class FundPurchasesByAmountAcceptanceTests : ApiEndpointTests
{
    private const string AssetsRoute = "/api/v1/financial/assets";
    private const string TransactionsRoute = "/api/v1/financial/transactions";
    private const string RecalculateRoute = "/api/v1/financial/transactions/recalculate-quotas";
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string FundName = "GUEP69";
    private const string MaskedCnpj = "11.222.333/0001-81";
    private static readonly DateOnly BuyDate = new(2026, 9, 15);
    private static readonly DateOnly ManualPriceWithQuota = new(2026, 10, 30);
    private static readonly DateOnly ManualPriceWithoutQuota = new(2026, 10, 25);

    private readonly FakeCvmServer _cvm;

    public enum RecordAfterTheBuy { None, Sell, Credit }

    public FundPurchasesByAmountAcceptanceTests()
        : this(new FakeCvmServer())
    {
    }

    private FundPurchasesByAmountAcceptanceTests(FakeCvmServer cvm)
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero)), cvmHandler: cvm.Handler)
    {
        _cvm = cvm;
        _cvm.Serve("inf_diario_fi_202609.zip", CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-09-15", "2.5")));
        _cvm.Serve("inf_diario_fi_202610.zip", CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "2.75")));
        _cvm.Serve("inf_diario_fi_202611.zip", CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "3")));
    }

    [Theory]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-07")]
    [InlineData(RecordAfterTheBuy.None, true)]
    [InlineData(RecordAfterTheBuy.Sell, false)]
    [InlineData(RecordAfterTheBuy.Credit, false)]
    public async Task Recalculation_IsOfferedOnlyForCvmFundsWithOnlyBuys(RecordAfterTheBuy record, bool expected)
    {
        await CreateFundWithABuyAsync();
        await AddRecordAsync(record);

        var details = await GetDetailsAsync();

        details.CanRecalculateQuotas.Should().Be(expected);
    }

    [Fact]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-09")]
    public async Task Recalculation_KeepsInvestedAndFeesAndDerivesTheQuotas()
    {
        var buyId = await CreateFundWithABuyAsync();

        var response = await Client.PostAsJsonAsync(RecalculateRoute, Request(buyId, BuyDate, replaceManualPrices: false));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var buy = (await GetDetailsAsync()).Transactions.Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            buy.Id.Should().Be(buyId);
            buy.Date.Should().Be(new DateTime(2026, 9, 15));
            buy.Quantity.Should().Be(80m);
            buy.UnitPrice.Should().Be(2.5m);
            buy.Fees.Should().Be(5m);
        }
    }

    [Theory]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-12")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Recalculation_ReplaceOption_ReplacesOrDeletesManualPrices(bool replaceManualPrices)
    {
        var buyId = await CreateFundWithABuyAsync();
        await SavePriceAsync(ManualPriceWithoutQuota, 9m, FundName);
        await SavePriceAsync(ManualPriceWithQuota, 9m, FundName);

        var response = await Client.PostAsJsonAsync(RecalculateRoute, Request(buyId, BuyDate, replaceManualPrices));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var snapshots = (await GetDetailsAsync()).PriceSnapshots.OrderBy(s => s.Date).Select(s => (s.Date, s.Price, s.Source));
        var monthStart = (await GetHoldingAsync()).ThisMonthStart;
        using (new AssertionScope())
        {
            if (replaceManualPrices)
            {
                snapshots.Should().Equal((ManualPriceWithQuota, 2.75m, PriceSource.Cvm));
                monthStart.UnitPrice.Should().Be(2.75m);
            }
            else
            {
                snapshots.Should().Equal((ManualPriceWithoutQuota, 9m, PriceSource.Manual), (ManualPriceWithQuota, 9m, PriceSource.Manual));
                monthStart.UnitPrice.Should().Be(9m);
            }

            monthStart.PriceDate.Should().Be(ManualPriceWithQuota);
        }
    }

    [Fact]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-13")]
    public async Task Recalculation_RowWithoutQuota_Is400()
    {
        var buyId = await CreateFundWithABuyAsync();

        var response = await Client.PostAsJsonAsync(RecalculateRoute, Request(buyId, new DateOnly(2026, 9, 25), replaceManualPrices: false));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "1 purchase has no CVM quota. Fix its date or enter it manually.");
        (await GetDetailsAsync()).Transactions.Should().ContainSingle().Which.Quantity.Should().Be(100m);
    }

    [Theory]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-15")]
    [InlineData(RecordAfterTheBuy.Sell)]
    [InlineData(RecordAfterTheBuy.Credit)]
    public async Task Recalculation_SaleAddedAfterTheDialogOpened_Is409AndChangesNothing(RecordAfterTheBuy record)
    {
        var buyId = await CreateFundWithABuyAsync();
        await AddRecordAsync(record);

        var response = await Client.PostAsJsonAsync(RecalculateRoute, Request(buyId, BuyDate, replaceManualPrices: false));

        await ShouldBeProblemAsync(response, HttpStatusCode.Conflict, Asset.HasSalesOrIncomeMessage);
        (await GetDetailsAsync()).Transactions.Should().Contain(t => t.Id == buyId).Which.Quantity.Should().Be(100m);
    }

    [Fact]
    public async Task Recalculation_CvmUnreachable_Is503WithTheProblemCode()
    {
        var buyId = await CreateFundWithABuyAsync();
        _cvm.IsDown = true;

        var response = await Client.PostAsJsonAsync(RecalculateRoute, Request(buyId, BuyDate, replaceManualPrices: false));

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            problem!.Detail.Should().Be("The price source could not provide a price.");
            problem.Extensions["code"]!.ToString().Should().Be("priceSourceUnavailable");
        }
    }

    [Fact]
    [Trait("AC", "P69-CF-cross-feature-10")]
    public async Task Recalculation_CurrentValueEqualsTotalQuotasTimesLatestQuota()
    {
        var buyId = await CreateFundWithABuyAsync();
        (await Client.PostAsJsonAsync(RecalculateRoute, Request(buyId, BuyDate, replaceManualPrices: false))).StatusCode.Should().Be(HttpStatusCode.OK);

        await Client.GetFromJsonAsync<AssetPriceDTO>(
            $"/api/v1/financial/prices/current?ticker={FundName}&brokerName={Broker}&portfolioName={Portfolio}&assetName={FundName}");

        (await GetDetailsAsync()).MarketValue.Should().Be(240m);
    }

    private static FundQuotaRecalculationDTO Request(Guid buyId, DateOnly quotaDate, bool replaceManualPrices) => new()
    {
        BrokerName = Broker,
        PortfolioName = Portfolio,
        AssetName = FundName,
        Purchases = [new FundQuotaPurchaseDTO { TransactionId = buyId, QuotaDate = quotaDate }],
        ReplaceManualPrices = replaceManualPrices
    };

    private async Task<Guid> CreateFundWithABuyAsync()
    {
        await PostAsync(AssetsRoute, new AssetAdminCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            Name = FundName,
            Exchange = "BVMF",
            Ticker = FundName,
            Country = CountryCode.BR,
            Class = GlobalAssetClass.Fund,
            Cnpj = "11222333000181"
        });
        await PostAsync(TransactionsRoute, TransactionOf(Transaction.TransactionType.Buy, 100m, fees: 5m));
        return (await GetDetailsAsync()).Transactions.Single().Id;
    }

    private Task AddRecordAsync(RecordAfterTheBuy record) => record switch
    {
        RecordAfterTheBuy.None => Task.CompletedTask,
        RecordAfterTheBuy.Sell => PostAsync(TransactionsRoute, TransactionOf(Transaction.TransactionType.Sell, 10m, fees: 0m)),
        RecordAfterTheBuy.Credit => PostAsync("/api/v1/financial/credits", new CreditCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = FundName,
            Date = new DateTime(2026, 10, 1),
            Type = nameof(Credit.CreditType.Dividend),
            Value = 10m,
            Withheld = 0m
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(record))
    };

    private static TransactionCreateDTO TransactionOf(Transaction.TransactionType type, decimal quantity, decimal fees) => new()
    {
        BrokerName = Broker,
        PortfolioName = Portfolio,
        AssetName = FundName,
        Date = new DateTime(2026, 9, 15),
        Type = type.ToString(),
        Quantity = quantity,
        UnitPrice = 2m,
        Fees = fees,
        Withheld = 0m
    };

    private async Task PostAsync<T>(string route, T body)
    {
        var response = await Client.PostAsJsonAsync(route, body);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<AssetDetailsDTO> GetDetailsAsync() =>
        (await Client.GetFromJsonAsync<AssetDetailsDTO>($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}"))!;

    private async Task<HoldingRowDTO> GetHoldingAsync() =>
        (await Client.GetFromJsonAsync<BrokerHoldingsDTO>($"/api/v1/financial/summary/broker/{Broker}/holdings"))!
            .Groups.SelectMany(g => g.Holdings.Concat(g.Segments.SelectMany(s => s.Holdings)))
            .First(h => h.Asset.AssetName == FundName);
}
