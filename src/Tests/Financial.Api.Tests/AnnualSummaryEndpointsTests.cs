using Financial.CashFlow.Application.DTOs;
using Financial.TestUtilities;
using Microsoft.Extensions.Time.Testing;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class AnnualSummaryEndpointsTests : ApiEndpointTests
{
    private static readonly Guid BarclaysId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-100000000001");
    private static readonly Guid Trading212Id = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-100000000002");
    private static readonly Guid ChaseId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-100000000003");
    private static readonly Guid GleisonId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-000000000001");
    private static readonly Guid ArianaId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-000000000002");
    private static readonly Guid DividendoJurosId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-000000000004");
    private static readonly Guid MercadoId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-600000000008");
    private static readonly Guid InvestimentoId = Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-600000000013");

    [Fact]
    public async Task GetHistoricSummaryAverages_MergesIncomeIntoMatchingYearAndZeroFillsYearsWithoutIncome()
    {
        var pinnedNow = new DateTimeOffset(2026, 7, 15, 0, 0, 0, TimeSpan.Zero);
        var currentYear = pinnedNow.Year;
        var monthsToAverage = pinnedNow.Month - 1;
        var pastYear = currentYear - 1;

        await using var factory = new ApiTestFactory(timeProviderOverride: new FakeTimeProvider(pinnedNow));
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/v1/financial/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(pastYear, 6, 5),
            Description = "Past year groceries",
            Value = 120m,
            CategoryId = MercadoId,
            PaymentSourceBankId = BarclaysId,
            CreditCardId = null
        });
        await client.PostAsJsonAsync("/api/v1/financial/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(currentYear, 1, 5),
            Description = "January groceries",
            Value = 100m,
            CategoryId = MercadoId,
            PaymentSourceBankId = BarclaysId,
            CreditCardId = null
        });
        await client.PostAsJsonAsync("/api/v1/financial/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(currentYear, 3, 5),
            Description = "March groceries",
            Value = 50m,
            CategoryId = MercadoId,
            PaymentSourceBankId = BarclaysId,
            CreditCardId = null
        });
        await client.PostAsJsonAsync("/api/v1/financial/incomes", new IncomeCreateDTO
        {
            Date = new DateOnly(currentYear, 1, 1),
            IncomeSourceId = GleisonId,
            GrossValue = 3200m,
            NetValue = 2450m,
            BankId = BarclaysId
        });
        await client.PostAsJsonAsync("/api/v1/financial/incomes", new IncomeCreateDTO
        {
            Date = new DateOnly(currentYear, 1, 8),
            IncomeSourceId = ArianaId,
            GrossValue = 400m,
            NetValue = 350m,
            BankId = ChaseId
        });
        await client.PostAsJsonAsync("/api/v1/financial/incomes", new IncomeCreateDTO
        {
            Date = new DateOnly(currentYear, 3, 1),
            IncomeSourceId = DividendoJurosId,
            GrossValue = null,
            NetValue = 15.50m,
            BankId = Trading212Id
        });

        var response = await client.GetAsync($"/api/v1/financial/annual-summary/{currentYear}/historic-summary-averages");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<List<CategoryAnnualAverageDTO>>();
        result.Should().HaveCount(2);
        result![0].Year.Should().Be(currentYear);
        result[1].Year.Should().Be(pastYear);

        // Current year: Mercado's total (Jan 100 + Mar 50 = 150) divides by the completed months so
        // far this year (current month - 1), same divisor as income, giving 150/monthsToAverage = 25 -
        // not an average over only the months with a recorded entry.
        var expectedSalary = Math.Round(3600m / monthsToAverage, 2);
        var expectedSalaryAfterTaxes = Math.Round(2800m / monthsToAverage, 2);
        var expectedDividendoJuros = Math.Round(15.50m / monthsToAverage, 2);
        result[0].AnnualAverages.Should().ContainSingle(a => a.Category == "Mercado" && a.Value == 25m);
        result[0].AnnualAverages.Should().ContainSingle(a => a.Category == "Salary" && a.Value == expectedSalary);
        result[0].AnnualAverages.Should().ContainSingle(a => a.Category == "Salary after taxes" && a.Value == expectedSalaryAfterTaxes);
        result[0].AnnualAverages.Should().ContainSingle(a => a.Category == "Tax difference" && a.Value == expectedSalary - expectedSalaryAfterTaxes);
        result[0].AnnualAverages.Should().ContainSingle(a => a.Category == "Dividendo/Juros" && a.Value == expectedDividendoJuros);

        // Past year has expenses but no income, so its income rows are zero-filled rather than
        // omitted - mirroring how a category with no expenses that year still gets a zero row.
        // A full past year always divides by 12 regardless of how many months have a recorded entry:
        // 120 / 12 = 10, not 120 (the June value) as a per-active-month average would give.
        result[1].AnnualAverages.Should().ContainSingle(a => a.Category == "Mercado" && a.Value == 10m);
        result[1].AnnualAverages.Should().ContainSingle(a => a.Category == "Salary" && a.Value == 0m);
        result[1].AnnualAverages.Should().ContainSingle(a => a.Category == "Salary after taxes" && a.Value == 0m);
        result[1].AnnualAverages.Should().ContainSingle(a => a.Category == "Tax difference" && a.Value == 0m);
        result[1].AnnualAverages.Should().ContainSingle(a => a.Category == "Dividendo/Juros" && a.Value == 0m);
    }

    [Fact]
    public async Task GetCategoryTotals_ReturnsCombinedShapeWithComputedTotalDespesasAndResultado()
    {
        await Client.PostAsJsonAsync("/api/v1/financial/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(2026, 1, 5),
            Description = "January groceries",
            Value = 100m,
            CategoryId = MercadoId,
            PaymentSourceBankId = BarclaysId,
            CreditCardId = null
        });
        await Client.PostAsJsonAsync("/api/v1/financial/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(2026, 1, 5),
            Description = "January investing",
            Value = 30m,
            CategoryId = InvestimentoId,
            PaymentSourceBankId = BarclaysId,
            CreditCardId = null
        });
        await Client.PostAsJsonAsync("/api/v1/financial/incomes", new IncomeCreateDTO
        {
            Date = new DateOnly(2026, 1, 1),
            IncomeSourceId = GleisonId,
            GrossValue = 1000m,
            NetValue = 800m,
            BankId = BarclaysId
        });
        await Client.PostAsJsonAsync("/api/v1/financial/incomes", new IncomeCreateDTO
        {
            Date = new DateOnly(2026, 1, 1),
            IncomeSourceId = DividendoJurosId,
            GrossValue = null,
            NetValue = 20m,
            BankId = Trading212Id
        });

        var response = await Client.GetAsync("/api/v1/financial/annual-summary/2026/category-totals");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CategoryTotalsAnnualDTO>();
        result!.CategoryTotals.Should().HaveCount(14);
        result.IncomeSummary.SalaryAfterTaxesMonthly[0].Should().Be(800m);
        result.TotalDespesasMonthly[0].Should().Be(130m);
        result.TotalDespesasAnnualTotal.Should().Be(130m);
        // Resultado = SalaryAfterTaxes(800) - TotalDespesas(130) + Investimento(30) = 700, excluding Dividendo/Juros.
        result.ResultadoMonthly[0].Should().Be(700m);
        result.ResultadoAnnualTotal.Should().Be(700m);
    }

    [Fact]
    public async Task GetCategoryTotals_NoRecordedData_ReturnsAllZeroSeries()
    {
        var response = await Client.GetAsync("/api/v1/financial/annual-summary/2026/category-totals");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CategoryTotalsAnnualDTO>();
        result!.CategoryTotals.Should().OnlyContain(c => c.AnnualTotal == 0m);
        result.TotalDespesasMonthly.Should().OnlyContain(v => v == 0m);
        result.ResultadoMonthly.Should().OnlyContain(v => v == 0m);
    }

    [Fact]
    public async Task GetInvestmentAnnualResult_ReturnsOkMatchingSeededSnapshots()
    {
        var chaseSaveId = (await Client.GetFromJsonAsync<List<InvestmentAccountDTO>>("/api/v1/financial/investment-accounts"))!.Single(a => a.Name == "ChaseSave").Id;
        await Client.PutAsJsonAsync($"/api/v1/financial/investment-snapshots/2026/1/accounts/{chaseSaveId}", new InvestmentSnapshotValueUpdateDTO { Value = 1000m });
        await Client.PutAsJsonAsync($"/api/v1/financial/investment-snapshots/2026/2/accounts/{chaseSaveId}", new InvestmentSnapshotValueUpdateDTO { Value = 1200m });

        var response = await Client.GetAsync("/api/v1/financial/annual-summary/2026/investment-annual-result");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<InvestmentAnnualResultDTO>();
        result!.Accounts.Should().HaveCount(11);
        var chaseSave = result.Accounts.Single(a => a.Account == "ChaseSave");
        chaseSave.MonthlyValues[0].Should().Be(1000m);
        chaseSave.MonthlyValues[1].Should().Be(1200m);
        chaseSave.MonthlyDiffs[0].Should().BeNull();
        chaseSave.MonthlyDiffs[1].Should().Be(200m);
        result.NetPosition.MonthlyValues[0].Should().Be(1000m);
        result.NetPosition.FullYearNetChange.Should().Be(-1000m);
    }

    [Fact]
    public async Task GetInvestmentAnnualResult_NoData_ReturnsEmptyAccountsArray()
    {
        var pastYear = TestClock.Today.Year - 5;

        var response = await Client.GetAsync($"/api/v1/financial/annual-summary/{pastYear}/investment-annual-result");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<InvestmentAnnualResultDTO>();
        result!.Accounts.Should().BeEmpty();
        result.NetPosition.MonthlyValues.Should().OnlyContain(v => v == 0m);
    }

    [Fact]
    [Trait("AC", "P78-CF-cross-feature-02")]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-01")]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-03")]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-04")]
    public async Task GetAssetRecordComparison_ShowsTheSavedRecordsUpToTheYearWithTotalsAndChanges()
    {
        var chip = await AddAssetLineAsync("Chip", "UnitedKingdom");
        var cover = await AddAssetLineAsync("Cover", "LifeInsurance");
        await AddAssetRecordAsync(new DateOnly(2026, 1, 1), (chip, 100m), (cover, 328000m));
        await AddAssetRecordAsync(new DateOnly(2026, 7, 1), (chip, 90m));
        await AddAssetRecordAsync(new DateOnly(2027, 1, 1), (chip, 500m));

        var comparison = await GetAssetRecordComparisonAsync(2026);

        using (new AssertionScope())
        {
            comparison.Records.Select(record => record.Date).Should().Equal(new DateOnly(2026, 7, 1), new DateOnly(2026, 1, 1));
            comparison.HasLaterRecords.Should().BeTrue();
            comparison.Lines.Select(line => line.Name).Should().Equal("Chip", "Cover");
            Figures(comparison.Lines[0].Figures).Should().Equal((90m, -10m), (100m, null));
            Figures(comparison.Lines[1].Figures).Should().Equal((null, null), (328000m, null));
            comparison.Totals.Select(total => total.Section).Should().Equal("Brazil", "UnitedKingdom");
            Figures(comparison.Totals[1].Figures).Should().Equal((90m, -10m), (100m, null));
        }
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-06")]
    public async Task GetAssetRecordComparison_SavesNothing_AndTheDataFileHoldsNoTotalOrPercentage()
    {
        var chip = await AddAssetLineAsync("Chip", "UnitedKingdom");
        await AddAssetRecordAsync(new DateOnly(2026, 1, 1), (chip, 100m));
        await AddAssetRecordAsync(new DateOnly(2026, 7, 1), (chip, 90m));
        var saved = SavedCashFlowData();

        await GetAssetRecordComparisonAsync(2026);

        using var data = JsonDocument.Parse(SavedCashFlowData());
        using (new AssertionScope())
        {
            SavedCashFlowData().Should().Be(saved);
            var record = data.RootElement.GetProperty("AssetRecords")[0];
            record.EnumerateObject().Select(property => property.Name).Should().Equal("Id", "Date", "Values");
            record.GetProperty("Values")[0].EnumerateObject().Select(property => property.Name).Should().Equal("AssetLineId", "Value");
        }
    }

    [Fact]
    [Trait("AC", "P78-F03-records-tab-in-annual-summary-08")]
    public async Task GetAssetRecordComparison_TellsNoRecordsAtAllFromNoneUpToTheYear()
    {
        var chip = await AddAssetLineAsync("Chip", "UnitedKingdom");
        var withoutRecords = await GetAssetRecordComparisonAsync(2026);
        await AddAssetRecordAsync(new DateOnly(2026, 1, 1), (chip, 100m));

        var beforeTheFirst = await GetAssetRecordComparisonAsync(2025);

        using (new AssertionScope())
        {
            withoutRecords.Records.Should().BeEmpty();
            withoutRecords.HasLaterRecords.Should().BeFalse();
            beforeTheFirst.Records.Should().BeEmpty();
            beforeTheFirst.HasLaterRecords.Should().BeTrue();
        }
    }

    private static IEnumerable<(decimal?, decimal?)> Figures(IEnumerable<AssetFigureDTO> figures) =>
        figures.Select(figure => (figure.Amount, figure.ChangePercent));

    private async Task<AssetRecordComparisonDTO> GetAssetRecordComparisonAsync(int year) =>
        (await Client.GetFromJsonAsync<AssetRecordComparisonDTO>($"{Api}/annual-summary/{year}/asset-records"))!;

    private async Task<Guid> AddAssetLineAsync(string name, string section)
    {
        var response = await Client.PostAsJsonAsync(
            $"{Api}/asset-lines", new AssetLineCreateDTO { Name = name, Section = section, Currency = "GBP", IsActive = true });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AssetLineDTO>())!.Id;
    }

    private async Task AddAssetRecordAsync(DateOnly date, params (Guid LineId, decimal Value)[] values)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/asset-records", new AssetRecordSaveDTO
        {
            Date = date,
            Values = values.Select(value => new AssetRecordValueDTO { AssetLineId = value.LineId, Value = value.Value }).ToList()
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
