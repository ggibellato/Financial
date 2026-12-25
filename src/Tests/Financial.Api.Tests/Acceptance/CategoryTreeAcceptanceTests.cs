using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CategoryTreeAcceptanceTests : ApiEndpointTests
{
    private const string BarclaysId = "ca7e0000-0000-0000-0000-000000000001";
    private const string GleisonId = "ca7e0000-0000-0000-0000-000000000011";
    private const string ClothesId = "ca7e0000-0000-0000-0000-000000000012";
    private const string RetiredId = "ca7e0000-0000-0000-0000-000000000013";
    private const string RetiredChildId = "ca7e0000-0000-0000-0000-000000000014";
    private const string DizimoId = "ca7e0000-0000-0000-0000-000000000015";
    private const string OfferId = "ca7e0000-0000-0000-0000-000000000016";
    private const string InvestimentoId = "ca7e0000-0000-0000-0000-000000000017";
    private const string FundsId = "ca7e0000-0000-0000-0000-000000000018";

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false } }
          ],
          "Categories": [
            { "Id": "{{ClothesId}}", "Name": "Clothes", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{GleisonId}}" },
            { "Id": "{{GleisonId}}", "Name": "Gleison", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{RetiredId}}", "Name": "Retired", "Active": false, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{RetiredChildId}}", "Name": "Kids", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{RetiredId}}" },
            { "Id": "{{DizimoId}}", "Name": "Dizimo", "Active": true, "IsInvestment": false, "IsTithe": true },
            { "Id": "{{OfferId}}", "Name": "Offer", "Active": true, "IsInvestment": false, "IsTithe": true, "ParentId": "{{DizimoId}}" },
            { "Id": "{{InvestimentoId}}", "Name": "Investimento", "Active": true, "IsInvestment": true, "IsTithe": false },
            { "Id": "{{FundsId}}", "Name": "Funds", "Active": true, "IsInvestment": true, "IsTithe": false, "ParentId": "{{InvestimentoId}}" }
          ],
          "Version": 5
        }
        """;

    public CategoryTreeAcceptanceTests()
        : base(timeProvider: TestClock.At(TestClock.MidOctober))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-09")]
    public async Task PostExpense_OnAParentWithSubLevelsAndOnASubLevel_AreBothSaved()
    {
        var onParent = await Client.PostAsJsonAsync($"{Api}/expenses", BankExpense(GleisonId, 40m));
        var onSubLevel = await Client.PostAsJsonAsync($"{Api}/expenses", BankExpense(ClothesId, 150m));

        using (new AssertionScope())
        {
            onParent.StatusCode.Should().Be(HttpStatusCode.OK);
            onSubLevel.StatusCode.Should().Be(HttpStatusCode.OK);
            (await onSubLevel.Content.ReadFromJsonAsync<ExpenseDTO>())!.CategoryId.Should().Be(Guid.Parse(ClothesId));
            SavedCashFlowData().Should().Contain($"\"CategoryId\":\"{ClothesId}\"").And.Contain($"\"CategoryId\":\"{GleisonId}\"");
        }
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-10")]
    public async Task PostExpense_OnASubLevelOfAnInactiveCategory_Returns400WithTheInactiveMessage()
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", BankExpense(RetiredChildId, 25m));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "Category 'Kids' is inactive and cannot be used for new entries.");
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-11")]
    public async Task TitheMonth_ExpenseOnASubLevelOfDizimo_CountsAsTithePaid()
    {
        (await Client.PostAsJsonAsync($"{Api}/expenses", BankExpense(OfferId, 200m))).EnsureSuccessStatusCode();

        var summary = await Client.GetFromJsonAsync<TitheSummaryDTO>($"{Api}/tithe/month/2026/10");

        summary!.TithePaid.Should().Be(200m);
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-14")]
    public async Task Totals_ExpenseOnASubLevel_CountInItsTopLevelCategory()
    {
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2026, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2026, 9, 11)));
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2025, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2025, 9, 11)));

        var month = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/9/category-totals");
        var annual = await AnnualTotalsAsync();
        var historic = await Client.GetFromJsonAsync<List<CategoryAnnualAverageDTO>>($"{Api}/annual-summary/2026/historic-summary-averages");

        using (new AssertionScope())
        {
            month!.Select(t => (t.Path, t.TotalValue)).Should().Equal(("Gleison", 190m), ("Gleison › Clothes", 150m));
            annual.CategoryTotals.Single(c => c.Category == "Gleison").MonthlyTotals[8].Should().Be(190m);
            annual.CategoryTotals.Single(c => c.Path == "Gleison › Clothes").MonthlyTotals[8].Should().Be(150m);
            var averages2025 = historic!.Single(y => y.Year == 2025).AnnualAverages;
            averages2025.Single(a => a.Category == "Gleison").Value.Should().Be(15.83m);
            averages2025.Single(a => a.Path == "Gleison › Clothes").Value.Should().Be(12.50m);
        }
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-01")]
    public async Task MonthTotals_ThreeLevels_ReturnDirectAndTotalPerCategory()
    {
        var sportswearId = (await CreateAsync("Sportswear", Guid.Parse(ClothesId))).Id;
        await PostAsync(BankExpense(GleisonId, 40m));
        await PostAsync(BankExpense(ClothesId, 50m));
        await PostAsync(BankExpense(sportswearId.ToString(), 100m));

        var totals = await MonthTotalsAsync();

        totals.Should().BeEquivalentTo(
            new CategoryTotalDTO[]
            {
                new() { CategoryId = Guid.Parse(GleisonId), ParentId = null, Category = "Gleison", Path = "Gleison", DirectValue = 40m, TotalValue = 190m },
                new() { CategoryId = Guid.Parse(ClothesId), ParentId = Guid.Parse(GleisonId), Category = "Clothes", Path = "Gleison › Clothes", DirectValue = 50m, TotalValue = 150m },
                new() { CategoryId = sportswearId, ParentId = Guid.Parse(ClothesId), Category = "Sportswear", Path = "Gleison › Clothes › Sportswear", DirectValue = 100m, TotalValue = 100m }
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    [Trait("AC", "P75-F05-month-category-totals-breakdown-06")]
    public async Task MonthTotals_WithSubLevels_KeepTheCategoryTotalSum()
    {
        await PostAsync(BankExpense(GleisonId, 40m));
        await PostAsync(BankExpense(ClothesId, 150m));
        await PostAsync(BankExpense(OfferId, 25m));

        var totals = await MonthTotalsAsync();
        var summary = await Client.GetFromJsonAsync<AccountGroupSummaryDTO>($"{Api}/accounts/groups/default/summary/2026/10");

        using (new AssertionScope())
        {
            summary!.CategoryTotalsSum.Should().Be(215m);
            totals.Where(t => t.ParentId is null).Sum(t => t.TotalValue).Should().Be(215m);
        }
    }

    [Fact]
    [Trait("AC", "P75-CF-cross-feature-04")]
    public async Task MonthTotals_AfterMovingASubLevel_CountUnderTheNewParent()
    {
        var arianaId = (await CreateAsync("Ariana", null)).Id;
        await PostAsync(BankExpense(GleisonId, 40m));
        await PostAsync(BankExpense(ClothesId, 150m));

        (await Client.PutAsJsonAsync($"{Api}/categories/{ClothesId}", Update("Clothes", arianaId))).EnsureSuccessStatusCode();

        (await MonthTotalsAsync()).Select(t => (t.Path, t.TotalValue)).Should()
            .Equal(("Ariana", 150m), ("Ariana › Clothes", 150m), ("Gleison", 40m));
    }

    [Fact]
    [Trait("AC", "P75-F07-transaction-category-filters-01")]
    [Trait("AC", "P75-CF-cross-feature-07")]
    public async Task Transactions_ExpenseOnACreatedSubLevel_CarryItsFullPath()
    {
        var sportswearId = (await CreateAsync("Sportswear", Guid.Parse(ClothesId))).Id;
        await PostAsync(BankExpense(sportswearId.ToString(), 100m));

        var month = await Client.GetFromJsonAsync<List<MonthTransactionDTO>>($"{Api}/accounts/transactions/2026/10");
        var account = await Client.GetFromJsonAsync<List<AccountTransactionDTO>>($"{Api}/accounts/{BarclaysId}/transactions/2026/10");

        using (new AssertionScope())
        {
            month!.Select(row => row.Transaction.CategoryPath).Should().Equal("Gleison › Clothes › Sportswear");
            account!.Select(row => row.CategoryPath).Should().Equal("Gleison › Clothes › Sportswear");
        }
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-15")]
    public async Task Resultado_ExpenseOnAnInvestimentoSubLevel_CountsAsInvestment()
    {
        await PostAsync(BankExpense(FundsId, 30m, new DateOnly(2026, 9, 10)));

        var annual = await AnnualTotalsAsync();

        using (new AssertionScope())
        {
            annual.TotalDespesasMonthly[8].Should().Be(30m);
            annual.ResultadoMonthly[8].Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-01")]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-04")]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-06")]
    public async Task AnnualTotals_WithSubLevels_RollUpKeepTheYearsTotalsAndListUsedSubLevelsOnly()
    {
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2026, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2026, 9, 11)));
        await PostAsync(BankExpense(FundsId, 30m, new DateOnly(2026, 9, 12)));

        var annual = await AnnualTotalsAsync();

        using (new AssertionScope())
        {
            annual.CategoryTotals.Select(c => (c.Path, c.AnnualTotal, Direct: c.Direct.AnnualTotal)).Should().Equal(
                ("Dizimo", 0m, 0m),
                ("Gleison", 190m, 40m),
                ("Gleison › Clothes", 150m, 150m),
                ("Investimento", 30m, 0m),
                ("Investimento › Funds", 30m, 30m),
                ("Retired", 0m, 0m));
            annual.TotalDespesasMonthly[8].Should().Be(220m);
            annual.TotalDespesasAnnualTotal.Should().Be(220m);
            annual.ResultadoAnnualTotal.Should().Be(-190m);
        }
    }

    [Fact]
    [Trait("AC", "P75-F08-historic-average-breakdown-01")]
    [Trait("AC", "P75-F08-historic-average-breakdown-03")]
    [Trait("AC", "P75-F08-historic-average-breakdown-05")]
    public async Task HistoricAverages_WithSubLevels_ListUsedSubLevelsInEveryYearKeptApartByParent()
    {
        var casa = await CreateAsync("Casa", null);
        var casaClothes = await CreateAsync("Clothes", casa.Id);
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2025, 9, 11)));
        await PostAsync(BankExpense(casaClothes.Id.ToString(), 60m, new DateOnly(2026, 3, 5)));
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2026, 9, 10)));

        var historic = await Client.GetFromJsonAsync<List<CategoryAnnualAverageDTO>>($"{Api}/annual-summary/2026/historic-summary-averages");

        using (new AssertionScope())
        {
            historic!.Single(y => y.Year == 2025).AnnualAverages.Where(a => a.CategoryId is not null)
                .Select(a => (a.Path, a.Value, a.DirectValue)).Should().Equal(
                    ("Casa", 0m, 0m),
                    ("Casa › Clothes", 0m, 0m),
                    ("Dizimo", 0m, 0m),
                    ("Gleison", 12.50m, 0m),
                    ("Gleison › Clothes", 12.50m, 12.50m),
                    ("Investimento", 0m, 0m),
                    ("Retired", 0m, 0m));
            historic!.Single(y => y.Year == 2026).AnnualAverages.Where(a => a.CategoryId is not null)
                .Select(a => (a.Path, a.Value, a.DirectValue)).Should().Equal(
                    ("Casa", 6.67m, 0m),
                    ("Casa › Clothes", 6.67m, 6.67m),
                    ("Dizimo", 0m, 0m),
                    ("Gleison", 4.44m, 4.44m),
                    ("Gleison › Clothes", 0m, 0m),
                    ("Investimento", 0m, 0m),
                    ("Retired", 0m, 0m));
        }
    }

    [Fact]
    [Trait("AC", "P75-CF-cross-feature-08")]
    public async Task HistoricAverages_CurrentYear_MatchTheAnnualTotalsAverages()
    {
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2026, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2026, 9, 11)));
        await PostAsync(BankExpense(FundsId, 30m, new DateOnly(2026, 3, 12)));
        await PostAsync(BankExpense(ClothesId, 99m, new DateOnly(2026, 10, 2)));

        var annual = await AnnualTotalsAsync();
        var historic = await Client.GetFromJsonAsync<List<CategoryAnnualAverageDTO>>($"{Api}/annual-summary/2026/historic-summary-averages");

        historic!.Single(y => y.Year == 2026).AnnualAverages.Where(a => a.CategoryId is not null)
            .Select(a => (a.CategoryId, a.Value, a.DirectValue))
            .Should().Equal(annual.CategoryTotals.Select(c => ((Guid?)c.CategoryId, c.Average, (decimal?)c.Direct.Average)));
    }

    [Fact]
    [Trait("AC", "P75-CF-cross-feature-05")]
    public async Task AnnualTotals_EachMonth_MatchTheMonthTotals()
    {
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2026, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2026, 9, 11)));
        await PostAsync(BankExpense(ClothesId, -30m, new DateOnly(2026, 10, 2)));
        await PostAsync(BankExpense(OfferId, 25m, new DateOnly(2026, 10, 3)));

        var annual = await AnnualTotalsAsync();

        using (new AssertionScope())
        {
            for (var month = 1; month <= 12; month++)
            {
                var monthTotals = await MonthTotalsAsync(month);
                annual.CategoryTotals
                    .Select(c => (c.CategoryId, Direct: c.Direct.MonthlyTotals[month - 1], Total: c.MonthlyTotals[month - 1]))
                    .Where(row => row.Direct != 0m || row.Total != 0m)
                    .Should().Equal(monthTotals.Select(t => (t.CategoryId, Direct: t.DirectValue, Total: t.TotalValue)));
            }
        }
    }

    [Fact]
    [Trait("AC", "P75-CF-cross-feature-06")]
    public async Task AnnualTotals_FollowTheTreesOrderAndPaths()
    {
        var sportswearId = (await CreateAsync("Sportswear", Guid.Parse(ClothesId))).Id;
        await PostAsync(BankExpense(sportswearId.ToString(), 100m));
        await PostAsync(BankExpense(OfferId, 25m));

        var categories = await Client.GetFromJsonAsync<List<CategoryDTO>>($"{Api}/categories");
        var annual = await AnnualTotalsAsync();

        annual.CategoryTotals.Select(c => (c.CategoryId, c.ParentId, c.Category, c.Path)).Should().Equal(
            categories!.Where(c => c.Name is not ("Funds" or "Kids")).Select(c => (c.Id, c.ParentId, c.Name, c.Path)));
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-03")]
    public async Task CreateCategory_FifthLevel_IsAccepted()
    {
        var parentId = Guid.Parse(ClothesId);
        foreach (var name in new[] { "Sportswear", "Running" })
        {
            parentId = (await CreateAsync(name, parentId)).Id;
        }

        var category = await CreateAsync("Shoes", parentId);

        category.Should().BeEquivalentTo(new { Depth = 4, Path = "Gleison › Clothes › Sportswear › Running › Shoes" });
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-04")]
    public async Task CreateCategory_NameTakenUnderTheSameParentOnly_IsRefusedThereAndAcceptedElsewhere()
    {
        var underDizimo = await Client.PostAsJsonAsync($"{Api}/categories", NewCategory("Clothes", Guid.Parse(DizimoId)));
        var underGleison = await Client.PostAsJsonAsync($"{Api}/categories", NewCategory("clothes", Guid.Parse(GleisonId)));

        using (new AssertionScope())
        {
            underDizimo.StatusCode.Should().Be(HttpStatusCode.OK);
            await ShouldBeProblemAsync(underGleison, HttpStatusCode.Conflict, "A category named \"clothes\" already exists under Gleison.");
        }
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-05")]
    public async Task UpdateCategory_UnderOneOfItsSubCategories_Returns400AndSavesNothing()
    {
        var savedBefore = SavedCashFlowData();

        var response = await Client.PutAsJsonAsync($"{Api}/categories/{GleisonId}", Update("Gleison", Guid.Parse(ClothesId)));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "A category can't be moved under itself or one of its sub-categories.");
        SavedCashFlowData().Should().Be(savedBefore);
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-07")]
    public async Task GetCategories_ReturnsPathDepthEffectiveFlagsAndActiveInTreeOrder()
    {
        var categories = await Client.GetFromJsonAsync<List<CategoryDTO>>($"{Api}/categories");

        using (new AssertionScope())
        {
            categories!.Select(c => c.Path).Should().Equal(
                "Dizimo", "Dizimo › Offer", "Gleison", "Gleison › Clothes", "Investimento", "Investimento › Funds", "Retired", "Retired › Kids");
            categories.Single(c => c.Name == "Offer").Should().BeEquivalentTo(new
            {
                ParentId = (Guid?)Guid.Parse(DizimoId),
                Depth = 1,
                Active = true,
                IsEffectivelyActive = true,
                IsInvestment = false,
                IsTithe = true,
                HasSubcategories = false
            });
            categories.Single(c => c.Name == "Dizimo").HasSubcategories.Should().BeTrue();
        }
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-16")]
    public async Task UpdateCategory_FlagsSentForASubLevel_AreIgnored()
    {
        var response = await Client.PutAsJsonAsync($"{Api}/categories/{OfferId}", Update("Offer", Guid.Parse(DizimoId), isInvestment: true, isTithe: false));

        var category = await response.Content.ReadFromJsonAsync<CategoryDTO>();
        category.Should().BeEquivalentTo(new { IsInvestment = false, IsTithe = true });
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-18")]
    public async Task GetCategories_SubLevelOfAnInactiveCategory_IsActiveButNotEffectivelyActive()
    {
        var categories = await Client.GetFromJsonAsync<List<CategoryDTO>>($"{Api}/categories");

        categories!.Single(c => c.Name == "Kids").Should().BeEquivalentTo(new { Active = true, IsEffectivelyActive = false });
    }

    [Fact]
    public async Task UpdateCategory_MoveOutOfTheTitheTree_Returns400WithTheMoveMessage()
    {
        var response = await Client.PutAsJsonAsync($"{Api}/categories/{OfferId}", Update("Offer", Guid.Parse(GleisonId)));

        await ShouldBeProblemAsync(
            response,
            HttpStatusCode.BadRequest,
            "Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead.");
    }

    [Fact]
    public async Task DeleteCategory_WithSubCategories_Returns409AndKeepsTheFile()
    {
        var savedBefore = SavedCashFlowData();

        var response = await Client.DeleteAsync($"{Api}/categories/{GleisonId}");

        await ShouldBeProblemAsync(response, HttpStatusCode.Conflict, "Delete or move the sub-categories of Gleison first.");
        SavedCashFlowData().Should().Be(savedBefore);
    }

    private async Task<List<CategoryTotalDTO>> MonthTotalsAsync(int month = 10) =>
        (await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/{month}/category-totals"))!;

    private async Task<CategoryTotalsAnnualDTO> AnnualTotalsAsync() =>
        (await Client.GetFromJsonAsync<CategoryTotalsAnnualDTO>($"{Api}/annual-summary/2026/category-totals"))!;

    private async Task<CategoryDTO> CreateAsync(string name, Guid? parentId)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/categories", NewCategory(name, parentId));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CategoryDTO>())!;
    }

    private static CategoryCreateDTO NewCategory(string name, Guid? parentId) =>
        new() { Name = name, Active = true, IsInvestment = false, IsTithe = false, ParentId = parentId };

    private static CategoryUpdateDTO Update(string name, Guid? parentId, bool isInvestment = false, bool isTithe = false) =>
        new() { Name = name, Active = true, IsInvestment = isInvestment, IsTithe = isTithe, ParentId = parentId };

    private async Task PostAsync(ExpenseCreateDTO expense) =>
        (await Client.PostAsJsonAsync($"{Api}/expenses", expense)).EnsureSuccessStatusCode();

    private static ExpenseCreateDTO BankExpense(string categoryId, decimal value, DateOnly? date = null) => new()
    {
        Date = date ?? new DateOnly(2026, 10, 10),
        Description = "Test expense",
        Value = value,
        CategoryId = Guid.Parse(categoryId),
        PaymentSourceBankId = Guid.Parse(BarclaysId)
    };
}
