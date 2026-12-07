using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BrokerLegalIdentityAcceptanceTests : ApiEndpointTests
{
    private const string BrokersRoute = "/api/v1/financial/brokers";
    private const string SeededTwinName = "XPI";
    private const string LegalName = "XP INVESTIMENTOS CCTVM S/A";
    private const string Cnpj = "02332886000104";
    private const string MaskedCnpj = "02.332.886/0001-04";
    private const string InvalidCnpj = "02.332.886/0001-05";

    [Fact]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-01")]
    public async Task UpdateBroker_OnABrlBroker_ReturnsTheLegalNameAndCnpjDigits()
    {
        var response = await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}", UpdateRequest(LegalName, MaskedCnpj));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var returned = await response.Content.ReadFromJsonAsync<BrokerDTO>();
        var stored = await GetBrokerAsync(SeededTwinName, "Active");
        using (new AssertionScope())
        {
            returned!.Should().BeEquivalentTo(new { LegalName, Cnpj });
            stored.Should().BeEquivalentTo(new { LegalName, Cnpj });
        }
    }

    [Fact]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-01")]
    public async Task CreateBroker_WithTheLegalNameAndCnpj_ReturnsBoth()
    {
        var response = await Client.PostAsJsonAsync(
            BrokersRoute, new BrokerCreateDTO { Name = "Clear", Currency = "BRL", LegalName = LegalName, Cnpj = MaskedCnpj });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<BrokerDTO>())!.Should().BeEquivalentTo(new { LegalName, Cnpj });
    }

    [Fact]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-02")]
    public async Task UpdateBroker_WithAnInvalidCnpj_Returns400AndSavesNothing()
    {
        await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}", UpdateRequest(LegalName, Cnpj));

        var response = await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}", UpdateRequest("ANOTHER NAME", InvalidCnpj));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Enter a valid 14-digit CNPJ.");
        (await GetBrokerAsync(SeededTwinName, "Active")).Should().BeEquivalentTo(new { LegalName, Cnpj });
    }

    [Fact]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-03")]
    public async Task UpdateBroker_WithALegalNameOf121Characters_Returns400AndSavesNothing()
    {
        var response = await Client.PutAsJsonAsync($"{BrokersRoute}/{SeededTwinName}", UpdateRequest(new string('X', 121), Cnpj));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Legal name must be 120 characters or fewer.");
        (await GetBrokerAsync(SeededTwinName, "Active")).Should().BeEquivalentTo(new { LegalName = (string?)null, Cnpj = (string?)null });
    }

    [Fact]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-04")]
    public async Task SaveBroker_InGbp_StoresNeither()
    {
        await Client.PostAsJsonAsync(
            BrokersRoute, new BrokerCreateDTO { Name = "Trading212", Currency = "GBP", LegalName = LegalName, Cnpj = Cnpj });
        var update = new BrokerUpdateDTO { Name = "Trading212", Currency = "GBP", LegalName = LegalName, Cnpj = Cnpj };

        var response = await Client.PutAsJsonAsync($"{BrokersRoute}/Trading212", update);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetBrokerAsync("Trading212", "Active")).Should().BeEquivalentTo(new { LegalName = (string?)null, Cnpj = (string?)null });
    }

    [Fact]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-05")]
    public async Task UpdateBroker_HistoricScope_StoresBoth()
    {
        await Client.PostAsJsonAsync(BrokersRoute, new BrokerCreateDTO { Name = "Clear", Currency = "BRL" });
        await Client.DeleteAsync($"{BrokersRoute}/Clear");
        var update = new BrokerUpdateDTO { Name = "Clear", Currency = "BRL", LegalName = LegalName, Cnpj = MaskedCnpj };

        var response = await Client.PutAsJsonAsync($"{BrokersRoute}/Clear?scope=Historic", update);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetBrokerAsync("Clear", "Historic")).Should().BeEquivalentTo(new { LegalName, Cnpj });
    }

    [Theory]
    [Trait("AC", "P73-F02-broker-legal-name-and-cnpj-06")]
    [InlineData("Active")]
    [InlineData("Historic")]
    public async Task UpdateBroker_OnEitherRecordOfATwin_SetsBoth(string scope)
    {
        var response = await Client.PutAsJsonAsync(
            $"{BrokersRoute}/{SeededTwinName}?scope={scope}", UpdateRequest(LegalName, MaskedCnpj));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using (new AssertionScope())
        {
            (await GetBrokerAsync(SeededTwinName, "Active")).Should().BeEquivalentTo(new { LegalName, Cnpj });
            (await GetBrokerAsync(SeededTwinName, "Historic")).Should().BeEquivalentTo(new { LegalName, Cnpj });
        }
    }

    private static BrokerUpdateDTO UpdateRequest(string? legalName, string? cnpj) =>
        new() { Name = SeededTwinName, Currency = "BRL", LegalName = legalName, Cnpj = cnpj };

    private async Task<BrokerDTO> GetBrokerAsync(string name, string status)
    {
        var brokers = await Client.GetFromJsonAsync<List<BrokerDTO>>(BrokersRoute);
        return brokers!.Single(b => b.Name == name && b.Status == status);
    }
}
