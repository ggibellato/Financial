using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardPendingChargesSettingAcceptanceTests : ApiEndpointTests
{
    private const string AmexId = "7b1e0000-0000-0000-0000-000000000001";
    private const string PaypalId = "7b1e0000-0000-0000-0000-000000000002";
    private const string BarclaysId = "7b1e0000-0000-0000-0000-000000000003";

    public CardPendingChargesSettingAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero)))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P76-F01-pending-charges-setting-01")]
    [Trait("AC", "P76-F01-pending-charges-setting-03")]
    public async Task TurnItOnForOneCard_ReadsBackOn_AndLeavesTheOtherCardOff()
    {
        await SaveCardAsync(AmexId, "Amex", tracksPendingCharges: true);
        var accounts = await AccountsAsync();

        using (new AssertionScope())
        {
            accounts[AmexId].TracksPendingCharges.Should().BeTrue();
            accounts[PaypalId].TracksPendingCharges.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P76-F01-pending-charges-setting-01")]
    public async Task CreateACardWithItOn_ReadsBackOn()
    {
        var created = await CreateAsync(new { TemplateName = "CreditCard", Name = "Visa", Currency = "GBP", TracksPendingCharges = true });
        var accounts = await AccountsAsync();

        accounts[created.Id.ToString()].TracksPendingCharges.Should().BeTrue();
    }

    [Fact]
    [Trait("AC", "P76-F01-pending-charges-setting-02")]
    public async Task ExistingCardsAndANewCard_HaveItOff()
    {
        await CreateAsync(new { TemplateName = "CreditCard", Name = "Visa", Currency = "GBP" });
        var accounts = await AccountsAsync();

        accounts.Values.Where(account => account.TemplateName == "CreditCard").Should().HaveCount(3)
            .And.OnlyContain(card => !card.TracksPendingCharges);
    }

    [Fact]
    [Trait("AC", "P76-F01-pending-charges-setting-04")]
    public async Task TurnItOnForABank_Returns400_AndStaysOff()
    {
        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{BarclaysId}", new AccountUpdateDTO
        {
            TemplateName = "Bank",
            Name = "Barclays",
            Currency = "GBP",
            IsActive = true,
            OpeningBalance = 1000m,
            BalanceStartDate = new DateOnly(2026, 1, 1),
            RoundUpEnabled = false,
            TracksPendingCharges = true
        });
        var accounts = await AccountsAsync();

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Only credit cards can track pending charges.");
            accounts[BarclaysId].TracksPendingCharges.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P76-F01-pending-charges-setting-06")]
    public async Task TheFile_HoldsTheKeyOnlyWhileItIsOn_AndStaysAtVersion5()
    {
        await SaveCardAsync(AmexId, "Amex", tracksPendingCharges: true);
        var whileOn = SavedCashFlowData();
        await SaveCardAsync(AmexId, "Amex", tracksPendingCharges: false);
        var onceOff = SavedCashFlowData();
        using var savedDocument = JsonDocument.Parse(onceOff);

        using (new AssertionScope())
        {
            whileOn.Split("TracksPendingCharges").Should().HaveCount(2);
            onceOff.Should().NotContain("TracksPendingCharges");
            savedDocument.RootElement.GetProperty("Version").GetInt32().Should().Be(5);
        }
    }

    [Fact]
    [Trait("AC", "P76-F01-pending-charges-setting-07")]
    public async Task PendingChargesAndZeroPercentTracking_ChangeIndependently()
    {
        await SaveCardAsync(AmexId, "Amex", tracksPendingCharges: true, tracksOffers: false);
        await SaveCardAsync(PaypalId, "Paypal Credit", tracksPendingCharges: false, tracksOffers: true);
        var accounts = await AccountsAsync();

        using (new AssertionScope())
        {
            accounts[AmexId].TracksPendingCharges.Should().BeTrue();
            accounts[AmexId].TracksZeroPercentOffers.Should().BeFalse();
            accounts[PaypalId].TracksPendingCharges.Should().BeFalse();
            accounts[PaypalId].TracksZeroPercentOffers.Should().BeTrue();
        }
    }

    private async Task SaveCardAsync(string id, string name, bool tracksPendingCharges, bool tracksOffers = false)
    {
        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{id}", new AccountUpdateDTO
        {
            TemplateName = "CreditCard",
            Name = name,
            Currency = "GBP",
            IsActive = true,
            TracksZeroPercentOffers = tracksOffers,
            ZeroPercentOfferMinimumPurchase = tracksOffers ? 99.00m : null,
            ZeroPercentOfferMonths = tracksOffers ? 4 : null,
            TracksPendingCharges = tracksPendingCharges
        });
        response.EnsureSuccessStatusCode();
    }

    private async Task<AccountDTO> CreateAsync(object request)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/accounts", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountDTO>())!;
    }

    private async Task<Dictionary<string, AccountDTO>> AccountsAsync() =>
        (await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts"))!.ToDictionary(account => account.Id.ToString());

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null }
          ],
          "Version": 5
        }
        """;
}
