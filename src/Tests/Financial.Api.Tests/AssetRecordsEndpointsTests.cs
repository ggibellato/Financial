using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Net;
using System.Net.Http.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class AssetRecordsEndpointsTests : ApiEndpointTests
{
    private const string RecordsUrl = $"{Api}/asset-records";
    private const string LinesUrl = $"{Api}/asset-lines";

    [Fact]
    [Trait("AC", "P78-CF-cross-feature-01")]
    public async Task GetNewAssetRecord_ShowsAnAddedLineInItsSectionAndOrder()
    {
        await AddLineAsync("Cover", "LifeInsurance");
        await AddLineAsync("Chip");
        await AddLineAsync("Barclays");

        var record = await Client.GetFromJsonAsync<AssetRecordDTO>($"{RecordsUrl}/new");

        record!.Id.Should().BeNull();
        record.Lines.Select(line => (line.Section, line.Name)).Should().Equal(
            ("UnitedKingdom", "Chip"), ("UnitedKingdom", "Barclays"), ("LifeInsurance", "Cover"));
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-12")]
    public async Task GetNewAssetRecord_StartsWithTheValuesOfTheNewestRecord()
    {
        var chip = await AddLineAsync("Chip");
        await AddLineAsync("Barclays");
        await CreateAsync("2027-01-01", (chip.Id, 20m));
        await CreateAsync("2026-07-01", (chip.Id, 10m));

        var record = await Client.GetFromJsonAsync<AssetRecordDTO>($"{RecordsUrl}/new");

        record!.Id.Should().BeNull();
        record.Date.Should().BeNull();
        record.Lines.Select(line => line.Value).Should().Equal(20m, null);
    }

    [Theory]
    [Trait("AC", "P78-F02-asset-records-01")]
    [InlineData("1999-01-01")]
    [InlineData("2090-12-31")]
    public async Task CreateAssetRecord_ForAnyDate_StoresTheValueOrNoValueOfEachLine(string date)
    {
        var chip = await AddLineAsync("Chip");
        await AddLineAsync("Barclays");

        var created = await CreateAsync(date, (chip.Id, 65143.03m));

        using (new AssertionScope())
        {
            created.Date.Should().Be(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture));
            (await GetAsync(created.Id!.Value)).Lines.Select(line => line.Value).Should().Equal(65143.03m, null);
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-02")]
    public async Task CreateOrUpdateAssetRecord_ForADateWithARecord_IsRefusedWithItsMessage()
    {
        var chip = await AddLineAsync("Chip");
        await CreateAsync("2027-01-01", (chip.Id, 1m));
        var july = await CreateAsync("2026-07-01", (chip.Id, 1m));

        var created = await Client.PostAsJsonAsync(RecordsUrl, Request("2027-01-01", (chip.Id, 2m)));
        var updated = await Client.PutAsJsonAsync($"{RecordsUrl}/{july.Id}", Request("2027-01-01", (chip.Id, 2m)));

        using (new AssertionScope())
        {
            await ShouldBeProblemAsync(created, HttpStatusCode.Conflict, "There is already a record for 1 Jan 2027. Open it or choose another date.");
            updated.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await ListAsync()).Select(record => record.Date).Should().Equal(new DateOnly(2027, 1, 1), new DateOnly(2026, 7, 1));
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-03")]
    public async Task CreateAssetRecord_ZeroIsAValue_AndARecordWithoutValuesIsRefused()
    {
        var chip = await AddLineAsync("Chip");
        await AddLineAsync("Barclays");

        var record = await CreateAsync("2026-07-01", (chip.Id, 0m));
        var empty = await Client.PostAsJsonAsync(RecordsUrl, Request("2027-01-01"));

        using (new AssertionScope())
        {
            record.Lines.Select(line => line.Value).Should().Equal(0m, null);
            await ShouldBeProblemAsync(empty, HttpStatusCode.BadRequest, "Enter at least one value.");
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-04")]
    public async Task CreateAssetRecord_AcceptsANegativeValue_AndRefusesTextAndExtraDecimals()
    {
        var chip = await AddLineAsync("Chip");

        var record = await CreateAsync("2026-07-01", (chip.Id, -10.5m));
        var text = await Client.PostAsJsonAsync(RecordsUrl, new { date = "2027-01-01", values = new[] { new { assetLineId = chip.Id, value = "abc" } } });
        var decimals = await Client.PostAsJsonAsync(RecordsUrl, Request("2027-01-01", (chip.Id, 1.005m)));

        using (new AssertionScope())
        {
            record.Lines.Single().Value.Should().Be(-10.5m);
            text.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            decimals.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-05")]
    public async Task SavedValues_StayTheSameAfterAnAccountBalanceAndTheLineChange()
    {
        var accounts = await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts");
        var bank = accounts!.First(account => account.TemplateName == "Bank" && account.IsActive);
        var chip = await AddLineAsync("Chip");
        var record = await CreateAsync("2026-07-01", (chip.Id, 500m));

        var adjusted = await Client.PostAsJsonAsync(
            $"{Api}/accounts/{bank.Id}/adjustments", new { date = "2026-07-01", targetBalance = 9999m, note = "Test" });
        var renamed = await PutLineAsync(chip.Id, "Chip ISA", note: "Changed");

        using (new AssertionScope())
        {
            adjusted.IsSuccessStatusCode.Should().BeTrue();
            renamed.StatusCode.Should().Be(HttpStatusCode.OK);
            var line = (await GetAsync(record.Id!.Value)).Lines.Single();
            line.Name.Should().Be("Chip ISA");
            line.Value.Should().Be(500m);
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-06")]
    public async Task ADeactivatedLine_KeepsItsValueInItsRecordOnly()
    {
        var chip = await AddLineAsync("Chip");
        var barclays = await AddLineAsync("Barclays");
        var july = await CreateAsync("2026-07-01", (chip.Id, 500m), (barclays.Id, 1m));
        var january = await CreateAsync("2026-01-01", (barclays.Id, 1m));
        await PutLineAsync(chip.Id, "Chip", isActive: false);

        var changed = await Client.PutAsJsonAsync($"{RecordsUrl}/{july.Id}", Request("2026-07-01", (chip.Id, 600m), (barclays.Id, 1m)));
        var refused = await Client.PutAsJsonAsync($"{RecordsUrl}/{january.Id}", Request("2026-01-01", (chip.Id, 1m)));

        using (new AssertionScope())
        {
            changed.StatusCode.Should().Be(HttpStatusCode.OK);
            (await GetAsync(july.Id!.Value)).Lines.Select(line => (line.Name, line.IsActive, line.Value)).Should().Equal(("Chip", false, 600m), ("Barclays", true, 1m));
            (await GetAsync(january.Id!.Value)).Lines.Select(line => line.Name).Should().Equal("Barclays");
            (await Client.GetFromJsonAsync<AssetRecordDTO>($"{RecordsUrl}/new"))!.Lines.Select(line => line.Name).Should().Equal("Barclays");
            await ShouldBeProblemAsync(refused, HttpStatusCode.BadRequest, "This line is inactive and has no value in this record.");
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-07")]
    public async Task UpdateAndDeleteAssetRecord_ChangeTheDateAndValuesAndRemoveIt()
    {
        var chip = await AddLineAsync("Chip");
        var record = await CreateAsync("2026-07-01", (chip.Id, 1m));

        var updated = await Client.PutAsJsonAsync($"{RecordsUrl}/{record.Id}", Request("2026-07-02", (chip.Id, 2m)));
        var afterUpdate = await GetAsync(record.Id!.Value);
        var deleted = await Client.DeleteAsync($"{RecordsUrl}/{record.Id}");

        using (new AssertionScope())
        {
            updated.StatusCode.Should().Be(HttpStatusCode.OK);
            afterUpdate.Date.Should().Be(new DateOnly(2026, 7, 2));
            afterUpdate.Lines.Single().Value.Should().Be(2m);
            deleted.StatusCode.Should().Be(HttpStatusCode.OK);
            (await ListAsync()).Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-08")]
    public async Task ReadingRecords_SavesNothing()
    {
        var chip = await AddLineAsync("Chip");
        var record = await CreateAsync("2026-07-01", (chip.Id, 1m));
        var saved = SavedCashFlowData();

        await ListAsync();
        await GetAsync(record.Id!.Value);
        await Client.GetAsync($"{RecordsUrl}/new");

        SavedCashFlowData().Should().Be(saved);
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-10")]
    public async Task ALineWithAValue_CantBeDeletedNorChangeSectionOrCurrency()
    {
        var chip = await AddLineAsync("Chip");
        await CreateAsync("2026-07-01", (chip.Id, 1m));

        var deleted = await Client.DeleteAsync($"{LinesUrl}/{chip.Id}");
        var moved = await PutLineAsync(chip.Id, "Chip", section: "LifeInsurance");

        using (new AssertionScope())
        {
            await ShouldBeProblemAsync(deleted, HttpStatusCode.Conflict, "This line has values in saved records. Deactivate it instead.");
            await ShouldBeProblemAsync(moved, HttpStatusCode.BadRequest, "The section and currency can't change after a value was saved.");
            (await Client.GetFromJsonAsync<List<AssetLineDTO>>(LinesUrl))!.Single().HasValues.Should().BeTrue();
        }
    }

    [Fact]
    [Trait("AC", "P78-F02-asset-records-11")]
    public async Task GetAssetRecord_TotalsAreTheSumOfTheValuesInTheSection()
    {
        var chip = await AddLineAsync("Chip");
        var barclays = await AddLineAsync("Barclays");
        await AddLineAsync("Empty");
        var cover = await AddLineAsync("Cover", "LifeInsurance");

        var record = await CreateAsync("2026-07-01", (chip.Id, 100.10m), (barclays.Id, -30m), (cover.Id, 328000m));

        record.Totals.Select(total => (total.Section, total.Total)).Should().Equal(("Brazil", null), ("UnitedKingdom", 70.10m));
    }

    [Fact]
    public async Task UnknownRecord_ReturnsNotFound()
    {
        var chip = await AddLineAsync("Chip");
        var url = $"{RecordsUrl}/{Guid.NewGuid()}";

        (await Client.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Client.PutAsJsonAsync(url, Request("2026-07-01", (chip.Id, 1m)))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Client.DeleteAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<AssetLineDTO> AddLineAsync(string name, string section = "UnitedKingdom")
    {
        var response = await Client.PostAsJsonAsync(
            LinesUrl, new AssetLineCreateDTO { Name = name, Section = section, Currency = "GBP", IsActive = true });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AssetLineDTO>())!;
    }

    private Task<HttpResponseMessage> PutLineAsync(
        Guid id, string name, string section = "UnitedKingdom", string? note = null, bool isActive = true) =>
        Client.PutAsJsonAsync(
            $"{LinesUrl}/{id}", new AssetLineUpdateDTO { Name = name, Section = section, Currency = "GBP", Note = note, IsActive = isActive });

    private async Task<AssetRecordDTO> CreateAsync(string date, params (Guid LineId, decimal Value)[] values)
    {
        var response = await Client.PostAsJsonAsync(RecordsUrl, Request(date, values));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AssetRecordDTO>())!;
    }

    private async Task<AssetRecordDTO> GetAsync(Guid id) => (await Client.GetFromJsonAsync<AssetRecordDTO>($"{RecordsUrl}/{id}"))!;

    private async Task<List<AssetRecordSummaryDTO>> ListAsync() => (await Client.GetFromJsonAsync<List<AssetRecordSummaryDTO>>(RecordsUrl))!;

    private static AssetRecordSaveDTO Request(string date, params (Guid LineId, decimal Value)[] values) => new()
    {
        Date = DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture),
        Values = values.Select(value => new AssetRecordValueDTO { AssetLineId = value.LineId, Value = value.Value }).ToList()
    };
}
