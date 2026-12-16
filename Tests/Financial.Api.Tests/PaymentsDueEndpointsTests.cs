using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Net;
using System.Net.Http.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class PaymentsDueEndpointsTests : ApiEndpointTests
{
    private const string PaypalId = "7a1f0000-0000-0000-0000-000000000001";
    private const string ExtrasId = "7a1f0000-0000-0000-0000-000000000201";

    private static readonly DateTimeOffset TwentySeventhOfDecember = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    public PaymentsDueEndpointsTests()
        : base(timeProvider: TestClock.At(TwentySeventhOfDecember))
    {
    }

    private async Task<T> GetAsync<T>(string path) => (await Client.GetFromJsonAsync<T>($"{Api}/{path}"))!;

    [Fact]
    public async Task GetPaymentsDue_NoQualifyingPayments_ReturnsEmptyArray()
    {
        var response = await Client.GetAsync("/api/v1/financial/payments-due");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payments = await response.Content.ReadFromJsonAsync<List<PaymentDueDTO>>();
        payments.Should().BeEmpty();
    }

    [Fact]
    public async Task TrackedCard_MatchesStatementsAndBreakdown()
    {
        ReplaceCashFlowDataBeforeStart(TrackedCardData());

        var payments = await GetAsync<List<PaymentDueDTO>>("payments-due");
        var statements = await GetAsync<List<AccountStatementDTO>>($"accounts/{PaypalId}/statements");
        var breakdown = await GetAsync<CardBreakdownDTO>($"accounts/{PaypalId}/breakdown");

        using (new AssertionScope())
        {
            payments.Select(payment => (payment.Type, payment.DueDate, payment.DaysRemaining, payment.Amount, payment.OffersEndingSoon)).Should().Equal(
                ("CreditCard", new DateOnly(2026, 11, 30), -27, 30.00m, 0),
                ("CreditCardOffer", new DateOnly(2026, 12, 29), 2, 102.94m, 0),
                ("CreditCard", new DateOnly(2026, 12, 30), 3, 113.24m, 1));
            statements.Where(statement => statement.RemainingRequired > 0m)
                .Select(statement => (statement.Status, statement.DueDate, statement.RemainingRequired)).Should().BeEquivalentTo(
                [
                    ("Overdue", payments[0].DueDate, payments[0].Amount),
                    ("Unpaid", payments[2].DueDate, payments[2].Amount)
                ]);
            breakdown.Warnings.Single(warning => warning.Kind == "Overdue").Should().BeEquivalentTo(
                new { Date = payments[0].DueDate, payments[0].Amount });
            breakdown.Lines.Single(line => line.Kind == "Offer").Should().BeEquivalentTo(
                new { OfferEndDate = payments[1].DueDate, payments[1].Amount, Description = payments[1].OfferDescription });
            breakdown.ToPay.Should().BeEquivalentTo(new { payments[2].DueDate, payments[2].Amount });
        }
    }

    private static string Charge(string id, string date, string invoiceDate, string value, string description, string offerKey = "") => $$"""
        { "Id": "{{id}}", "Date": "{{date}}", "Description": "{{description}}", "Value": {{value}}, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "{{date}}", "InvoiceDate": "{{invoiceDate}}", "RoundUpAmount": null, "CountsAsTithe": true{{offerKey}} }
        """;

    private static string TrackedCardData() => $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "ZeroPercentOffers": { "MinimumPurchase": 99.00, "LengthMonths": 4 }, "MinimumPayment": { "Percentage": 2.00, "LowestAmount": 5.00 } }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            {{Charge("7a1f0000-0000-0000-0000-000000000301", "2026-10-04", "2026-10-01", "102.94", "Robert Dyas", """, "OfferEndDate": "2026-12-29" """)}},
            {{Charge("7a1f0000-0000-0000-0000-000000000302", "2026-11-03", "2026-11-01", "30.00", "Tesco")}},
            {{Charge("7a1f0000-0000-0000-0000-000000000303", "2026-11-18", "2026-12-01", "113.24", "UNIQLO")}}
          ],
          "CardStatements": [
            { "Id": "7a1f0000-0000-0000-0000-000000000501", "CreditCardId": "{{PaypalId}}", "Year": 2026, "Month": 10, "IsPaid": false, "DueDate": null, "SettledOn": "2026-10-10" }
          ],
          "Version": 5
        }
        """;
}
