using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Net;
using System.Net.Http.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class AssetLinesEndpointsTests : ApiEndpointTests
{
    private const string LinesUrl = "/api/v1/financial/asset-lines";

    [Fact]
    [Trait("AC", "P78-F01-asset-lines-07")]
    public async Task GetAssetLines_DataFileWithoutLines_ReturnsAnEmptyList()
    {
        (await GetLinesAsync()).Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P78-F01-asset-lines-01")]
    public async Task CreateAssetLine_ReturnsTheLineAndListsItLastInItsSection()
    {
        await CreateAsync("Cover", section: "LifeInsurance");
        await CreateAsync("Chip");

        var created = await CreateAsync("XE", note: "Four times salary");

        using (new AssertionScope())
        {
            var lines = await GetLinesAsync();
            lines.Select(line => line.Name).Should().Equal("Chip", "XE", "Cover");
            lines[1].Should().BeEquivalentTo(new AssetLineDTO
            {
                Id = created.Id, Name = "XE", Section = "UnitedKingdom", Currency = "GBP", Note = "Four times salary", IsActive = true, HasValues = false
            });
        }
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public async Task BrokerSource_IsOfferedLinkedAndReadBack()
    {
        var brokers = await Client.GetFromJsonAsync<List<AssetLineBrokerDTO>>($"{LinesUrl}/brokers");
        var response = await Client.PostAsJsonAsync(LinesUrl, new AssetLineCreateDTO
        {
            Name = "XP", Section = "Brazil", Currency = "BRL", IsActive = true, SourceBroker = new() { Name = "XPI", Portfolios = ["Default"] }
        });

        using (new AssertionScope())
        {
            brokers.Should().ContainSingle().Which.Should().BeEquivalentTo(new AssetLineBrokerDTO
            {
                Name = "XPI",
                Currency = "BRL",
                Portfolios = [new() { Name = "Default", IsHistoric = false }, new() { Name = "Uncategorized", IsHistoric = true }]
            });
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetLinesAsync()).Should().ContainSingle().Which.SourceBroker.Should().BeEquivalentTo(
                new AssetLineSourceBrokerDTO { Name = "XPI", Portfolios = ["Default"] });
        }
    }

    [Theory]
    [Trait("AC", "P78-F01-asset-lines-02")]
    [InlineData("Brazil", "BRL", HttpStatusCode.OK)]
    [InlineData("Brazil", "GBP", HttpStatusCode.BadRequest)]
    [InlineData("UnitedKingdom", "GBP", HttpStatusCode.OK)]
    [InlineData("UnitedKingdom", "BRL", HttpStatusCode.BadRequest)]
    [InlineData("LifeInsurance", "BRL", HttpStatusCode.OK)]
    [InlineData("LifeInsurance", "GBP", HttpStatusCode.OK)]
    public async Task CreateAssetLine_AcceptsOnlyTheCurrenciesOfTheSection(string section, string currency, HttpStatusCode expected)
    {
        var response = await Client.PostAsJsonAsync(LinesUrl, CreateRequest("Line", section, currency));

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    [Trait("AC", "P78-F01-asset-lines-03")]
    public async Task CreateAssetLine_DuplicateOrEmptyName_IsRefusedWithItsMessage()
    {
        await CreateAsync("Chip");

        var duplicate = await Client.PostAsJsonAsync(LinesUrl, CreateRequest("CHIP"));
        var empty = await Client.PostAsJsonAsync(LinesUrl, CreateRequest(" "));

        using (new AssertionScope())
        {
            duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await duplicate.Content.ReadAsStringAsync()).Should()
                .Contain("already exists under United Kingdom.").And.Contain("\"code\":\"duplicateName\"");
            empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await empty.Content.ReadAsStringAsync()).Should().Contain("Name is required.");
            (await GetLinesAsync()).Should().ContainSingle();
        }
    }

    [Fact]
    [Trait("AC", "P78-F01-asset-lines-04")]
    public async Task UpdateAndMoveAssetLine_ChangeTheNameNoteAndPlace()
    {
        await CreateAsync("Chip");
        var barclays = await CreateAsync("Barclays");

        var updated = await Client.PutAsJsonAsync($"{LinesUrl}/{barclays.Id}", UpdateRequest("Barclays ISA", "Joint"));
        var moved = await MoveAsync(barclays.Id, "Up");

        using (new AssertionScope())
        {
            updated.StatusCode.Should().Be(HttpStatusCode.OK);
            moved.StatusCode.Should().Be(HttpStatusCode.OK);
            var lines = await GetLinesAsync();
            lines.Select(line => line.Name).Should().Equal("Barclays ISA", "Chip");
            lines[0].Note.Should().Be("Joint");
        }
    }

    [Fact]
    public async Task MoveAssetLine_PastTheEdge_ReturnsOkAndChangesNothing()
    {
        var chip = await CreateAsync("Chip");
        await CreateAsync("Barclays");

        var response = await MoveAsync(chip.Id, "Up");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetLinesAsync()).Select(line => line.Name).Should().Equal("Chip", "Barclays");
    }

    [Fact]
    public async Task MoveAssetLine_UnknownDirection_ReturnsBadRequest()
    {
        var chip = await CreateAsync("Chip");

        var response = await MoveAsync(chip.Id, "Sideways");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateAssetLine_InvalidOrDuplicate_IsRefused()
    {
        await CreateAsync("Chip");
        var barclays = await CreateAsync("Barclays");

        var invalid = await Client.PutAsJsonAsync($"{LinesUrl}/{barclays.Id}", UpdateRequest(" "));
        var duplicate = await Client.PutAsJsonAsync($"{LinesUrl}/{barclays.Id}", UpdateRequest("chip"));

        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    [Trait("AC", "P78-F01-asset-lines-05")]
    public async Task DeleteAssetLine_RemovesIt()
    {
        var chip = await CreateAsync("Chip");

        var response = await Client.DeleteAsync($"{LinesUrl}/{chip.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetLinesAsync()).Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P78-F01-asset-lines-06")]
    public async Task UpdateAssetLine_DeactivatesAndReactivatesTheLine()
    {
        var chip = await CreateAsync("Chip");

        await Client.PutAsJsonAsync($"{LinesUrl}/{chip.Id}", UpdateRequest("Chip", isActive: false));
        var deactivated = await GetLinesAsync();
        await Client.PutAsJsonAsync($"{LinesUrl}/{chip.Id}", UpdateRequest("Chip", isActive: true));
        var reactivated = await GetLinesAsync();

        deactivated.Should().ContainSingle().Which.IsActive.Should().BeFalse();
        reactivated.Should().ContainSingle().Which.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task UnknownLine_ReturnsNotFound()
    {
        var id = Guid.NewGuid();

        var updated = await Client.PutAsJsonAsync($"{LinesUrl}/{id}", UpdateRequest("Chip"));
        var moved = await MoveAsync(id, "Up");
        var deleted = await Client.DeleteAsync($"{LinesUrl}/{id}");

        using (new AssertionScope())
        {
            updated.StatusCode.Should().Be(HttpStatusCode.NotFound);
            moved.StatusCode.Should().Be(HttpStatusCode.NotFound);
            deleted.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }

    private async Task<List<AssetLineDTO>> GetLinesAsync() =>
        (await Client.GetFromJsonAsync<List<AssetLineDTO>>(LinesUrl))!;

    private async Task<AssetLineDTO> CreateAsync(string name, string section = "UnitedKingdom", string? note = null)
    {
        var response = await Client.PostAsJsonAsync(LinesUrl, CreateRequest(name, section, note: note));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AssetLineDTO>())!;
    }

    private Task<HttpResponseMessage> MoveAsync(Guid id, string direction) =>
        Client.PostAsJsonAsync($"{LinesUrl}/{id}/move", new AssetLineMoveDTO { Direction = direction });

    private static AssetLineCreateDTO CreateRequest(
        string name, string section = "UnitedKingdom", string currency = "GBP", string? note = null) =>
        new() { Name = name, Section = section, Currency = currency, Note = note, IsActive = true };

    private static AssetLineUpdateDTO UpdateRequest(string name, string? note = null, bool isActive = true) =>
        new() { Name = name, Section = "UnitedKingdom", Currency = "GBP", Note = note, IsActive = isActive };
}
