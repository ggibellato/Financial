using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class SavingsExpenseAcceptanceTests : ApiEndpointTests
{
    private const string Api = "/api/v1/financial";
    private const string BarclaysId = "6a70d000-0000-0000-0000-000000000001";
    private const string RainyDayId = "6a70d000-0000-0000-0000-000000000002";
    private const string SaverId = "6a70d000-0000-0000-0000-000000000003";
    private const string ClosedSaveId = "6a70d000-0000-0000-0000-000000000004";
    private const string ReservaId = "6a70d000-0000-0000-0000-000000000005";
    private const string InvestimentoPotId = "6a70d000-0000-0000-0000-000000000006";
    private const string Trading212Id = "6a70d000-0000-0000-0000-000000000011";
    private const string DizimoId = "6a70d000-0000-0000-0000-000000000012";
    private const string ReservaCategoryId = "6a70d000-0000-0000-0000-000000000013";
    private const string MercadoId = "6a70d000-0000-0000-0000-000000000014";

    private const string Terms = """{ "Frequency": "Daily", "IsTaxFree": false, "Rates": [{ "AnnualPercent": 4, "EffectiveFrom": "2026-01-01" }] }""";
    private const string RoundUpOnlyTerms = """{ "Frequency": "Daily", "IsTaxFree": false, "Rates": [{ "AnnualPercent": 5, "EffectiveFrom": "2026-01-01" }], "RoundUpOnly": true }""";

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false } },
            { "Id": "{{RainyDayId}}", "Name": "Rainy Day Save", "Template": "Savings", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 500, "StartDate": "2026-09-01" }, "RoundUp": null, "Pots": null, "CategoryId": null, "Savings": {{Terms}} },
            { "Id": "{{SaverId}}", "Name": "Round-up saver", "Template": "Savings", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 50, "StartDate": "2026-09-01" }, "RoundUp": null, "Pots": null, "CategoryId": null, "Savings": {{RoundUpOnlyTerms}} },
            { "Id": "{{ClosedSaveId}}", "Name": "Closed Save", "Template": "Savings", "Currency": "GBP", "IsActive": false, "OpeningBalance": { "Amount": 0, "StartDate": "2026-09-01" }, "RoundUp": null, "Pots": null, "CategoryId": null, "Savings": {{Terms}} },
            { "Id": "{{ReservaId}}", "Name": "Reserva", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [
              { "Id": "{{InvestimentoPotId}}", "Name": "Investimento", "IsActive": true, "SplitPercentage": 100 }
            ], "CategoryId": "{{ReservaCategoryId}}" }
          ],
          "Categories": [
            { "Id": "{{Trading212Id}}", "Name": "Investimento", "Active": true, "IsInvestment": true, "IsTithe": false },
            { "Id": "{{DizimoId}}", "Name": "Dizimo", "Active": true, "IsInvestment": false, "IsTithe": true },
            { "Id": "{{ReservaCategoryId}}", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{MercadoId}}", "Name": "Mercado", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "IncomeSources": [],
          "ReserveMovements": [
            { "Id": "6a70d000-0000-0000-0000-000000000021", "BucketId": "{{InvestimentoPotId}}", "Amount": 300, "Date": "2026-09-01", "Description": "Split", "IncomeId": null }
          ],
          "Version": 5
        }
        """;

    public SavingsExpenseAcceptanceTests()
        : base(timeProvider: TestClock.At(TestClock.MidOctober))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P70-F01-savings-expenses-01")]
    public async Task SavingsExpense_IsCreatedEditedAndDeleted_AndTheBalanceFollows()
    {
        var expense = await PostAsync(NewExpense(RainyDayId, Trading212Id, 15.45m));
        var roundUpOnly = await PostAsync(NewExpense(SaverId, Trading212Id, 20m));
        var afterCreate = ((await DetailAsync(RainyDayId)).Balance, (await DetailAsync(SaverId)).Balance);

        var edit = await Client.PutAsJsonAsync($"{Api}/expenses/{expense.Id}", new ExpenseUpdateDTO
        {
            Date = new DateOnly(2026, 10, 6), Description = "Trading 212", Value = 25m, CategoryId = Guid.Parse(Trading212Id),
            PaymentSourceBankId = Guid.Parse(RainyDayId)
        });
        var afterEdit = (await DetailAsync(RainyDayId)).Balance;
        var delete = await Client.DeleteAsync($"{Api}/expenses/{roundUpOnly.Id}");

        using (new AssertionScope())
        {
            expense.PaymentSourceBankId.Should().Be(Guid.Parse(RainyDayId));
            afterCreate.Should().Be((484.55m, 30m));
            edit.StatusCode.Should().Be(HttpStatusCode.OK);
            afterEdit.Should().Be(475m);
            delete.StatusCode.Should().Be(HttpStatusCode.OK);
            (await DetailAsync(SaverId)).Balance.Should().Be(50m);
        }
    }

    [Fact]
    [Trait("AC", "P70-F01-savings-expenses-02")]
    public async Task SavingsExpenses_CountInCategoryTotalsAndTithePaid_LikeBankExpenses()
    {
        await PostAsync(NewExpense(RainyDayId, Trading212Id, 15.45m));
        await PostAsync(NewExpense(BarclaysId, Trading212Id, 10m));
        await PostAsync(NewExpense(RainyDayId, DizimoId, 30m));

        var totals = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/10/category-totals");
        var summary = await Client.GetFromJsonAsync<AccountGroupSummaryDTO>($"{Api}/accounts/groups/default/summary/2026/10");
        var tithe = await Client.GetFromJsonAsync<TitheSummaryDTO>($"{Api}/tithe/month/2026/10");

        using (new AssertionScope())
        {
            totals!.Single(total => total.Category == "Investimento").TotalValue.Should().Be(25.45m);
            totals!.Single(total => total.Category == "Dizimo").TotalValue.Should().Be(30m);
            summary!.CategoryTotalsSum.Should().Be(55.45m);
            tithe!.TithePaid.Should().Be(30m);
        }
    }

    [Theory]
    [Trait("AC", "P70-F01-savings-expenses-03")]
    [InlineData(RainyDayId, 0.55, null, "Bank 'Rainy Day Save' does not support round-up.")]
    [InlineData(RainyDayId, null, 0.50, Expense.CashbackWithoutBankMessage)]
    [InlineData(ClosedSaveId, null, null, "Closed Save is inactive.")]
    public async Task SavingsExpense_WithRoundUpCashbackOrAnInactiveAccount_Returns400AndSavesNothing(
        string accountId, double? roundUp, double? cashback, string message)
    {
        var request = NewExpense(accountId, Trading212Id, 15.45m, (decimal?)roundUp, (decimal?)cashback);

        var response = await Client.PostAsJsonAsync($"{Api}/expenses", request);

        using (new AssertionScope())
        {
            await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, message);
            (await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/10/category-totals"))!
                .Sum(total => total.TotalValue).Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P70-F01-savings-expenses-04")]
    public async Task PotDepositAndWithdrawal_PaidFromASavingsAccount_Return400()
    {
        var deposit = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/deposits", new PotDepositRequestDTO
        {
            Amount = 20m, Date = new DateOnly(2026, 10, 5), Description = "Top up",
            FundingLines = [new FundingLineDTO { BankId = Guid.Parse(RainyDayId), Amount = 20m }]
        });
        var withdrawal = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals", new PotWithdrawalRequestDTO
        {
            PotId = Guid.Parse(InvestimentoPotId), Amount = 20m, Date = new DateOnly(2026, 10, 5), Description = "Groceries",
            BankId = Guid.Parse(RainyDayId), CategoryId = Guid.Parse(MercadoId)
        });

        using (new AssertionScope())
        {
            await ShouldBeProblemAsync(deposit, HttpStatusCode.BadRequest, Account.PaysExpensesOnlyMessage("Rainy Day Save"));
            await ShouldBeProblemAsync(withdrawal, HttpStatusCode.BadRequest, Account.PaysExpensesOnlyMessage("Rainy Day Save"));
            (await DetailAsync(RainyDayId)).Balance.Should().Be(500m);
        }
    }

    [Fact]
    [Trait("AC", "P70-F01-savings-expenses-05")]
    public async Task SavingsAccounts_AllowAddExpense_AndTheTemplateListsHasCategories()
    {
        var templates = await Client.GetFromJsonAsync<List<AccountTemplateDTO>>($"{Api}/accounts/templates");

        using (new AssertionScope())
        {
            (await DetailAsync(RainyDayId)).AllowedActions.Should().Contain("AddExpense");
            (await DetailAsync(SaverId)).AllowedActions.Should().Contain("AddExpense");
            templates!.Single(template => template.Name == "Savings").Capabilities.Should().Contain("HasCategories");
        }
    }

    [Fact]
    [Trait("AC", "P70-CF-cross-feature-01")]
    public async Task Trading212PaymentFromRainyDaySave_LowersItsBalanceAndRaisesTheInvestmentTotal()
    {
        await PostAsync(NewExpense(RainyDayId, Trading212Id, 15.45m));

        var rows = await Client.GetFromJsonAsync<List<AccountTransactionDTO>>($"{Api}/accounts/{RainyDayId}/transactions/2026/10");
        var totals = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/10/category-totals");

        using (new AssertionScope())
        {
            (await DetailAsync(RainyDayId)).Balance.Should().Be(484.55m);
            rows!.Should().ContainSingle(row => row.Description == "Trading 212").Which.Amount.Should().Be(-15.45m);
            totals!.Single(total => total.Category == "Investimento").TotalValue.Should().Be(15.45m);
        }
    }

    private static ExpenseCreateDTO NewExpense(
        string accountId, string categoryId, decimal value, decimal? roundUp = null, decimal? cashback = null) => new()
    {
        Date = new DateOnly(2026, 10, 5),
        Description = "Trading 212",
        Value = value,
        CategoryId = Guid.Parse(categoryId),
        PaymentSourceBankId = Guid.Parse(accountId),
        RoundUpAmount = roundUp,
        CashbackAmount = cashback
    };

    private async Task<ExpenseDTO> PostAsync(ExpenseCreateDTO request)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private async Task<AccountDetailDTO> DetailAsync(string id) =>
        (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{id}/2026/10"))!;
}
