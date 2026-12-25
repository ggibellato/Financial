using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CategoryPickerAcceptanceTests : ApiEndpointTests
{
    private const string BarclaysId = "ca7f0000-0000-0000-0000-000000000001";
    private const string ReservaId = "ca7f0000-0000-0000-0000-000000000002";
    private const string PotId = "ca7f0000-0000-0000-0000-000000000003";
    private const string ReservaCategoryId = "ca7f0000-0000-0000-0000-000000000011";
    private const string GleisonId = "ca7f0000-0000-0000-0000-000000000012";
    private const string ClothesId = "ca7f0000-0000-0000-0000-000000000013";
    private const string RetiredId = "ca7f0000-0000-0000-0000-000000000014";
    private const string InactiveMessage = "Category 'Retired' is inactive and cannot be used for new entries.";
    private static readonly DateOnly ExpenseDate = new(2026, 10, 10);

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false } },
            { "Id": "{{ReservaId}}", "Name": "Reserva", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [
              { "Id": "{{PotId}}", "Name": "Viagem", "IsActive": true, "SplitPercentage": 100 }
            ], "CategoryId": "{{ReservaCategoryId}}" }
          ],
          "Categories": [
            { "Id": "{{ReservaCategoryId}}", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{GleisonId}}", "Name": "Gleison", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{ClothesId}}", "Name": "Clothes", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "{{GleisonId}}" },
            { "Id": "{{RetiredId}}", "Name": "Retired", "Active": false, "IsInvestment": false, "IsTithe": false }
          ],
          "ReserveMovements": [
            { "Id": "ca7f0000-0000-0000-0000-000000000021", "BucketId": "{{PotId}}", "Amount": 500, "Date": "2026-09-01", "Description": "Split", "IncomeId": null }
          ],
          "Version": 5
        }
        """;

    public CategoryPickerAcceptanceTests()
        : base(timeProvider: TestClock.At(TestClock.MidOctober))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P75-F04-category-pickers-with-paths-08")]
    public async Task UpdateExpense_KeepsItsInactiveCategory()
    {
        var expense = await CreateExpenseAsync();
        await DeactivateGleisonAsync();

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{expense.Id}", ExpenseUpdate(ClothesId, "New shoes"));

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var saved = (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
            saved.CategoryId.Should().Be(Guid.Parse(ClothesId));
            saved.Description.Should().Be("New shoes");
        }
    }

    [Fact]
    [Trait("AC", "P75-F04-category-pickers-with-paths-08")]
    public async Task UpdateExpense_ToADifferentInactiveCategory_Returns400()
    {
        var expense = await CreateExpenseAsync();
        await DeactivateGleisonAsync();

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{expense.Id}", ExpenseUpdate(RetiredId, "Shoes"));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, InactiveMessage);
    }

    [Fact]
    [Trait("AC", "P75-F04-category-pickers-with-paths-08")]
    public async Task UpdateWithdrawal_KeepsItsInactiveCategory()
    {
        var withdrawal = await CreateWithdrawalAsync();
        await DeactivateGleisonAsync();

        var response = await UpdateWithdrawalAsync(withdrawal.OperationId, Withdrawal(ClothesId, "Boots"));

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<PotOperationDTO>())!.CategoryId.Should().Be(Guid.Parse(ClothesId));
        }
    }

    [Fact]
    [Trait("AC", "P75-F04-category-pickers-with-paths-08")]
    public async Task UpdateWithdrawal_ToADifferentInactiveCategory_Returns400()
    {
        var withdrawal = await CreateWithdrawalAsync();

        var response = await UpdateWithdrawalAsync(withdrawal.OperationId, Withdrawal(RetiredId, "Boots"));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, InactiveMessage);
    }

    private async Task<ExpenseDTO> CreateExpenseAsync()
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = ExpenseDate,
            Description = "Shoes",
            Value = 80m,
            CategoryId = Guid.Parse(ClothesId),
            PaymentSourceBankId = Guid.Parse(BarclaysId)
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private async Task<PotOperationDTO> CreateWithdrawalAsync()
    {
        var response = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals", Withdrawal(ClothesId, "Boots"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PotOperationDTO>())!;
    }

    private Task<HttpResponseMessage> UpdateWithdrawalAsync(Guid operationId, PotWithdrawalRequestDTO request) =>
        Client.PutAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals/{operationId}", request);

    private async Task DeactivateGleisonAsync()
    {
        var response = await Client.PutAsJsonAsync($"{Api}/categories/{GleisonId}", new CategoryUpdateDTO
        {
            Name = "Gleison",
            Active = false,
            IsInvestment = false,
            IsTithe = false,
            ParentId = null
        });
        response.EnsureSuccessStatusCode();
    }

    private static ExpenseUpdateDTO ExpenseUpdate(string categoryId, string description) => new()
    {
        Date = ExpenseDate,
        Description = description,
        Value = 80m,
        CategoryId = Guid.Parse(categoryId),
        PaymentSourceBankId = Guid.Parse(BarclaysId)
    };

    private static PotWithdrawalRequestDTO Withdrawal(string categoryId, string description) => new()
    {
        PotId = Guid.Parse(PotId),
        Amount = 60m,
        Date = ExpenseDate,
        Description = description,
        BankId = Guid.Parse(BarclaysId),
        CategoryId = Guid.Parse(categoryId)
    };
}
