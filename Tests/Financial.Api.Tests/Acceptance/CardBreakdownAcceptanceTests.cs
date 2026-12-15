using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardBreakdownAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "7a1f0000-0000-0000-0000-000000000001";
    private const string BarclaysId = "7a1f0000-0000-0000-0000-000000000002";
    private const string AmexId = "7a1f0000-0000-0000-0000-000000000003";
    private const string UnknownId = "7a1f0000-0000-0000-0000-000000000099";
    private const string ExtrasId = "7a1f0000-0000-0000-0000-000000000201";
    private const string RobertDyasId = "7a1f0000-0000-0000-0000-000000000301";

    private static readonly DateTimeOffset EleventhOfDecember = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    public CardBreakdownAcceptanceTests()
        : base(timeProvider: TestClock.At(EleventhOfDecember))
    {
        ReplaceCashFlowDataBeforeStart(SeededData());
    }

    private async Task<CardBreakdownDTO> BreakdownAsync() =>
        (await Client.GetFromJsonAsync<CardBreakdownDTO>($"{Api}/accounts/{PaypalId}/breakdown"))!;

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-02")]
    public async Task DecemberStatement_OnThe11th()
    {
        var breakdown = await BreakdownAsync();

        breakdown.Should().BeEquivalentTo(new CardBreakdownDTO
        {
            Currency = "GBP",
            TotalOwed = 211.18m,
            AddsUp = true,
            ToPay = new() { Year = 2026, Month = 12, DueDate = new DateOnly(2026, 12, 30), Amount = 113.24m, MinimumPayment = 5.00m },
            Lines =
            [
                new() { Kind = "Statement", Amount = 113.24m, Year = 2026, Month = 12, DueDate = new DateOnly(2026, 12, 30) },
                new()
                {
                    Kind = "Offer",
                    Amount = 97.94m,
                    Year = 2026,
                    Month = 10,
                    ExpenseId = Guid.Parse(RobertDyasId),
                    Description = "Robert Dyas",
                    PurchaseDate = new DateOnly(2026, 10, 4),
                    OfferEndDate = new DateOnly(2027, 2, 5),
                    DaysLeft = 56
                }
            ],
            Warnings = []
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task TypedDueDate_MovesTheBreakdown()
    {
        var saved = await Client.PutAsJsonAsync(
            $"{Api}/accounts/{PaypalId}/statements/2026/12/due-date", new StatementDueDateUpdateDTO { DueDate = new DateOnly(2026, 12, 18) });

        var breakdown = await BreakdownAsync();

        using (new AssertionScope())
        {
            saved.IsSuccessStatusCode.Should().BeTrue();
            breakdown.ToPay!.DueDate.Should().Be(new DateOnly(2026, 12, 18));
            breakdown.Lines[0].DueDate.Should().Be(new DateOnly(2026, 12, 18));
            breakdown.Warnings.Should().ContainSingle().Which.Should().BeEquivalentTo(new CardWarningDTO
            {
                Kind = "DueSoon",
                Date = new DateOnly(2026, 12, 18),
                Amount = 113.24m,
                Year = 2026,
                Month = 12,
                MinimumMissed = false,
                HasOpenOffer = false
            });
        }
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-14")]
    [InlineData(AmexId, HttpStatusCode.BadRequest, "Only a card that tracks part payments has a breakdown.")]
    [InlineData(BarclaysId, HttpStatusCode.BadRequest, "Only a card that tracks part payments has a breakdown.")]
    [InlineData(UnknownId, HttpStatusCode.NotFound, "was not found")]
    public async Task AccountWithoutABreakdown_IsRefused(string accountId, HttpStatusCode status, string message)
    {
        var response = await Client.GetAsync($"{Api}/accounts/{accountId}/breakdown");

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(status);
            (await response.Content.ReadAsStringAsync()).Should().Contain(message);
        }
    }

    private static string Charge(string id, string date, string invoiceDate, string value, string description, string offerKey = "") => $$"""
        { "Id": "{{id}}", "Date": "{{date}}", "Description": "{{description}}", "Value": {{value}}, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "{{date}}", "InvoiceDate": "{{invoiceDate}}", "RoundUpAmount": null, "CountsAsTithe": true{{offerKey}} }
        """;

    private static string SeededData() => $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "ZeroPercentOffers": { "MinimumPurchase": 99.00, "LengthMonths": 4 }, "MinimumPayment": { "Percentage": 2.00, "LowestAmount": 5.00 } },
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            {{Charge(RobertDyasId, "2026-10-04", "2026-10-01", "102.94", "Robert Dyas", """, "OfferEndDate": "2027-02-05" """)}},
            {{Charge("7a1f0000-0000-0000-0000-000000000302", "2026-11-08", "2026-12-01", "38.03", "SHEIN")}},
            {{Charge("7a1f0000-0000-0000-0000-000000000303", "2026-11-18", "2026-12-01", "16.26", "UNIQLO")}},
            {{Charge("7a1f0000-0000-0000-0000-000000000304", "2026-11-25", "2026-12-01", "58.95", "Sonic Dental")}}
          ],
          "CardStatements": [
            { "Id": "7a1f0000-0000-0000-0000-000000000501", "CreditCardId": "{{PaypalId}}", "Year": 2026, "Month": 10, "IsPaid": false, "DueDate": null, "SettledOn": "2026-10-10" }
          ],
          "Transfers": [
            { "Id": "7a1f0000-0000-0000-0000-000000000401", "Date": "2026-11-30", "SourceAccountId": "{{BarclaysId}}", "DestinationAccountId": "{{PaypalId}}", "Amount": 5.00 }
          ],
          "Version": 5
        }
        """;
}
