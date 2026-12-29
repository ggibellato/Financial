using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities.Transactions;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class StatementPaymentLeavesPotsAloneAcceptanceTests : ApiEndpointTests
{
    private const string BarclaysId = "7d3f0000-0000-0000-0000-000000000001";
    private const string ReservaId = "7d3f0000-0000-0000-0000-000000000002";
    private const string AmexId = "7d3f0000-0000-0000-0000-000000000003";
    private const string InvestimentoId = "7d3f0000-0000-0000-0000-000000000101";
    private const string ReservaCategoryId = "7d3f0000-0000-0000-0000-000000000301";
    private const string ViagemId = "7d3f0000-0000-0000-0000-000000000302";
    private const string MercadoId = "7d3f0000-0000-0000-0000-000000000303";
    private static readonly DateOnly ExpenseDate = new(2026, 9, 20);
    private static readonly DateOnly PaymentDate = new(2026, 10, 3);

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
            { "Id": "7d3f0000-0000-0000-0000-000000000201", "BucketId": "{{InvestimentoId}}", "Amount": 500, "Date": "2026-09-01", "Description": "Split", "IncomeId": null }
          ],
          "Version": 5
        }
        """;

    public StatementPaymentLeavesPotsAloneAcceptanceTests()
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    private ICashFlowRepository Repository => Services.GetRequiredService<ICashFlowRepository>();

    private async Task<PotOperationDTO> WithdrawByCardAsync(decimal amount, string description = "Flights")
    {
        var response = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals", new PotWithdrawalRequestDTO
        {
            PotId = Guid.Parse(InvestimentoId),
            Amount = amount,
            Date = ExpenseDate,
            Description = description,
            CreditCardId = Guid.Parse(AmexId),
            StatementYear = 2026,
            StatementMonth = 9,
            CategoryId = Guid.Parse(ViagemId)
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PotOperationDTO>())!;
    }

    private async Task<Guid> SeptemberStatementIdAsync()
    {
        var statements = await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{AmexId}/statements");
        return statements!.Single(statement => statement.Year == 2026 && statement.Month == 9).Id!.Value;
    }

    private async Task<HttpResponseMessage> MarkPaidAsync(Guid statementId) =>
        await Client.PostAsJsonAsync($"{Api}/card-statements/{statementId}/mark-paid", new MarkCardStatementPaidDTO
        {
            PaymentSourceBankId = Guid.Parse(BarclaysId),
            Date = PaymentDate
        });

    private async Task<decimal> CategoryTotalAsync(int month, string category)
    {
        var totals = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/{month}/category-totals");
        return totals!.Where(total => total.Category == category).Sum(total => total.TotalValue);
    }

    private async Task<decimal> BarclaysBalanceAsync(int month) =>
        (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{BarclaysId}/2026/{month}"))!.Balance;

    private async Task<AccountDetailDTO> AmexAsync() =>
        (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{AmexId}/2026/9"))!;

    private async Task<decimal> PotBalanceAsync() =>
        (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{ReservaId}/2026/10"))!.Balance;

    private async Task<PotOperationDTO> OperationAsync(Guid operationId) =>
        (await Client.GetFromJsonAsync<PotOperationDTO>($"{Api}/accounts/operations/{operationId}"))!;

    [Fact]
    [Trait("AC", "P62-F02-investment-withdrawal-on-statement-payment-01")]
    public async Task MarkPaid_TakesOnlyThePaymentFromTheBank_AndClearsFromPots()
    {
        var flights = await WithdrawByCardAsync(120m);
        await WithdrawByCardAsync(80m, "Hotel");
        var (amexBefore, potBefore) = (await AmexAsync(), await PotBalanceAsync());

        var response = await MarkPaidAsync(await SeptemberStatementIdAsync());
        var amexAfter = await AmexAsync();

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            Repository.GetTransfers().Should().ContainSingle(transfer => transfer.Amount == 200m);
            Repository.GetExpenses().Should().HaveCount(2).And.OnlyContain(expense => expense.PaymentSourceAccount == null);
            (await BarclaysBalanceAsync(10)).Should().Be(1000m - 200m);
            potBefore.Should().Be(500m - 200m);
            (await PotBalanceAsync()).Should().Be(potBefore);
            amexBefore.PotLinkedOwed.Should().Be(200m);
            amexBefore.ViewedStatement!.PotLinkedTotal.Should().Be(200m);
            amexAfter.PotLinkedOwed.Should().Be(0m);
            amexAfter.TotalOwed.Should().Be(0m);
            (await OperationAsync(flights.OperationId)).IsPaid.Should().BeTrue();
        }
    }

    [Fact]
    [Trait("AC", "P62-F02-investment-withdrawal-on-statement-payment-03")]
    public async Task SeptemberStatementPaidInOctober_CountsTheChargeInSeptemberAndNothingInThePotsCategory()
    {
        await WithdrawByCardAsync(120m);

        await MarkPaidAsync(await SeptemberStatementIdAsync());

        using (new AssertionScope())
        {
            (await CategoryTotalAsync(9, "Viagem")).Should().Be(120m);
            (await CategoryTotalAsync(9, "Reserva")).Should().Be(0m);
            (await CategoryTotalAsync(10, "Reserva")).Should().Be(0m);
            (await BarclaysBalanceAsync(9)).Should().Be(1000m);
        }
    }

    [Fact]
    [Trait("AC", "P62-F02-investment-withdrawal-on-statement-payment-04")]
    public async Task UnmarkPaid_RemovesThePayment_AndBringsFromPotsBack()
    {
        var flights = await WithdrawByCardAsync(120m);
        var statementId = await SeptemberStatementIdAsync();
        await MarkPaidAsync(statementId);

        var unmarked = await Client.PostAsync($"{Api}/card-statements/{statementId}/unmark-paid", null);

        using (new AssertionScope())
        {
            unmarked.StatusCode.Should().Be(HttpStatusCode.OK);
            Repository.GetTransfers().Should().BeEmpty();
            (await BarclaysBalanceAsync(10)).Should().Be(1000m);
            (await AmexAsync()).PotLinkedOwed.Should().Be(120m);
            (await OperationAsync(flights.OperationId)).IsPaid.Should().BeFalse();
        }
    }
}
