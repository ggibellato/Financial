using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.Investment.Application.DTOs;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class InvestmentIncomeTitheAcceptanceTests : ApiEndpointTests
{
    private const string Broker = "Trading212";
    private const string Portfolio = "ISA";
    private const string Asset = "AGNC";
    private const string HistoricPortfolio = "Closed";
    private static readonly DateTime JanuaryDividendDate = new(2027, 1, 10);

    public InvestmentIncomeTitheAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2027, 2, 15, 12, 0, 0, TimeSpan.Zero)))
    {
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var repository = Services.GetRequiredService<ICashFlowRepository>();
        await repository.ApplyAndSaveAsync(() =>
        {
            repository.SetTitheInvestmentIncomeIgnoredThrough(new DateOnly(2026, 12, 1));
            return true;
        });
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-04")]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-13")]
    [Trait("AC", "P77-CF-cross-feature-01")]
    public async Task ADividendOfAnIncludedBroker_AddsItsNetAmountToItsMonthsTitheBase()
    {
        await CreateBrokerChainAsync(includeInTithe: true);
        var before = await TitheAsync(2027, 1);

        await PostDividendAsync(value: 18.24m, withheld: 3.22m, fee: 0.02m);

        var after = await TitheAsync(2027, 1);
        using (new AssertionScope())
        {
            after.InvestmentIncome.Should().Be(15m);
            after.Income.Should().Be(before.Income);
            after.IncomeBase.Should().Be(before.IncomeBase + 15m);
            after.CalculatedTithe.Should().Be(before.CalculatedTithe + 1.5m);
        }
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-05")]
    public async Task ADividendOfABrokerNotIncluded_NeverChangesTheTithe()
    {
        await CreateBrokerChainAsync(includeInTithe: false);

        await PostDividendAsync(value: 18.24m);

        (await TitheAsync(2027, 1)).InvestmentIncome.Should().Be(0m);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-10")]
    public async Task EditingAndDeletingTheCredit_ChangeTheNextTitheRead()
    {
        await CreateBrokerChainAsync(includeInTithe: true);
        var creditId = await PostDividendAsync(value: 10m);

        var edit = await Client.PutAsJsonAsync($"{Api}/credits", new CreditUpdateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = Asset,
            Id = creditId,
            Date = JanuaryDividendDate,
            Type = "Dividend",
            Value = 30m
        });
        edit.StatusCode.Should().Be(HttpStatusCode.OK);
        var edited = await TitheAsync(2027, 1);

        var delete = await DeleteCreditAsync(creditId);
        delete.StatusCode.Should().Be(HttpStatusCode.OK);
        var deleted = await TitheAsync(2027, 1);

        using (new AssertionScope())
        {
            edited.InvestmentIncome.Should().Be(30m);
            deleted.InvestmentIncome.Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-10")]
    public async Task TurningTheBrokerOff_RemovesItsIncomeFromTheNextTitheRead()
    {
        await CreateBrokerChainAsync(includeInTithe: true);
        await PostDividendAsync(value: 10m);

        var update = await Client.PutAsJsonAsync($"{Api}/brokers/{Broker}", new BrokerUpdateDTO { Name = Broker, Currency = "GBP", IncludeInTithe = false });
        update.StatusCode.Should().Be(HttpStatusCode.OK);

        (await TitheAsync(2027, 1)).InvestmentIncome.Should().Be(0m);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-09")]
    public async Task ADividendOnAnArchivedAsset_StillCounts()
    {
        await CreateBrokerChainAsync(includeInTithe: true);
        await PostDividendAsync(value: 10m);

        var archive = await Client.PostAsJsonAsync($"{Api}/assets/archive", new ArchiveAssetRequestDTO
        {
            BrokerName = Broker,
            SourcePortfolioName = Portfolio,
            AssetName = Asset,
            DestinationPortfolioName = HistoricPortfolio
        });
        archive.StatusCode.Should().Be(HttpStatusCode.OK);

        (await TitheAsync(2027, 1)).InvestmentIncome.Should().Be(10m);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-07")]
    public async Task ADividendBeforeTheStartMonth_NeverChangesTheTithe()
    {
        await CreateBrokerChainAsync(includeInTithe: true);
        var before = await TitheAsync(2026, 12);

        await PostDividendAsync(value: 10m, date: new DateTime(2026, 12, 31));

        (await TitheAsync(2026, 12)).Should().BeEquivalentTo(before);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-14")]
    public async Task ADividendInTheTithe_LeavesIncomesAndTheMonthSummaryUnchanged()
    {
        await CreateBrokerChainAsync(includeInTithe: true);
        var incomesBefore = await Client.GetStringAsync($"{Api}/incomes/month/2027/1");
        var summaryBefore = await Client.GetStringAsync($"{Api}/accounts/groups/default/summary/2027/1");

        await PostDividendAsync(value: 10m);

        using (new AssertionScope())
        {
            (await Client.GetStringAsync($"{Api}/incomes/month/2027/1")).Should().Be(incomesBefore);
            (await Client.GetStringAsync($"{Api}/accounts/groups/default/summary/2027/1")).Should().Be(summaryBefore);
        }
    }

    private async Task CreateBrokerChainAsync(bool includeInTithe)
    {
        var broker = await Client.PostAsJsonAsync($"{Api}/brokers", new BrokerCreateDTO { Name = Broker, Currency = "GBP", IncludeInTithe = includeInTithe });
        broker.StatusCode.Should().Be(HttpStatusCode.OK);
        var portfolio = await Client.PostAsJsonAsync($"{Api}/portfolios", new PortfolioCreateDTO { BrokerName = Broker, Name = Portfolio });
        portfolio.StatusCode.Should().Be(HttpStatusCode.OK);
        var asset = await Client.PostAsJsonAsync($"{Api}/assets", new AssetAdminCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            Name = Asset,
            Exchange = "NASDAQ",
            Ticker = Asset
        });
        asset.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Guid> PostDividendAsync(decimal value, decimal withheld = 0m, decimal fee = 0m, DateTime? date = null)
    {
        var creditDate = date ?? JanuaryDividendDate;
        var response = await Client.PostAsJsonAsync($"{Api}/credits", new CreditCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = Asset,
            Date = creditDate,
            Type = "Dividend",
            Value = value,
            Withheld = withheld,
            IntermediationFee = fee
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var details = await response.Content.ReadFromJsonAsync<AssetDetailsDTO>();
        return details!.Credits.Single(credit => credit.Date == creditDate).Id;
    }

    private Task<HttpResponseMessage> DeleteCreditAsync(Guid id) =>
        Client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"{Api}/credits")
        {
            Content = JsonContent.Create(new CreditDeleteDTO { BrokerName = Broker, PortfolioName = Portfolio, AssetName = Asset, Id = id })
        });

    private async Task<TitheSummaryDTO> TitheAsync(int year, int month) =>
        (await Client.GetFromJsonAsync<TitheSummaryDTO>($"{Api}/tithe/month/{year}/{month}"))!;
}
