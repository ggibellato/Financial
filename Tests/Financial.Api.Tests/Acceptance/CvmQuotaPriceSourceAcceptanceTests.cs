using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Time;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Time.Testing;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CvmQuotaPriceSourceAcceptanceTests : ApiEndpointTests
{
    private const string AssetsRoute = "/api/v1/financial/assets";
    private const string PricesRoute = "/api/v1/financial/prices";
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string FundName = "GUEP69";
    private const string Cnpj = "11222333000181";
    private const string MaskedCnpj = "11.222.333/0001-81";
    private const string November = "inf_diario_fi_202611.zip";
    private const string December = "inf_diario_fi_202612.zip";

    private readonly FakeTimeProvider _clock;
    private readonly FakeCvmServer _cvm;

    public CvmQuotaPriceSourceAcceptanceTests()
        : this(TestClock.At(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero)), new FakeCvmServer())
    {
    }

    private CvmQuotaPriceSourceAcceptanceTests(FakeTimeProvider clock, FakeCvmServer cvm)
        : base(timeProvider: clock, cvmHandler: cvm.Handler)
    {
        _clock = clock;
        _cvm = cvm;
        _cvm.Serve(November, CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-25", "1.250000000000"),
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "1.262345678912"),
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-30", "9.000000000000")));
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-01")]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-06")]
    public async Task CurrentPrice_CvmPricedFund_ReturnsTheLatestQuotaNotAfterToday()
    {
        await CreateFundAsync(Cnpj);

        var price = await GetCurrentPriceAsync();

        using (new AssertionScope())
        {
            price.Price.Should().Be(1.262345678912m);
            price.Source.Should().Be(PriceSource.Cvm);
            price.AsOfDate.Should().Be(new DateOnly(2026, 11, 26));
            price.IsManual.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-02")]
    public async Task CurrentPrice_CvmPricedFund_SavesTheQuotaOnItsCompetenceDate()
    {
        await CreateFundAsync(Cnpj);

        await GetCurrentPriceAsync();

        var entry = (await GetDetailsAsync()).PriceSnapshots.Should().ContainSingle().Subject;
        using (new AssertionScope())
        {
            entry.Date.Should().Be(new DateOnly(2026, 11, 26));
            entry.Price.Should().Be(1.262345678912m);
            entry.Source.Should().Be(PriceSource.Cvm);
            entry.SourceReference.Should().Be("CNPJ 11.222.333/0001-81 · competence 26/11/2026");
        }
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-03")]
    public async Task CurrentPrice_CurrentMonthHasNoRow_UsesThePreviousMonth()
    {
        _clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        await CreateFundAsync(Cnpj);

        var price = await GetCurrentPriceAsync();

        using (new AssertionScope())
        {
            price.Price.Should().Be(9m);
            price.AsOfDate.Should().Be(new DateOnly(2026, 11, 30));
            _cvm.Requests.Should().Equal(December, November);
        }
    }

    [Fact]
    public async Task CurrentPrice_CurrentMonthHasAQuote_NeverReadsThePreviousMonth()
    {
        await CreateFundAsync(Cnpj);

        await GetCurrentPriceAsync();

        _cvm.Requests.Should().Equal(November);
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-09")]
    public async Task CurrentPrice_ManualPriceForToday_MakesNoCvmRequest()
    {
        await CreateFundAsync(Cnpj);
        await SavePriceAsync(_clock.GetLocalToday(), 1.5m, FundName);

        var price = await GetCurrentPriceAsync();

        using (new AssertionScope())
        {
            price.Price.Should().Be(1.5m);
            price.IsManual.Should().BeTrue();
            _cvm.Requests.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-10")]
    public async Task CurrentPrice_CvmDown_FallsBackToTheSavedPriceAndWaitsBeforeRetrying()
    {
        _cvm.IsDown = true;
        await CreateFundAsync(Cnpj);
        await SavePriceAsync(new DateOnly(2026, 11, 20), 1.1m, FundName);

        var first = await GetCurrentPriceAsync();
        _clock.Advance(TimeSpan.FromMinutes(14));
        await GetCurrentPriceAsync();

        using (new AssertionScope())
        {
            first.Price.Should().Be(1.1m);
            first.AsOfDate.Should().Be(new DateOnly(2026, 11, 20));
            first.FetchIssue.Should().Be(PriceLookupIssue.SourceUnreachable);
            first.FetchIssueSource.Should().Be(PriceSource.Cvm);
            _cvm.Requests.Should().Equal(November, "inf_diario_fi_202610.zip");
        }
    }

    [Theory]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-07")]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-12")]
    [InlineData("99.999.999/0001-91", "", PriceLookupIssue.NotFound)]
    [InlineData(MaskedCnpj, "SUB1", PriceLookupIssue.FundHasSubclasses)]
    public async Task CurrentPrice_NoClassLevelQuota_ReportsTheIssue(string rowCnpj, string subclass, PriceLookupIssue expected)
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(rowCnpj, "2026-11-26", "5", subclass: subclass)));
        await CreateFundAsync(Cnpj);

        var price = await GetCurrentPriceAsync();

        using (new AssertionScope())
        {
            price.MarketStatus.Should().Be(MarketStatus.Unavailable);
            price.FetchIssue.Should().Be(expected);
            price.FetchIssueSource.Should().Be(PriceSource.Cvm);
            (await GetDetailsAsync()).PriceSnapshots.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-11")]
    public async Task CurrentPrice_UnrecognisedLayout_SavesNothing()
    {
        _cvm.Serve(November, CvmDailyReportZip.BuildCsv("TP_FUNDO_CLASSE;CNPJ_FUNDO_CLASSE;DT_COMPTC", $"x;{MaskedCnpj};2026-11-26"));
        await CreateFundAsync(Cnpj);

        var price = await GetCurrentPriceAsync();

        using (new AssertionScope())
        {
            price.Source.Should().NotBe(PriceSource.Cvm);
            (await GetDetailsAsync()).PriceSnapshots.Should().BeEmpty();
        }
    }

    [Theory]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-13")]
    [InlineData(null, ValuationMethod.Unspecified)]
    [InlineData(Cnpj, ValuationMethod.ProviderValue)]
    public async Task CurrentPrice_FundWithoutCnpjOrBalanceTracked_MakesNoCvmRequest(string? cnpj, ValuationMethod method)
    {
        await CreateFundAsync(cnpj, method);

        await GetCurrentPriceAsync();

        _cvm.Requests.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P69-CF-cross-feature-08")]
    public async Task CurrentPrice_CnpjClearedFromTheFund_StopsCvmPricing()
    {
        await CreateFundAsync(Cnpj);
        (await GetCurrentPriceAsync()).Source.Should().Be(PriceSource.Cvm);

        (await Client.PutAsJsonAsync($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}", new AssetAdminUpdateDTO
        {
            Name = FundName,
            Exchange = "BVMF",
            Ticker = FundName,
            Country = CountryCode.BR,
            Class = GlobalAssetClass.Fund,
            Cnpj = null
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        await GetCurrentPriceAsync();

        _cvm.Requests.Should().Equal(November);
    }

    private async Task CreateFundAsync(string? cnpj, ValuationMethod method = ValuationMethod.Unspecified)
    {
        var response = await Client.PostAsJsonAsync(AssetsRoute, new AssetAdminCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            Name = FundName,
            Exchange = "BVMF",
            Ticker = FundName,
            Country = CountryCode.BR,
            Class = GlobalAssetClass.Fund,
            ValuationMethod = method,
            Cnpj = cnpj
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<AssetPriceDTO> GetCurrentPriceAsync() =>
        (await Client.GetFromJsonAsync<AssetPriceDTO>(
            $"{PricesRoute}/current?ticker={FundName}&brokerName={Broker}&portfolioName={Portfolio}&assetName={FundName}"))!;

    private async Task<AssetDetailsDTO> GetDetailsAsync() =>
        (await Client.GetFromJsonAsync<AssetDetailsDTO>($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}"))!;
}
