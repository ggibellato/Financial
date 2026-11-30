using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class FundPurchasesByAmountAcceptanceTests : ApiEndpointTests
{
    private const string AssetsRoute = "/api/v1/financial/assets";
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string FundName = "GUEP69";

    public enum RecordAfterTheBuy { None, Sell, Credit }

    public FundPurchasesByAmountAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero)))
    {
    }

    [Theory]
    [Trait("AC", "P69-F08-fund-purchases-by-amount-07")]
    [InlineData(RecordAfterTheBuy.None, true)]
    [InlineData(RecordAfterTheBuy.Sell, false)]
    [InlineData(RecordAfterTheBuy.Credit, false)]
    public async Task Recalculation_IsOfferedOnlyForCvmFundsWithOnlyBuys(RecordAfterTheBuy record, bool expected)
    {
        await CreateFundAsync();
        await PostAsync("/api/v1/financial/transactions", TransactionOf(Transaction.TransactionType.Buy, 100m));
        await AddRecordAsync(record);

        var details = (await Client.GetFromJsonAsync<AssetDetailsDTO>($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}"))!;

        details.CanRecalculateQuotas.Should().Be(expected);
    }

    private Task AddRecordAsync(RecordAfterTheBuy record) => record switch
    {
        RecordAfterTheBuy.None => Task.CompletedTask,
        RecordAfterTheBuy.Sell => PostAsync("/api/v1/financial/transactions", TransactionOf(Transaction.TransactionType.Sell, 10m)),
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

    private static TransactionCreateDTO TransactionOf(Transaction.TransactionType type, decimal quantity) => new()
    {
        BrokerName = Broker,
        PortfolioName = Portfolio,
        AssetName = FundName,
        Date = new DateTime(2026, 9, 15),
        Type = type.ToString(),
        Quantity = quantity,
        UnitPrice = 2m,
        Fees = 0m,
        Withheld = 0m
    };

    private async Task PostAsync<T>(string route, T body)
    {
        var response = await Client.PostAsJsonAsync(route, body);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task CreateFundAsync() =>
        PostAsync(AssetsRoute, new AssetAdminCreateDTO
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
}
