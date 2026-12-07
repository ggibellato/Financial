using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BrazilianCnpjAcceptanceTests : ApiEndpointTests
{
    private const string AssetsRoute = "/api/v1/financial/assets";
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string FundName = "CNPJFUND";
    private const string FundCnpj = "11222333000181";
    private const string RemovedFieldName = "administratorCnpj";
    private const string RemovedFieldValue = "11444777000161";

    [Fact]
    [Trait("AC", "P69-F06-brazilian-cnpj-identifiers-03")]
    public async Task CreateAsset_WithAMaskedCnpj_StoresTheFourteenDigits()
    {
        await CreateFundAsync("11.222.333/0001-81");

        var stored = await GetStoredAsync(FundName);

        stored.Cnpj.Should().Be(FundCnpj);
    }

    [Fact]
    [Trait("AC", "P69-F06-brazilian-cnpj-identifiers-05")]
    public async Task CreateAsset_BrazilianAssetWithoutACnpj_Succeeds()
    {
        var response = await Client.PostAsJsonAsync(AssetsRoute, FundRequest(cnpj: null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await GetStoredAsync(FundName);
        stored.Cnpj.Should().BeNull();
    }

    [Fact]
    [Trait("AC", "P69-F06-brazilian-cnpj-identifiers-04")]
    public async Task UpdateAsset_WithAnInvalidCnpj_Returns400AndKeepsTheStoredValue()
    {
        await CreateFundAsync(FundCnpj);

        var response = await Client.PutAsJsonAsync($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}", UpdateRequest("11222333000182"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Enter a valid 14-digit CNPJ.");
        var stored = await GetStoredAsync(FundName);
        stored.Cnpj.Should().Be(FundCnpj);
    }

    [Fact]
    [Trait("AC", "P69-F06-brazilian-cnpj-identifiers-06")]
    public async Task UpdateAsset_WithABlankCnpj_RemovesIt()
    {
        await CreateFundAsync(FundCnpj);

        var response = await Client.PutAsJsonAsync($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}", UpdateRequest("  "));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await GetStoredAsync(FundName);
        stored.Cnpj.Should().BeNull();
    }

    [Theory]
    [Trait("AC", "P69-F06-brazilian-cnpj-identifiers-07")]
    [InlineData(CountryCode.UK, GlobalAssetClass.Fund, null)]
    [InlineData(CountryCode.BR, GlobalAssetClass.Equity, FundCnpj)]
    public async Task UpdateAsset_Reclassified_KeepsTheCnpjOnlyInBrazil(CountryCode country, GlobalAssetClass assetClass, string? expectedCnpj)
    {
        await CreateFundAsync(FundCnpj);
        var request = UpdateRequest(FundCnpj);
        request.Country = country;
        request.Class = assetClass;

        var response = await Client.PutAsJsonAsync($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var stored = await GetStoredAsync(FundName);
        stored.Cnpj.Should().Be(expectedCnpj);
    }

    [Fact]
    [Trait("AC", "P73-F01-remove-the-administrator-cnpj-field-04")]
    public async Task CreateAsset_WithAnAdministratorCnpjField_SucceedsAndIgnoresIt()
    {
        var response = await Client.PostAsJsonAsync(AssetsRoute, new Dictionary<string, object?>
        {
            ["brokerName"] = Broker,
            ["portfolioName"] = Portfolio,
            ["name"] = FundName,
            ["country"] = "BR",
            ["class"] = "Fund",
            ["cnpj"] = FundCnpj,
            [RemovedFieldName] = RemovedFieldValue
        });

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync()).Should().NotContainEquivalentOf(RemovedFieldName);
            (await GetStoredAsync(FundName)).Cnpj.Should().Be(FundCnpj);
        }
    }

    [Fact]
    [Trait("AC", "P73-F01-remove-the-administrator-cnpj-field-04")]
    public async Task UpdateAsset_WithAnAdministratorCnpjField_SucceedsAndIgnoresIt()
    {
        await CreateFundAsync(FundCnpj);

        var response = await Client.PutAsJsonAsync($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}", new Dictionary<string, object?>
        {
            ["name"] = FundName,
            ["country"] = "BR",
            ["class"] = "Fund",
            ["cnpj"] = FundCnpj,
            [RemovedFieldName] = RemovedFieldValue
        });

        var details = await Client.GetStringAsync($"{AssetsRoute}/{Broker}/{Portfolio}/{FundName}");
        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadAsStringAsync()).Should().NotContainEquivalentOf(RemovedFieldName);
            details.Should().NotContainEquivalentOf(RemovedFieldName);
            details.Should().Contain(FundCnpj);
        }
    }

    private async Task CreateFundAsync(string? cnpj)
    {
        var response = await Client.PostAsJsonAsync(AssetsRoute, FundRequest(cnpj));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static AssetAdminCreateDTO FundRequest(string? cnpj) => new()
    {
        BrokerName = Broker,
        PortfolioName = Portfolio,
        Name = FundName,
        Country = CountryCode.BR,
        Class = GlobalAssetClass.Fund,
        Cnpj = cnpj
    };

    private static AssetAdminUpdateDTO UpdateRequest(string? cnpj) => new()
    {
        Name = FundName,
        Country = CountryCode.BR,
        Class = GlobalAssetClass.Fund,
        Cnpj = cnpj
    };

    private async Task<AssetAdminDTO> GetStoredAsync(string name)
    {
        var assets = await Client.GetFromJsonAsync<List<AssetAdminDTO>>(AssetsRoute);
        return assets!.Single(a => a.Name == name);
    }
}
