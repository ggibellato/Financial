using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Infrastructure.Persistence;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Net;
using System.Net.Http.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class AssetSuggestionsEndpointsTests : ApiEndpointTests
{
    private const string RecordsUrl = $"{Api}/asset-records";
    private const string LinesUrl = $"{Api}/asset-lines";
    private const string AccountsUrl = $"{Api}/accounts";

    [Fact]
    [Trait("AC", "P78-CF-cross-feature-03")]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-02")]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-07")]
    public async Task GetSuggestions_FollowsTheDateOfTheRecordBeingEdited()
    {
        var monzo = await AddBankAsync("Monzo", openingBalance: 100m, startDate: new DateOnly(2026, 1, 10));
        await PayInAsync(monzo.Id, "2026-01-20", 25.5m);
        var chip = await AddLinkedLineAsync("Chip", monzo.Id);

        var afterThePayment = await SuggestionsAsync("2026-01-20");
        var beforeThePayment = await SuggestionsAsync("2026-01-19");
        var beforeTheStart = await SuggestionsAsync("2026-01-09");

        using (new AssertionScope())
        {
            afterThePayment.Suggestions.Should().BeEquivalentTo(
                [new AssetSuggestionDTO { AssetLineId = chip.Id, SuggestedValue = 125.5m, SourceDescription = "Monzo balance on 20 Jan 2026" }]);
            beforeThePayment.Suggestions.Should().ContainSingle().Which.SuggestedValue.Should().Be(100m);
            beforeTheStart.Suggestions.Should().BeEmpty();
            beforeTheStart.NotSuggested.Should().ContainSingle().Which.Reason.Should().Be("Monzo's balance starts on 10 Jan 2026.");
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-03")]
    public async Task GetSuggestions_SavesNothing()
    {
        var monzo = await AddBankAsync("Monzo", openingBalance: 100m, startDate: new DateOnly(2026, 1, 10));
        await AddLinkedLineAsync("Chip", monzo.Id);
        var saved = SavedCashFlowData();

        await SuggestionsAsync("2026-01-20");

        SavedCashFlowData().Should().Be(saved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?date=2026-13-45")]
    public async Task GetSuggestions_WithoutAValidDate_ReturnsBadRequest(string query)
    {
        (await Client.GetAsync($"{RecordsUrl}/suggestions{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-08")]
    public async Task DeleteAccount_LinkedToAnAssetLine_IsRefusedAndTheFileStillLoads()
    {
        var monzo = await AddBankAsync("Monzo", openingBalance: 100m, startDate: new DateOnly(2026, 1, 10));
        await AddLinkedLineAsync("Chip", monzo.Id);

        var deleted = await Client.DeleteAsync($"{AccountsUrl}/{monzo.Id}");

        await ShouldBeProblemAsync(
            deleted,
            HttpStatusCode.Conflict,
            "Monzo has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead.");
        new CashFlowSerializerAdapter().Deserialize(SavedCashFlowData()).AssetLines
            .Should().ContainSingle().Which.SourceAccount!.Name.Should().Be("Monzo");
    }

    private async Task<AssetSuggestionsDTO> SuggestionsAsync(string date) =>
        (await Client.GetFromJsonAsync<AssetSuggestionsDTO>($"{RecordsUrl}/suggestions?date={date}"))!;

    private Task<AccountDTO> AddBankAsync(string name, decimal openingBalance, DateOnly startDate) =>
        PostAsync<AccountDTO>(AccountsUrl, new AccountCreateDTO
        {
            TemplateName = "Bank", Name = name, Currency = "GBP", OpeningBalance = openingBalance, BalanceStartDate = startDate, RoundUpEnabled = false
        });

    private Task<AssetLineDTO> AddLinkedLineAsync(string name, Guid accountId) =>
        PostAsync<AssetLineDTO>(
            LinesUrl,
            new AssetLineCreateDTO { Name = name, Section = "UnitedKingdom", Currency = "GBP", IsActive = true, SourceAccountId = accountId });

    private async Task PayInAsync(Guid accountId, string date, decimal amount)
    {
        var response = await Client.PostAsJsonAsync(
            $"{AccountsUrl}/{accountId}/payments", new { direction = "In", date, amount, description = "Test" });
        response.IsSuccessStatusCode.Should().BeTrue();
    }

    private async Task<T> PostAsync<T>(string url, object request)
    {
        var response = await Client.PostAsJsonAsync(url, request);
        response.IsSuccessStatusCode.Should().BeTrue();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
