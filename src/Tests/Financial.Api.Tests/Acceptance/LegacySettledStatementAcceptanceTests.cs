using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class LegacySettledStatementAcceptanceTests : ApiEndpointTests
{
    private const string BarclaysId = "8e4a0000-0000-0000-0000-000000000001";
    private const string ReservaId = "8e4a0000-0000-0000-0000-000000000002";
    private const string AmexId = "8e4a0000-0000-0000-0000-000000000003";
    private const string InvestimentoId = "8e4a0000-0000-0000-0000-000000000101";
    private const string ReservaCategoryId = "8e4a0000-0000-0000-0000-000000000301";
    private const string ViagemId = "8e4a0000-0000-0000-0000-000000000302";
    private const string MercadoId = "8e4a0000-0000-0000-0000-000000000303";
    private static readonly DateOnly ExpenseDate = new(2026, 9, 20);
    private static readonly DateOnly SettledOn = new(2026, 10, 3);

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null },
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{ReservaId}}", "Name": "Reserva", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [
              { "Id": "{{InvestimentoId}}", "Name": "Investimento", "IsActive": true, "SplitPercentage": 100 }
            ], "CategoryId": "{{ReservaCategoryId}}" }
          ],
          "Categories": [
            { "Id": "{{ReservaCategoryId}}", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{ViagemId}}", "Name": "Viagem", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{MercadoId}}", "Name": "Mercado", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "IncomeSources": [],
          "Incomes": [],
          "ReserveMovements": [
            { "Id": "8e4a0000-0000-0000-0000-000000000201", "BucketId": "{{InvestimentoId}}", "Amount": 500, "Date": "2026-09-01", "Description": "Split", "IncomeId": null }
          ],
          "Version": 5
        }
        """;

    public LegacySettledStatementAcceptanceTests()
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    private ICashFlowRepository Repository => Services.GetRequiredService<ICashFlowRepository>();

    private List<Expense> InvestmentWithdrawalsOf(Guid operationId) =>
        Repository.GetExpenses().Where(expense => expense.OperationId == operationId && expense.PaymentSourceAccount != null).ToList();

    private async Task<PotOperationDTO> WithdrawByCardAsync(decimal amount)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals", new PotWithdrawalRequestDTO
        {
            PotId = Guid.Parse(InvestimentoId),
            Amount = amount,
            Date = ExpenseDate,
            Description = "Flights",
            CreditCardId = Guid.Parse(AmexId),
            StatementYear = 2026,
            StatementMonth = 9,
            CategoryId = Guid.Parse(ViagemId)
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PotOperationDTO>())!;
    }

    private Task<HttpResponseMessage> AddCardExpenseAsync(decimal value) =>
        Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = ExpenseDate,
            Description = "Card entry",
            Value = value,
            CategoryId = Guid.Parse(MercadoId),
            CreditCardId = Guid.Parse(AmexId),
            InvoiceDate = new DateOnly(2026, 9, 1)
        });

    private async Task<PotOperationDTO> NothingDueStatementWithPotChargeAsync()
    {
        var flights = await WithdrawByCardAsync(120m);
        (await AddCardExpenseAsync(-120m)).StatusCode.Should().Be(HttpStatusCode.OK);
        return flights;
    }

    private async Task<AccountStatementDTO> SeptemberAsync()
    {
        var statements = await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{AmexId}/statements");
        return statements!.Single(statement => statement.Year == 2026 && statement.Month == 9);
    }

    private async Task<PotOperationDTO> SettledStatementWithARecordedWithdrawalAsync()
    {
        var flights = await NothingDueStatementWithPotChargeAsync();
        var septemberId = (await SeptemberAsync()).Id;
        Repository.GetCardStatements().Single(statement => statement.Id == septemberId).MarkLegacySettled(SettledOn);
        var operation = PotOperation.Read(
            flights.OperationId, Repository.GetPotTransactions(), Repository.GetExpenses(), Repository.GetAccounts())!;
        var barclays = Repository.GetAccounts().Single(account => account.Id == Guid.Parse(BarclaysId));
        Repository.AddExpense(TestPotWithdrawals.RecordedEntry(operation, barclays, SettledOn));
        return flights;
    }

    private async Task<HttpResponseMessage> UnsettleAsync() =>
        await Client.PostAsync($"{Api}/card-statements/{(await SeptemberAsync()).Id}/unsettle-pot-withdrawals", null);

    [Fact]
    [Trait("AC", "P62-F04-settle-a-nothing-due-statement-03")]
    public async Task Unsettle_RemovesMinusX_StatementNothingDueAgain()
    {
        var flights = await SettledStatementWithARecordedWithdrawalAsync();
        var settled = await SeptemberAsync();

        var response = await UnsettleAsync();
        var september = await SeptemberAsync();
        var operation = await Client.GetFromJsonAsync<PotOperationDTO>($"{Api}/accounts/operations/{flights.OperationId}");

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            InvestmentWithdrawalsOf(flights.OperationId).Should().BeEmpty();
            september.SettledOn.Should().BeNull();
            september.Status.Should().Be("NothingDue");
            settled.SettledOn.Should().Be(SettledOn);
            settled.InvestmentWithdrawalCount.Should().Be(1);
            september.InvestmentWithdrawalCount.Should().Be(0);
            operation!.IsPaid.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P62-F04-settle-a-nothing-due-statement-04")]
    public async Task Settled_RejectsNewCharges()
    {
        await SettledStatementWithARecordedWithdrawalAsync();

        var newCharge = await AddCardExpenseAsync(15m);

        using (new AssertionScope())
        {
            newCharge.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await ProblemDetailAsync(newCharge)).Should().Contain("paid");
        }
    }

    [Fact]
    public async Task NothingDue_ShowsNothingFromPots_WithoutSettlingIt()
    {
        await NothingDueStatementWithPotChargeAsync();

        var amex = await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{AmexId}/2026/9");

        amex!.PotLinkedOwed.Should().Be(0m);
    }
}
