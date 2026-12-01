using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class AssetEndpointsTests : ApiEndpointTests
{
    [Fact]
    public async Task GetAssetDetails_ReturnsOk()
    {
        var response = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/BCIA11");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var asset = await response.Content.ReadFromJsonAsync<AssetDetailsDTO>();
        asset.Should().NotBeNull();
        asset!.Name.Should().Be("BCIA11");
        asset.BrokerName.Should().Be("XPI");
        asset.PortfolioName.Should().Be("Default");
    }

    [Fact]
    public async Task GetAssetDetails_ScopeHistoric_ResolvesHistoricAsset()
    {
        var response = await Client.GetAsync("/api/v1/financial/assets/XPI/Uncategorized/CLOSEDASSET?scope=historic");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var asset = await response.Content.ReadFromJsonAsync<AssetDetailsDTO>();
        asset.Should().NotBeNull();
        asset!.Name.Should().Be("CLOSEDASSET");
        asset.PositionType.Should().Be(PositionType.Flat);
    }

    [Fact]
    public async Task GetAssetDetails_ScopeActive_HistoricAssetNotFound()
    {
        var response = await Client.GetAsync("/api/v1/financial/assets/XPI/Uncategorized/CLOSEDASSET?scope=active");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetOpenLots_ReturnsOkWithTheAssetsOpenLots()
    {
        var response = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/BCIA11/open-lots");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var openLots = await response.Content.ReadFromJsonAsync<List<OpenLotDTO>>();
        openLots.Should().NotBeNull();
    }

    [Fact]
    public async Task GetOpenLots_UnknownAsset_ReturnsNotFound()
    {
        var response = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/UNKNOWNASSET/open-lots");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MoveAsset_ToAPortfolioThatDoesNotExist_CreatesItAndMovesTheAsset()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", MoveRequest(destination: "ISA"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var moved = await response.Content.ReadFromJsonAsync<AssetDetailsDTO>();
        moved!.PortfolioName.Should().Be("ISA");

        var atDestination = await Client.GetAsync("/api/v1/financial/assets/XPI/ISA/BCIA11");
        atDestination.StatusCode.Should().Be(HttpStatusCode.OK);

        var gone = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/BCIA11");
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MoveAsset_ToAnExistingPortfolio_MovesTheAsset()
    {
        // "Default" still exists after the first move, so moving back exercises the existing-destination path.
        await Client.PostAsJsonAsync("/api/v1/financial/assets/move", MoveRequest(destination: "ISA"));

        var response = await Client.PostAsJsonAsync(
            "/api/v1/financial/assets/move",
            MoveRequest(source: "ISA", destination: "Default"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var back = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/BCIA11");
        back.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MoveAsset_LeavesEveryFigureExactlyAsItWas()
    {
        var before = await Client.GetFromJsonAsync<AssetDetailsDTO>("/api/v1/financial/assets/XPI/Default/BCIA11");

        await Client.PostAsJsonAsync("/api/v1/financial/assets/move", MoveRequest(destination: "ISA"));

        var after = await Client.GetFromJsonAsync<AssetDetailsDTO>("/api/v1/financial/assets/XPI/ISA/BCIA11");

        using (new AssertionScope())
        {
            after!.Quantity.Should().Be(before!.Quantity);
            after.AveragePrice.Should().Be(before.AveragePrice);
            after.Transactions.Should().HaveCount(before.Transactions.Count);
            after.Credits.Should().HaveCount(before.Credits.Count);
            after.ISIN.Should().Be(before.ISIN);
            after.Ticker.Should().Be(before.Ticker);
        }
    }

    [Fact]
    public async Task MoveAsset_ReturnsTheMovedAssetInTheShapeTheFrontendReads()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", MoveRequest(destination: "ISA"));

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        using (new AssertionScope())
        {
            doc.RootElement.GetProperty("name").GetString().Should().Be("BCIA11");
            doc.RootElement.GetProperty("portfolioName").GetString().Should().Be("ISA");
        }
    }

    [Fact]
    public async Task MoveAsset_ToTheSamePortfolio_ReturnsConflictExplainingWhy()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", MoveRequest(destination: "Default"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("detail").GetString().Should().Contain("Default");
    }

    [Fact]
    public async Task UpdateAsset_WithAnUnknownPickSource_ReturnsBadRequestNamingTheAllowedValues()
    {
        var response = await Client.PutAsJsonAsync(
            "/api/v1/financial/assets/XPI/Default/BCIA11",
            new AssetAdminUpdateDTO { Name = "BCIA11", PickSource = "Friend" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("detail").GetString().Should().Be("Pick source must be Recommended or MyChoice.");
    }

    [Fact]
    public async Task UpdateAsset_WithSegmentAndPickSource_ReturnsThemOnTheAssetList()
    {
        var response = await Client.PutAsJsonAsync(
            "/api/v1/financial/assets/XPI/Default/BCIA11",
            new AssetAdminUpdateDTO { Name = "BCIA11", Class = GlobalAssetClass.RealEstate, Segment = "Logistics", PickSource = "Recommended" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var assets = await Client.GetFromJsonAsync<List<AssetAdminDTO>>("/api/v1/financial/assets");
        var updated = assets!.Single(a => a.Name == "BCIA11" && a.BrokerStatus == "Active");
        updated.Segment.Should().Be("Logistics");
        updated.PickSource.Should().Be(PickSource.Recommended);
    }

    [Fact]
    public async Task MoveAsset_WithABlankDestinationName_ReturnsBadRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", MoveRequest(destination: "   "));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MoveAsset_WithAnUnknownAsset_ReturnsNotFoundAndCreatesNoPortfolio()
    {
        var request = MoveRequest(destination: "ISA");
        request.AssetName = "NOSUCHASSET";

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var tree = await Client.GetStringAsync("/api/v1/financial/navigation/tree");
        tree.Should().NotContain("ISA", "a refused move must not leave a portfolio behind");
    }

    [Fact]
    public async Task MoveAsset_WithAnUnknownBroker_ReturnsNotFound()
    {
        var request = MoveRequest(destination: "ISA");
        request.BrokerName = "NoSuchBroker";

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MoveAsset_WithinHistoric_MovesTheAsset()
    {
        var request = MoveRequest(source: "Uncategorized", destination: "Closed 2024");
        request.AssetName = "CLOSEDASSET";
        request.Scope = "historic";

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/move", request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var moved = await Client.GetAsync("/api/v1/financial/assets/XPI/Closed%202024/CLOSEDASSET?scope=historic");
        moved.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ArchiveAsset_WithAClosedAsset_MovesItIntoHistoric()
    {
        // CLOSEDASSET already lives in Historic in the seed, so close out the Active one first.
        await CloseOutActiveAssetAsync();

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", ArchiveRequest("Closed 2024"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var archived = await response.Content.ReadFromJsonAsync<AssetDetailsDTO>();
        archived!.PortfolioName.Should().Be("Closed 2024");

        var inHistoric = await Client.GetAsync("/api/v1/financial/assets/XPI/Closed%202024/BCIA11?scope=historic");
        inHistoric.StatusCode.Should().Be(HttpStatusCode.OK);

        var goneFromActive = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/BCIA11");
        goneFromActive.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ArchiveAsset_KeepsTheClosedPositionsRecord()
    {
        await CloseOutActiveAssetAsync();
        var before = await Client.GetFromJsonAsync<AssetDetailsDTO>("/api/v1/financial/assets/XPI/Default/BCIA11");

        await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", ArchiveRequest("Closed 2024"));

        var after = await Client.GetFromJsonAsync<AssetDetailsDTO>("/api/v1/financial/assets/XPI/Closed%202024/BCIA11?scope=historic");
        using (new AssertionScope())
        {
            after!.Transactions.Should().HaveCount(before!.Transactions.Count);
            after.Credits.Should().HaveCount(before.Credits.Count);
            after.RealisedGainLoss.Should().Be(before.RealisedGainLoss);
            after.Quantity.Should().Be(0);
        }
    }

    [Fact]
    public async Task ArchiveAsset_WhileTheAssetStillHoldsAPosition_ReturnsConflictExplainingWhy()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", ArchiveRequest("Closed 2024"));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("detail").GetString().Should().Contain("fully closed");
    }

    [Fact]
    public async Task ArchiveAsset_WithAnUnknownAsset_ReturnsNotFound()
    {
        var request = ArchiveRequest("Closed 2024");
        request.AssetName = "NOSUCHASSET";

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ArchiveAsset_WithABlankDestinationName_ReturnsBadRequest()
    {
        await CloseOutActiveAssetAsync();

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", ArchiveRequest("   "));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetAssets_ReturnsAcrossActiveAndHistoricBrokers()
    {
        var response = await Client.GetAsync("/api/v1/financial/assets");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var assets = await response.Content.ReadFromJsonAsync<List<AssetAdminDTO>>();
        assets.Should().Contain(a => a.Name == "BCIA11" && a.BrokerStatus == "Active");
        assets.Should().Contain(a => a.Name == "CLOSEDASSET" && a.BrokerStatus == "Historic");
    }

    [Fact]
    public async Task CreateAsset_UnderActiveBrokerPortfolio_SucceedsWithZeroQuantity()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "NEWASSET",
            ISIN = "US0378331005",
            Ticker = "NEW"
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var created = await response.Content.ReadFromJsonAsync<AssetAdminDTO>();
        created!.Quantity.Should().Be(0);

        var atNode = await Client.GetAsync("/api/v1/financial/assets/XPI/Default/NEWASSET");
        atNode.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("BCIA11")]
    [InlineData("bcia11")]
    public async Task CreateAsset_DuplicateNameInAnyCaseInPortfolio_ReturnsConflict(string name)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = name
        });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("\"code\":\"duplicateName\"");
    }

    [Fact]
    public async Task CreateAsset_PortfolioBelongingToADifferentBroker_ReturnsNotFound()
    {
        // "Default" exists under XPI, not under a broker named "NoSuchBroker" — proves F04's create is
        // scoped to the (Broker, Portfolio) pair, not just any portfolio name anywhere.
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = "NoSuchBroker",
            PortfolioName = "Default",
            Name = "NEWASSET"
        });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateAsset_UnderAPortfolioCreatedViaF03_SucceedsScopedToItsParentBroker()
    {
        // Cross-feature: a Portfolio created via F03 (under an Active Broker) must be selectable as
        // the parent Portfolio when creating an Asset via F04, scoped correctly to its parent Broker.
        await Client.PostAsJsonAsync("/api/v1/financial/portfolios", new { BrokerName = "XPI", Name = "Cross-Feature Portfolio" });

        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Cross-Feature Portfolio",
            Name = "CROSSASSET"
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var created = await response.Content.ReadFromJsonAsync<AssetAdminDTO>();
        created!.PortfolioName.Should().Be("Cross-Feature Portfolio");
    }

    [Fact]
    public async Task DeletePortfolio_HoldingAnAssetCreatedViaF04_IsBlockedUntilTheAssetIsRemoved()
    {
        // Cross-feature: a Portfolio that already holds an Asset (created via F04) cannot be deleted
        // from F03 until that Asset is removed/archived.
        await Client.PostAsJsonAsync("/api/v1/financial/portfolios", new { BrokerName = "XPI", Name = "Cross-Feature Portfolio 2" });
        await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Cross-Feature Portfolio 2",
            Name = "CROSSASSET2"
        });

        var deleteBlocked = await Client.DeleteAsync("/api/v1/financial/portfolios/XPI/Cross-Feature%20Portfolio%202");
        deleteBlocked.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", new ArchiveAssetRequestDTO
        {
            BrokerName = "XPI",
            SourcePortfolioName = "Cross-Feature Portfolio 2",
            AssetName = "CROSSASSET2",
            DestinationPortfolioName = "Cross-Feature Portfolio 2"
        });

        var deleteAfterArchive = await Client.DeleteAsync("/api/v1/financial/portfolios/XPI/Cross-Feature%20Portfolio%202");
        deleteAfterArchive.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task CreateAsset_InvalidIsinFormat_ReturnsBadRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            Name = "BADISIN",
            ISIN = "NOT-AN-ISIN"
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateAsset_ExistingAsset_PersistsIdentityChangeRegardlessOfHistory()
    {
        var response = await Client.PutAsJsonAsync("/api/v1/financial/assets/XPI/Default/BCIA11", new AssetAdminUpdateDTO
        {
            Name = "BCIA11",
            ISIN = "GB0002374006",
            Exchange = "LSE",
            Ticker = "BCIA11",
            Country = CountryCode.UK,
            Class = GlobalAssetClass.Equity
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var updated = await Client.GetFromJsonAsync<AssetDetailsDTO>("/api/v1/financial/assets/XPI/Default/BCIA11");
        updated!.ISIN.Should().Be("GB0002374006");
        updated.Class.Should().Be(GlobalAssetClass.Equity);
    }

    /// <summary>Sells the whole Active position so the asset becomes archivable.</summary>
    private async Task CloseOutActiveAssetAsync()
    {
        var asset = await Client.GetFromJsonAsync<AssetDetailsDTO>("/api/v1/financial/assets/XPI/Default/BCIA11");

        var sell = await Client.PostAsJsonAsync("/api/v1/financial/transactions", new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "BCIA11",
            Date = new DateTime(2024, 12, 1),
            Type = "Sell",
            Quantity = asset!.Quantity!.Value,
            UnitPrice = 10m,
            Fees = 0m
        });
        sell.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static ArchiveAssetRequestDTO ArchiveRequest(string destination) => new()
    {
        BrokerName = "XPI",
        SourcePortfolioName = "Default",
        AssetName = "BCIA11",
        DestinationPortfolioName = destination
    };

    private static MoveAssetRequestDTO MoveRequest(string source = "Default", string destination = "ISA") => new()
    {
        BrokerName = "XPI",
        Scope = "active",
        SourcePortfolioName = source,
        AssetName = "BCIA11",
        DestinationPortfolioName = destination
    };
}
