using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BrokerIncludeInTitheAcceptanceTests : ApiEndpointTests
{
    private const string BrokersRoute = "/api/v1/financial/brokers";
    private const string SeededTwinName = "XPI";
    private const string GbpBrokerName = "Trading212";

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-01")]
    public async Task CreateBroker_InGbpWithIncludeInTithe_SavesIt()
    {
        var response = await Client.PostAsJsonAsync(
            BrokersRoute, new BrokerCreateDTO { Name = GbpBrokerName, Currency = "GBP", IncludeInTithe = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using (new AssertionScope())
        {
            (await response.Content.ReadFromJsonAsync<BrokerDTO>())!.IncludeInTithe.Should().BeTrue();
            (await GetBrokerAsync(GbpBrokerName, "Active")).IncludeInTithe.Should().BeTrue();
        }
    }

    [Theory]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-01")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateBroker_InGbp_SavesIncludeInTithe(bool includeInTithe)
    {
        await Client.PostAsJsonAsync(BrokersRoute, new BrokerCreateDTO { Name = GbpBrokerName, Currency = "GBP", IncludeInTithe = !includeInTithe });

        var response = await Client.PutAsJsonAsync(
            $"{BrokersRoute}/{GbpBrokerName}", new BrokerUpdateDTO { Name = GbpBrokerName, Currency = "GBP", IncludeInTithe = includeInTithe });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetBrokerAsync(GbpBrokerName, "Active")).IncludeInTithe.Should().Be(includeInTithe);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-02")]
    public async Task SaveBroker_InBrlWithIncludeInTithe_KeepsItOff()
    {
        await Client.PostAsJsonAsync(BrokersRoute, new BrokerCreateDTO { Name = "Clear", Currency = "BRL", IncludeInTithe = true });

        var response = await Client.PutAsJsonAsync(
            $"{BrokersRoute}/Clear", new BrokerUpdateDTO { Name = "Clear", Currency = "BRL", IncludeInTithe = true });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetBrokerAsync("Clear", "Active")).IncludeInTithe.Should().BeFalse();
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-02")]
    public async Task UpdateBroker_MovingAnIncludedBrokerAwayFromGbp_TurnsItOff()
    {
        await Client.PostAsJsonAsync(BrokersRoute, new BrokerCreateDTO { Name = GbpBrokerName, Currency = "GBP", IncludeInTithe = true });

        await Client.PutAsJsonAsync(
            $"{BrokersRoute}/{GbpBrokerName}", new BrokerUpdateDTO { Name = GbpBrokerName, Currency = "USD", IncludeInTithe = true });

        (await GetBrokerAsync(GbpBrokerName, "Active")).IncludeInTithe.Should().BeFalse();
    }

    [Theory]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-03")]
    [InlineData("Active")]
    [InlineData("Historic")]
    public async Task UpdateBroker_OnEitherRecordOfAGbpTwin_SetsBoth(string scope)
    {
        await MoveSeededTwinToGbpAsync();

        var response = await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}?scope={scope}", TwinRequest(includeInTithe: true));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using (new AssertionScope())
        {
            (await GetBrokerAsync(SeededTwinName, "Active")).IncludeInTithe.Should().BeTrue();
            (await GetBrokerAsync(SeededTwinName, "Historic")).IncludeInTithe.Should().BeTrue();
        }
    }

    private async Task MoveSeededTwinToGbpAsync()
    {
        await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}?scope=Active", TwinRequest(includeInTithe: false));
        await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}?scope=Historic", TwinRequest(includeInTithe: false));
    }

    private static BrokerUpdateDTO TwinRequest(bool includeInTithe) =>
        new() { Name = SeededTwinName, Currency = "GBP", IncludeInTithe = includeInTithe };

    private async Task<BrokerDTO> GetBrokerAsync(string name, string status)
    {
        var brokers = await Client.GetFromJsonAsync<List<BrokerDTO>>(BrokersRoute);
        return brokers!.Single(b => b.Name == name && b.Status == status);
    }
}
