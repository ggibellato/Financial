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
    public async Task Totals_ExpenseOnASubLevel_ShowUnderItsTopLevelCategoryOnly()
    {
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2026, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2026, 9, 11)));
        await PostAsync(BankExpense(GleisonId, 40m, new DateOnly(2025, 9, 10)));
        await PostAsync(BankExpense(ClothesId, 150m, new DateOnly(2025, 9, 11)));

        var month = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/9/category-totals");
        var annual = await Client.GetFromJsonAsync<CategoryTotalsAnnualDTO>($"{Api}/annual-summary/2026/category-totals");
        var historic = await Client.GetFromJsonAsync<List<CategoryAnnualAverageDTO>>($"{Api}/annual-summary/2026/historic-summary-averages");

        using (new AssertionScope())
        {
            month.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Category = "Gleison", TotalValue = 190m });
            annual!.CategoryTotals.Single(c => c.Category == "Gleison").MonthlyTotals[8].Should().Be(190m);
            annual.CategoryTotals.Should().NotContain(c => c.Category == "Clothes");
            var averages2025 = historic!.Single(y => y.Year == 2025).AnnualAverages;
            averages2025.Single(a => a.Category == "Gleison").Value.Should().Be(15.83m);
            averages2025.Should().NotContain(a => a.Category == "Clothes");
        }
    }

    [Fact]
    [Trait("AC", "P75-F01-category-tree-15")]
    public async Task Resultado_ExpenseOnAnInvestimentoSubLevel_CountsAsInvestment()
    {
        await PostAsync(BankExpense(FundsId, 30m, new DateOnly(2026, 9, 10)));

        var annual = await Client.GetFromJsonAsync<CategoryTotalsAnnualDTO>($"{Api}/annual-summary/2026/category-totals");

        using (new AssertionScope())
        {
            annual!.TotalDespesasMonthly[8].Should().Be(30m);
            annual.ResultadoMonthly[8].Should().Be(0m);
        }
    }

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
