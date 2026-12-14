using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardPartPaymentAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "7a1f0000-0000-0000-0000-000000000001";
    private const string BarclaysId = "7a1f0000-0000-0000-0000-000000000002";
    private const string ExtrasId = "7a1f0000-0000-0000-0000-000000000201";
    private const string PaymentId = "7a1f0000-0000-0000-0000-000000000401";
    private const string MinimumRuleKey = """, "MinimumPayment": { "Percentage": 2.00, "LowestAmount": 5.00 }""";
    private const string PaymentTransfer = $$"""
        { "Id": "{{PaymentId}}", "Date": "2026-10-20", "SourceAccountId": "{{BarclaysId}}", "DestinationAccountId": "{{PaypalId}}", "Amount": 78.01 }
        """;

    private static readonly DateTimeOffset FifteenthOfNovember = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    public CardPartPaymentAcceptanceTests()
        : base(timeProvider: TestClock.At(FifteenthOfNovember))
    {
    }

    private ICashFlowRepository Repository => Services.GetRequiredService<ICashFlowRepository>();

    [Fact]
    [Trait("AC", "P74-F03-part-payments-01")]
    public async Task SaveRuleWithoutPercentage_ReturnsIt()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(minimumRuleKey: "", transfers: ""));

        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: true, percentage: null, lowestAmount: 5.00m));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            response.IsSuccessStatusCode.Should().BeTrue();
            paypal.MinimumPaymentPercentage.Should().BeNull();
            paypal.LowestMinimumPayment.Should().Be(5.00m);
        }
    }

    [Theory]
    [Trait("AC", "P74-F03-part-payments-02")]
    [InlineData(0)]
    [InlineData(100.01)]
    public async Task PercentageOutOfRange_Returns400(double percentage)
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, transfers: ""));

        var response = await Client.PutAsJsonAsync(
            $"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: true, (decimal)percentage, lowestAmount: 5.00m));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync())
                .Should().Contain("Enter a percentage from 0.01 to 100 with up to 2 decimal places, or leave it empty.");
            paypal.MinimumPaymentPercentage.Should().Be(2.00m);
        }
    }

    [Fact]
    public async Task Statements_ShowFiguresAndOpenRow()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));

        var statements = await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements");
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            statements!.Select(statement => statement.Month).Should().Equal(12, 11, 10);
            statements[0].Should().BeEquivalentTo(new
            {
                ClosingDate = new DateOnly(2026, 12, 5), Status = "Open", StandardBalance = 20.00m, AmountPaid = 0m,
                StatementBalance = (decimal?)null, MinimumPayment = (decimal?)null, RequiredAmount = (decimal?)null, RemainingRequired = (decimal?)null
            });
            statements[1].Should().BeEquivalentTo(new
            {
                DueDate = new DateOnly(2026, 11, 30), Status = "Unpaid", StatementBalance = 77.86m, StandardBalance = 0m,
                MinimumPayment = 5.00m, MinimumPaymentSource = "Estimated", RequiredAmount = 5.00m, RemainingRequired = 5.00m
            });
            statements[2].Should().BeEquivalentTo(new
            {
                Status = "Paid", StatementBalance = 155.87m, StandardBalance = 52.93m, RequiredAmount = 52.93m, AmountPaid = 78.01m
            });
            paypal.HasRecordedCardPayments.Should().BeTrue();
            paypal.ZeroPercentOffersOwed.Should().Be(77.86m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-20")]
    public async Task TrackingOffWithPayments_Returns400_AllowedOnceRemoved()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer, offerKey: ""));

        var refused = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: false, percentage: null, lowestAmount: null));
        Repository.DeleteTransfer(Guid.Parse(PaymentId));
        var allowed = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: false, percentage: null, lowestAmount: null));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await refused.Content.ReadAsStringAsync())
                .Should().Contain("This card has 0% offers or part payments. Remove them before turning tracking off.");
            allowed.IsSuccessStatusCode.Should().BeTrue();
            paypal.TracksZeroPercentOffers.Should().BeFalse();
            paypal.LowestMinimumPayment.Should().BeNull();
            paypal.HasRecordedCardPayments.Should().BeFalse();
        }
    }

    private static AccountUpdateDTO PaypalUpdate(bool tracks, decimal? percentage, decimal? lowestAmount) => new()
    {
        TemplateName = "CreditCard",
        Name = "Paypal Credit",
        Currency = "GBP",
        IsActive = true,
        StatementClosingDay = 5,
        PaymentDueDays = 25,
        TracksZeroPercentOffers = tracks,
        ZeroPercentOfferMinimumPurchase = tracks ? 99.00m : null,
        ZeroPercentOfferMonths = tracks ? 4 : null,
        MinimumPaymentPercentage = percentage,
        LowestMinimumPayment = lowestAmount
    };

    private async Task<AccountDTO> PaypalAsync() =>
        (await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts"))!
            .Single(account => account.Id == Guid.Parse(PaypalId));

    private static string SeededData(string minimumRuleKey, string transfers, string offerKey = """, "OfferEndDate": "2027-02-04" """) => $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "ZeroPercentOffers": { "MinimumPurchase": 99.00, "LengthMonths": 4 }{{minimumRuleKey}} },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            { "Id": "7a1f0000-0000-0000-0000-000000000301", "Date": "2026-10-04", "Description": "Robert Dyas", "Value": 102.94, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-10-04", "InvoiceDate": "2026-10-01", "RoundUpAmount": null, "CountsAsTithe": true{{offerKey}} },
            { "Id": "7a1f0000-0000-0000-0000-000000000302", "Date": "2026-10-03", "Description": "Argos", "Value": 52.93, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-10-03", "InvoiceDate": "2026-10-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "7a1f0000-0000-0000-0000-000000000303", "Date": "2026-11-08", "Description": "Tesco", "Value": 20.00, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-11-08", "InvoiceDate": "2026-12-01", "RoundUpAmount": null, "CountsAsTithe": true }
          ],
          "Transfers": [
            {{transfers}}
          ],
          "Version": 5
        }
        """;
}
