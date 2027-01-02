using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Infrastructure.Persistence;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class ParallelSavesTests : ApiEndpointTests
{
    private const int PairsOfSaves = 4;
    private const int Rounds = 20;
    private const decimal HeldQuantityIsNeverThisHigh = 1_000_000m;

    private static readonly DateTime FirstDay = new(2025, 2, 1);

    [Fact]
    public async Task ParallelSavesToTheSameAsset_AllAnswerOkAndAreSaved()
    {
        var before = SavedAsset();

        var (credits, purchases) = await SaveInParallelAsync(AddCreditAsync, day => AddTransactionAsync(day, "Buy", 1m));

        var after = SavedAsset();
        using (new AssertionScope())
        {
            credits.Concat(purchases).Should().OnlyContain(status => status == HttpStatusCode.OK);
            (after.Credits.Count - before.Credits.Count).Should().Be(Rounds * PairsOfSaves);
            (after.Transactions.Count - before.Transactions.Count).Should().Be(Rounds * PairsOfSaves);
        }
    }

    [Fact]
    public async Task ParallelSavesToTheSameAsset_ARefusedOneDoesNotLoseTheOthers()
    {
        var before = SavedAsset();

        var (credits, sales) = await SaveInParallelAsync(
            AddCreditAsync, day => AddTransactionAsync(day, "Sell", HeldQuantityIsNeverThisHigh));

        var after = SavedAsset();
        using (new AssertionScope())
        {
            credits.Should().OnlyContain(status => status == HttpStatusCode.OK);
            sales.Should().OnlyContain(status => status == HttpStatusCode.Conflict);
            (after.Credits.Count - before.Credits.Count).Should().Be(Rounds * PairsOfSaves);
            after.Transactions.Should().HaveSameCount(before.Transactions);
        }
    }

    private static async Task<(List<HttpStatusCode> First, List<HttpStatusCode> Second)> SaveInParallelAsync(
        Func<DateTime, Task<HttpResponseMessage>> first, Func<DateTime, Task<HttpResponseMessage>> second)
    {
        var statuses = (First: new List<HttpStatusCode>(), Second: new List<HttpStatusCode>());
        for (var round = 0; round < Rounds; round++)
        {
            var day = FirstDay.AddDays(round);
            var pairs = await Task.WhenAll(Enumerable.Range(0, PairsOfSaves).Select(_ => Task.WhenAll(first(day), second(day))));
            statuses.First.AddRange(pairs.Select(pair => pair[0].StatusCode));
            statuses.Second.AddRange(pairs.Select(pair => pair[1].StatusCode));
        }

        return statuses;
    }

    private Asset SavedAsset() =>
        new InvestmentSerializerAdapter().Deserialize(SavedInvestmentData())
            .FindActiveBroker("XPI")!.FindPortfolio("Default")!.FindAsset("BCIA11")!;

    private Task<HttpResponseMessage> AddCreditAsync(DateTime date) =>
        Client.PostAsJsonAsync($"{Api}/credits", new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "BCIA11",
            Date = date,
            Type = "Dividend",
            Value = 1m
        });

    private Task<HttpResponseMessage> AddTransactionAsync(DateTime date, string type, decimal quantity) =>
        Client.PostAsJsonAsync($"{Api}/transactions", new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "BCIA11",
            Date = date,
            Type = type,
            Quantity = quantity,
            UnitPrice = 10m
        });
}
