using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class InvestmentSnapshotsEndpointsTests : ApiEndpointTests
{
    private const string Snapshots = $"{Api}/investment-snapshots";

    [Theory]
    [InlineData("2026/7")]
    [InlineData("2026/7/suggestions")]
    public async Task ReadingAMonth_LeavesTheSavedFileUntouched(string address)
    {
        var savedBefore = await SavedDataAfterAFirstSaveAsync();

        var response = await Client.GetAsync($"{Snapshots}/{address}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        SavedCashFlowData().Should().Be(savedBefore);
    }

    [Fact]
    public async Task GetSnapshotsForMonth_NothingRecorded_ListsTheElevenAccountsAtZero()
    {
        var snapshots = await SnapshotsAsync("2026/7");

        snapshots.Should().HaveCount(11);
        snapshots.Should().OnlyContain(s => s.Value == 0m);
        snapshots.Count(s => s.IsLiability).Should().Be(6);
    }

    [Fact]
    public async Task SaveSnapshotValue_AccountWithoutASnapshot_WritesOnlyThatRowToDisk()
    {
        var accountId = await ChaseSaveIdAsync();

        var response = await SaveAsync("2026/7", accountId, -10m);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<InvestmentSnapshotDTO>())!.Value.Should().Be(-10m);
        SavedSnapshots().Should().Equal((accountId, 2026, 7, -10m));
        (await SnapshotsAsync("2026/7")).Single(s => s.AccountId == accountId).Value.Should().Be(-10m);
    }

    [Fact]
    public async Task SaveSnapshotValue_Twice_KeepsOneRowOnDiskWithTheLastValue()
    {
        var accountId = await ChaseSaveIdAsync();
        await SaveAsync("2026/7", accountId, 500m);

        await SaveAsync("2026/7", accountId, 650m);

        SavedSnapshots().Should().Equal((accountId, 2026, 7, 650m));
    }

    [Fact]
    public async Task SaveSnapshotValue_UnknownAccount_ReturnsNotFound()
    {
        var response = await SaveAsync("2026/7", Guid.NewGuid(), 10m);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("2026/13", "Month must be between 1 and 12.")]
    [InlineData("2020/7", "ChaseSave is not tracked in 2020.")]
    public async Task SaveSnapshotValue_MonthThatCannotBeTracked_ReturnsBadRequest(string month, string detail)
    {
        var response = await SaveAsync(month, await ChaseSaveIdAsync(), 10m);

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, detail);
    }

    [Fact]
    public async Task GetSuggestionsForMonth_SeededCreditCardAndReserveAccounts_ReturnsExpectedShape()
    {
        var accounts = await (await Client.GetAsync("/api/v1/financial/investment-accounts"))
            .Content.ReadFromJsonAsync<List<InvestmentAccountDTO>>();
        var platinumVisa = accounts!.First(a => a.Name == "PlatinumVisa8003");
        var reservasPessoais = accounts!.First(a => a.Name == "ReservasPessoais");
        var chaseSave = accounts!.First(a => a.Name == "ChaseSave");

        var cards = await (await Client.GetAsync("/api/v1/financial/accounts"))
            .Content.ReadFromJsonAsync<List<AccountDTO>>();
        var card = cards!.First(c => c.Name == "BarclaysPlatinumVisa8003");

        var categories = await (await Client.GetAsync("/api/v1/financial/categories"))
            .Content.ReadFromJsonAsync<List<CategoryDTO>>();
        var mercado = categories!.First(c => c.Name == "Mercado");

        await Client.PutAsJsonAsync($"/api/v1/financial/investment-accounts/{platinumVisa.Id}", new InvestmentAccountUpdateDTO
        {
            Name = platinumVisa.Name,
            IsActive = platinumVisa.IsActive,
            IsLiability = platinumVisa.IsLiability,
            Source = "CreditCard",
            CreditCardId = card.Id
        });

        await Client.PutAsJsonAsync($"/api/v1/financial/investment-accounts/{reservasPessoais.Id}", new InvestmentAccountUpdateDTO
        {
            Name = reservasPessoais.Name,
            IsActive = reservasPessoais.IsActive,
            IsLiability = reservasPessoais.IsLiability,
            Source = "PotsAccountTotal",
            CreditCardId = null,
            PotsAccountId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-900000000001")
        });

        await Client.PostAsJsonAsync("/api/v1/financial/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(2026, 7, 5),
            Description = "Groceries",
            Value = 142.17m,
            CategoryId = mercado.Id,
            CreditCardId = card.Id,
            InvoiceDate = new DateOnly(2026, 8, 1)
        });

        await Client.PostAsJsonAsync("/api/v1/financial/accounts/8f3b1c1a-2e3a-4b1a-9a7f-900000000001/deposits", new PotDepositRequestDTO
        {
            Date = new DateOnly(2026, 7, 15),
            Amount = 100m,
            Description = "Test income"
        });

        var response = await Client.GetAsync("/api/v1/financial/investment-snapshots/2026/8/suggestions");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<InvestmentSnapshotSuggestionsDTO>();

        var cardSuggestion = result!.Suggestions.Should().ContainSingle(s => s.AccountId == platinumVisa.Id).Subject;
        cardSuggestion.SuggestedValue.Should().Be(142.17m);
        cardSuggestion.SourceDescription.Should().Be("BarclaysPlatinumVisa8003 total owed — as of Jul 2026");

        var reserveSuggestion = result.Suggestions.Should().ContainSingle(s => s.AccountId == reservasPessoais.Id).Subject;
        reserveSuggestion.SuggestedValue.Should().Be(100m);

        result.Suggestions.Should().NotContain(s => s.AccountId == chaseSave.Id);
        result.NotUpdated.Should().NotContain(s => s.AccountId == chaseSave.Id);
    }

    private async Task<string> SavedDataAfterAFirstSaveAsync()
    {
        await SaveAsync("2026/6", await ChaseSaveIdAsync(), 100m);
        return SavedCashFlowData();
    }

    private async Task<Guid> ChaseSaveIdAsync() =>
        (await Client.GetFromJsonAsync<List<InvestmentAccountDTO>>($"{Api}/investment-accounts"))!.Single(a => a.Name == "ChaseSave").Id;

    private async Task<List<InvestmentSnapshotDTO>> SnapshotsAsync(string month) =>
        (await Client.GetFromJsonAsync<List<InvestmentSnapshotDTO>>($"{Snapshots}/{month}"))!;

    private Task<HttpResponseMessage> SaveAsync(string month, Guid accountId, decimal value) =>
        Client.PutAsJsonAsync($"{Snapshots}/{month}/accounts/{accountId}", new InvestmentSnapshotValueUpdateDTO { Value = value });

    private IEnumerable<(Guid AccountId, int Year, int Month, decimal Value)> SavedSnapshots() =>
        JsonNode.Parse(SavedCashFlowData())!["InvestmentSnapshots"]!.AsArray().Select(row => (
            row!["InvestmentAccountId"]!.GetValue<Guid>(),
            row["Year"]!.GetValue<int>(),
            row["Month"]!.GetValue<int>(),
            row["Value"]!.GetValue<decimal>()));
}
