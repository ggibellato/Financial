using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using FluentAssertions;

namespace Financial.Api.Tests.Acceptance;

public sealed class BalanceHoldingRequests(HttpClient client)
{
    public const string AssetsRoute = "/api/v1/financial/assets";
    public const string TransactionsRoute = "/api/v1/financial/transactions";
    public const string Broker = "XPI";
    public const string Portfolio = "Default";

    public async Task CreateHoldingAsync(string name, ValuationMethod method = ValuationMethod.ProviderValue)
    {
        var response = await client.PostAsJsonAsync(AssetsRoute, new AssetAdminCreateDTO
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

    public async Task<AssetDetailsDTO> AddAsync(
        string holding, string type, DateTime date, decimal amount, decimal fees = 0m, decimal withheld = 0m, decimal? balanceBefore = null)
    {
        var response = await PostTransactionAsync(holding, type, date, amount: amount, fees: fees, withheld: withheld, balanceBefore: balanceBefore);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AssetDetailsDTO>())!;
    }

    public Task<HttpResponseMessage> PostTransactionAsync(
        string holding, string type, DateTime date, decimal quantity = 0m, decimal unitPrice = 0m, decimal? amount = null,
        decimal fees = 0m, decimal withheld = 0m, decimal? balanceBefore = null) =>
        client.PostAsJsonAsync(TransactionsRoute, new TransactionCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = holding,
            Date = date,
            Type = type,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Fees = fees,
            Withheld = withheld,
            Amount = amount,
            BalanceBefore = balanceBefore
        });

    public async Task<AssetDetailsDTO> GetDetailsAsync(string holding) =>
        (await client.GetFromJsonAsync<AssetDetailsDTO>($"{AssetsRoute}/{Broker}/{Portfolio}/{holding}"))!;
}
