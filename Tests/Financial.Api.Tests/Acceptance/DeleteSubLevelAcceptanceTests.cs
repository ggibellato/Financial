using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class DeleteSubLevelAcceptanceTests : ApiEndpointTests
{
    private const string BarclaysId = "de1e7e00-0000-0000-0000-000000000001";
    private const string AmexId = "de1e7e00-0000-0000-0000-000000000002";
    private const string PotsId = "de1e7e00-0000-0000-0000-000000000003";
    private const string GleisonId = "de1e7e00-0000-0000-0000-000000000011";
    private const string ClothesId = "de1e7e00-0000-0000-0000-000000000012";
    private const string SportswearId = "de1e7e00-0000-0000-0000-000000000013";
    private const string RunningId = "de1e7e00-0000-0000-0000-000000000014";
    private const string ReservaId = "de1e7e00-0000-0000-0000-000000000015";
    private const string EmergencyId = "de1e7e00-0000-0000-0000-000000000016";
    private const string ArianaId = "de1e7e00-0000-0000-0000-000000000017";
    private const string GleisonExpenseId = "de1e7e00-0000-0000-0000-000000000021";
    private const string PaidChargeId = "de1e7e00-0000-0000-0000-000000000022";
    private const string ClothesExpenseId = "de1e7e00-0000-0000-0000-000000000023";
    private const string SportswearExpenseId = "de1e7e00-0000-0000-0000-000000000024";
    private const string StatementId = "de1e7e00-0000-0000-0000-000000000031";
    private const string BillId = "de1e7e00-0000-0000-0000-000000000041";
    private const string OtherBillId = "de1e7e00-0000-0000-0000-000000000042";

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false } },
            { "Id": "{{AmexId}}", "Name": "BA Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{PotsId}}", "Name": "Pots", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [], "CategoryId": "{{EmergencyId}}" }
          ],
          "Categories": [
            { "Id": "{{GleisonId}}", "Name": "Gleison", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{ClothesId}}", "Name": "Clothes", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{GleisonId}}" },
            { "Id": "{{SportswearId}}", "Name": "Sportswear", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{ClothesId}}" },
            { "Id": "{{RunningId}}", "Name": "Running", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{SportswearId}}" },
            { "Id": "{{ReservaId}}", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{EmergencyId}}", "Name": "Emergency", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{ReservaId}}" },
            { "Id": "{{ArianaId}}", "Name": "Ariana", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            { "Id": "{{GleisonExpenseId}}", "Date": "2026-10-05", "Description": "Haircut", "Value": 40, "CategoryId": "{{GleisonId}}", "PaymentSourceAccountId": "{{BarclaysId}}", "CreditCardId": null, "ChargeDate": null, "InvoiceDate": null, "RoundUpAmount": null, "CountsAsTithe": false },
            { "Id": "{{PaidChargeId}}", "Date": "2026-10-02", "Description": "Coat", "Value": 50, "CategoryId": "{{ClothesId}}", "PaymentSourceAccountId": "{{BarclaysId}}", "CreditCardId": "{{AmexId}}", "ChargeDate": "2026-09-15", "InvoiceDate": "2026-09-01", "RoundUpAmount": null, "CountsAsTithe": false },
            { "Id": "{{ClothesExpenseId}}", "Date": "2026-10-06", "Description": "Shirt", "Value": 150, "CategoryId": "{{ClothesId}}", "PaymentSourceAccountId": "{{BarclaysId}}", "CreditCardId": null, "ChargeDate": null, "InvoiceDate": null, "RoundUpAmount": null, "CountsAsTithe": false },
            { "Id": "{{SportswearExpenseId}}", "Date": "2026-10-07", "Description": "Trainers", "Value": 100, "CategoryId": "{{SportswearId}}", "PaymentSourceAccountId": "{{BarclaysId}}", "CreditCardId": null, "ChargeDate": null, "InvoiceDate": null, "RoundUpAmount": null, "CountsAsTithe": false }
          ],
          "CardStatements": [
            { "Id": "{{StatementId}}", "CreditCardId": "{{AmexId}}", "Year": 2026, "Month": 9, "IsPaid": true, "DueDate": "2026-10-03" }
          ],
          "RecurringBills": [
            { "Id": "{{BillId}}", "DueDay": 5, "Description": "Laundry", "Value": 20, "Area": "UK", "Note": "", "NitNumber": null, "MinimumWageValue": null, "Status": "Unset", "LastPaidCategoryId": "{{ClothesId}}" },
            { "Id": "{{OtherBillId}}", "DueDay": 6, "Description": "Gym", "Value": 30, "Area": "UK", "Note": "", "NitNumber": null, "MinimumWageValue": null, "Status": "Unset", "LastPaidCategoryId": "{{SportswearId}}" }
          ],
          "Version": 5
        }
        """;

    public DeleteSubLevelAcceptanceTests()
        : base(timeProvider: TestClock.At(TestClock.MidOctober))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-03")]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-05")]
    public async Task DeleteCategory_MovingToTheParent_MovesExpensesSubCategoriesAndTheRememberedCategoryInTheSavedFile()
    {
        var response = await DeleteAsync(ClothesId, moveToParent: true);

        var expenseCategories = Services.GetRequiredService<ICashFlowRepository>().GetExpenses().ToDictionary(expense => expense.Id, expense => expense.Category.Id);
        var bills = await Client.GetFromJsonAsync<List<RecurringBillDTO>>($"{Api}/mensais");
        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            expenseCategories.Should().Contain(Guid.Parse(PaidChargeId), Guid.Parse(GleisonId))
                .And.Contain(Guid.Parse(ClothesExpenseId), Guid.Parse(GleisonId))
                .And.Contain(Guid.Parse(SportswearExpenseId), Guid.Parse(SportswearId));
            (await CategoriesAsync()).Select(category => category.Path).Should().Equal(
                "Ariana", "Gleison", "Gleison › Sportswear", "Gleison › Sportswear › Running", "Reserva", "Reserva › Emergency");
            bills!.Single(bill => bill.Id == Guid.Parse(BillId)).LastPaidCategoryId.Should().Be(Guid.Parse(GleisonId));
            bills!.Single(bill => bill.Id == Guid.Parse(OtherBillId)).LastPaidCategoryId.Should().Be(Guid.Parse(SportswearId));
            SavedCashFlowData().Should().NotContain(ClothesId);
        }
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-04")]
    public async Task DeleteCategory_MovingToTheParent_KeepsTheParentTotalOfEveryMonth()
    {
        var septemberBefore = await TotalAsync(2026, 9, "Gleison");
        var octoberBefore = await TotalAsync(2026, 10, "Gleison");

        (await DeleteAsync(ClothesId, moveToParent: true)).EnsureSuccessStatusCode();

        var september = await TotalAsync(2026, 9, "Gleison");
        var october = await TotalAsync(2026, 10, "Gleison");
        using (new AssertionScope())
        {
            (septemberBefore.DirectValue, septemberBefore.TotalValue).Should().Be((0m, 50m));
            (september.DirectValue, september.TotalValue).Should().Be((50m, 50m));
            (octoberBefore.DirectValue, octoberBefore.TotalValue).Should().Be((40m, 290m));
            (october.DirectValue, october.TotalValue).Should().Be((190m, 290m));
        }
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-06")]
    public async Task DeleteCategory_SubCategoryNameTakenUnderTheParent_IsRefusedAndKeepsTheFile()
    {
        var sibling = new CategoryCreateDTO { Name = "sportswear", Active = true, IsInvestment = false, IsTithe = false, ParentId = Guid.Parse(GleisonId) };
        (await Client.PostAsJsonAsync($"{Api}/categories", sibling)).EnsureSuccessStatusCode();

        await ShouldBeRefusedAsync(
            ClothesId, moveToParent: true, "Gleison already has a sub-category named \"Sportswear\". Rename one of them first.");
    }

    [Theory]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-07")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteCategory_CategoryOfAPotsAccount_IsRefusedNamingTheAccount(bool moveToParent)
    {
        await ShouldBeRefusedAsync(
            EmergencyId, moveToParent, "Reserva › Emergency is the category of the account Pots. Choose another category for that account first.");
    }

    [Theory]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-08")]
    [InlineData(GleisonId, "Cannot delete a category that is still used by a transaction.")]
    [InlineData(ReservaId, "Delete or move the sub-categories of Reserva first.")]
    public async Task DeleteCategory_TopLevelInUse_IsRefusedWithItsOwnMessage(string categoryId, string message)
    {
        await ShouldBeRefusedAsync(categoryId, moveToParent: true, message);
    }

    [Fact]
    [Trait("AC", "P75-F03-delete-a-sub-level-in-use-09")]
    public async Task DeleteCategory_SubLevelInUseWithoutTheMoveInstruction_IsRefusedWithTheCounts()
    {
        await ShouldBeRefusedAsync(
            ClothesId, moveToParent: false, "Clothes has 2 expenses and 1 sub-category. Move them to Gleison to delete it.");
    }

    [Fact]
    [Trait("AC", "P75-CF-cross-feature-02")]
    public async Task GetCategories_BeforeAndAfterTheDelete_ReportsTheCountsAndThenNoLongerTheCategory()
    {
        var before = await CategoriesAsync();

        (await DeleteAsync(ClothesId, moveToParent: true)).EnsureSuccessStatusCode();

        var after = await CategoriesAsync();
        using (new AssertionScope())
        {
            before.Single(category => category.Id == Guid.Parse(ClothesId)).Should().BeEquivalentTo(
                new { Path = "Gleison › Clothes", ExpenseCount = 2, SubcategoryCount = 1, PotsAccountName = (string?)null });
            before.Single(category => category.Id == Guid.Parse(EmergencyId)).PotsAccountName.Should().Be("Pots");
            after.Should().NotContain(category => category.Id == Guid.Parse(ClothesId));
            after.Single(category => category.Id == Guid.Parse(GleisonId)).Should().BeEquivalentTo(new { ExpenseCount = 3, SubcategoryCount = 1 });
        }
    }

    private async Task ShouldBeRefusedAsync(string categoryId, bool moveToParent, string message)
    {
        await Client.GetAsync($"{Api}/categories");
        var savedBefore = SavedCashFlowData();

        var response = await DeleteAsync(categoryId, moveToParent);

        await ShouldBeProblemAsync(response, HttpStatusCode.Conflict, message);
        SavedCashFlowData().Should().Be(savedBefore);
    }

    private Task<HttpResponseMessage> DeleteAsync(string categoryId, bool moveToParent) =>
        Client.DeleteAsync($"{Api}/categories/{categoryId}{(moveToParent ? "?moveToParent=true" : string.Empty)}");

    private async Task<List<CategoryDTO>> CategoriesAsync() =>
        (await Client.GetFromJsonAsync<List<CategoryDTO>>($"{Api}/categories"))!;

    private async Task<CategoryTotalDTO> TotalAsync(int year, int month, string path) =>
        (await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/{year}/{month}/category-totals"))!.Single(total => total.Path == path);
}
