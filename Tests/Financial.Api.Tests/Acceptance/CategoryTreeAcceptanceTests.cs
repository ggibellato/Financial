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
            { "Id": "{{OfferId}}", "Name": "Offer", "Active": true, "IsInvestment": false, "IsTithe": true, "ParentId": "{{DizimoId}}" }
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

    private static ExpenseCreateDTO BankExpense(string categoryId, decimal value) => new()
    {
        Date = new DateOnly(2026, 10, 10),
        Description = "Test expense",
        Value = value,
        CategoryId = Guid.Parse(categoryId),
        PaymentSourceBankId = Guid.Parse(BarclaysId)
    };
}
