using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardZeroPercentOfferAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "7a1e0000-0000-0000-0000-000000000001";
    private const string BarclaysId = "7a1e0000-0000-0000-0000-000000000002";
    private const string ReservaId = "7a1e0000-0000-0000-0000-000000000003";
    private const string InvestimentoId = "7a1e0000-0000-0000-0000-000000000101";
    private const string ExtrasId = "7a1e0000-0000-0000-0000-000000000201";
    private const string ViagemId = "7a1e0000-0000-0000-0000-000000000202";
    private const string ReservaCategoryId = "7a1e0000-0000-0000-0000-000000000203";
    private const string RobertDyasId = "7a1e0000-0000-0000-0000-000000000301";
    private const string TrackingKey = """, "ZeroPercentOffers": { "MinimumPurchase": 99.00, "LengthMonths": 4 }""";
    private const string OfferKey = """, "OfferEndDate": "2027-02-04" """;

    private static readonly DateTimeOffset TwelfthOfNovember = new(2026, 11, 12, 12, 0, 0, TimeSpan.Zero);

    public CardZeroPercentOfferAcceptanceTests()
        : base(timeProvider: TestClock.At(TwelfthOfNovember))
    {
    }

    private ICashFlowRepository Repository => Services.GetRequiredService<ICashFlowRepository>();

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-04")]
    public async Task SeededOffer_CountsInTotalsButNotInTheAmountToPay()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, OfferKey));

        var october = await StatementAsync(2026, 10);
        var detail = await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{PaypalId}/2026/10");

        using (new AssertionScope())
        {
            (await CategoryTotalAsync(2026, 10, "Extras")).Should().Be(102.94m);
            detail!.TotalOwed.Should().Be(102.94m);
            october.Total.Should().Be(102.94m);
            october.OutstandingTotal.Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-01")]
    public async Task PotWithdrawalByTrackedCard_IsSavedOnItsStatementWithNoOffer()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, OfferKey));

        var response = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals", new PotWithdrawalRequestDTO
        {
            PotId = Guid.Parse(InvestimentoId),
            Amount = 120m,
            Date = new DateOnly(2026, 11, 2),
            Description = "Flights",
            CreditCardId = Guid.Parse(PaypalId),
            StatementYear = 2026,
            StatementMonth = 11,
            CategoryId = Guid.Parse(ViagemId)
        });

        var detail = await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{PaypalId}/2026/11");
        var charge = Repository.GetExpenses().Should().ContainSingle(expense => expense.OperationId != null).Subject;

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            detail!.AllowedActions.Should().Contain("WithdrawFromPots");
            charge.CreditCard!.Id.Should().Be(Guid.Parse(PaypalId));
            charge.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
            charge.OfferEndDate.Should().BeNull();
        }
    }

    [Fact]
    public async Task FileWithoutOffers_LoadsUnchangedAtVersion5()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(trackingKey: "", offerKey: ""));

        var october = await StatementAsync(2026, 10);
        var paypal = Repository.GetAccounts().Single(account => account.Id == Guid.Parse(PaypalId));
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = new DateOnly(2026, 11, 8),
            Description = "Lunch",
            Value = 12m,
            CategoryId = Guid.Parse(ExtrasId),
            CreditCardId = Guid.Parse(PaypalId)
        });
        var saved = SavedCashFlowData();
        using var savedDocument = JsonDocument.Parse(saved);

        using (new AssertionScope())
        {
            response.IsSuccessStatusCode.Should().BeTrue();
            paypal.TracksZeroPercentOffers.Should().BeFalse();
            Repository.GetExpenses().Should().OnlyContain(expense => expense.OfferEndDate == null);
            october.OutstandingTotal.Should().Be(102.94m);
            saved.Should().NotContain("ZeroPercentOffers").And.NotContain("OfferEndDate");
            savedDocument.RootElement.GetProperty("Version").GetInt32().Should().Be(5);
        }
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-01")]
    public async Task SaveCard_WithTracking_ReturnsTheRule()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(trackingKey: "", offerKey: ""));

        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: true, months: 4));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            response.IsSuccessStatusCode.Should().BeTrue();
            paypal.TracksZeroPercentOffers.Should().BeTrue();
            paypal.ZeroPercentOfferMinimumPurchase.Should().Be(99.00m);
            paypal.ZeroPercentOfferMonths.Should().Be(4);
            paypal.HasZeroPercentOfferCharges.Should().BeFalse();
        }
    }

    [Theory]
    [Trait("AC", "P74-F02-zero-percent-offers-01")]
    [InlineData(0)]
    [InlineData(121)]
    public async Task SaveCard_OfferLengthOutOfRange_Returns400(int months)
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, offerKey: ""));

        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: true, months));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Enter a number of months from 1 to 120.");
            paypal.ZeroPercentOfferMonths.Should().Be(4);
        }
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-02")]
    public async Task TurnTrackingOff_WithAnOffer_Returns400()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, OfferKey));

        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: false, months: null));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync())
                .Should().Contain("This card has 0% offers or part payments. Remove them before turning tracking off.");
            paypal.TracksZeroPercentOffers.Should().BeTrue();
            paypal.HasZeroPercentOfferCharges.Should().BeTrue();
        }
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-05")]
    public async Task EndDateOnOrBeforeTheChargeDate_Returns400_YearsAfter_IsAccepted()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, offerKey: ""));

        var onTheChargeDate = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(120m, new DateOnly(2026, 11, 8)));
        var beforeIt = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(120m, new DateOnly(2026, 11, 7)));
        var yearsAfter = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(120m, new DateOnly(2031, 11, 8)));
        var saved = await yearsAfter.Content.ReadFromJsonAsync<ExpenseDTO>();

        using (new AssertionScope())
        {
            onTheChargeDate.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await onTheChargeDate.Content.ReadAsStringAsync()).Should().Contain("The offer must end after the purchase date.");
            beforeIt.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await beforeIt.Content.ReadAsStringAsync()).Should().Contain("The offer must end after the purchase date.");
            yearsAfter.IsSuccessStatusCode.Should().BeTrue();
            saved!.OfferEndDate.Should().Be(new DateOnly(2031, 11, 8));
        }
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-06")]
    public async Task BelowTheMinimum_Returns400_AndCountsInTheAmountToPay()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, offerKey: ""));

        var belowWithOffer = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(98.99m, new DateOnly(2027, 3, 8)));
        var belowWithoutOffer = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(98.99m, offerEndDate: null));
        var atTheMinimum = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(99.00m, new DateOnly(2027, 3, 8)));
        var saved = await atTheMinimum.Content.ReadFromJsonAsync<ExpenseDTO>();
        var november = await StatementAsync(2026, 11);

        using (new AssertionScope())
        {
            belowWithOffer.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await belowWithOffer.Content.ReadAsStringAsync()).Should().Contain("0% offers on this card need a purchase of at least £99.00.");
            belowWithoutOffer.IsSuccessStatusCode.Should().BeTrue();
            atTheMinimum.IsSuccessStatusCode.Should().BeTrue();
            saved!.OfferEndDate.Should().Be(new DateOnly(2027, 3, 8));
            november.Total.Should().Be(197.99m);
            november.OutstandingTotal.Should().Be(98.99m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-09")]
    public async Task ChargeMovedToItsPurchaseStatementAndTicked_AddsNothingToItsAmountToPay()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, offerKey: "", invoiceDate: "2027-02-01"));

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{RobertDyasId}", RobertDyasUpdate(new DateOnly(2027, 2, 4)));
        var saved = await response.Content.ReadFromJsonAsync<ExpenseDTO>();
        var october = await StatementAsync(2026, 10);

        using (new AssertionScope())
        {
            response.IsSuccessStatusCode.Should().BeTrue();
            saved!.InvoiceDate.Should().Be(new DateOnly(2026, 10, 1));
            saved.OfferEndDate.Should().Be(new DateOnly(2027, 2, 4));
            october.Total.Should().Be(102.94m);
            october.OutstandingTotal.Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F02-zero-percent-offers-11")]
    public async Task RemovingTheOffer_PutsTheFullAmountBackIntoTheAmountToPay()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(TrackingKey, OfferKey));
        var before = await StatementAsync(2026, 10);

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{RobertDyasId}", RobertDyasUpdate(offerEndDate: null));
        var after = await StatementAsync(2026, 10);

        using (new AssertionScope())
        {
            response.IsSuccessStatusCode.Should().BeTrue();
            before.OutstandingTotal.Should().Be(0m);
            after.OutstandingTotal.Should().Be(102.94m);
            Repository.GetExpenses().Single().OfferEndDate.Should().BeNull();
        }
    }

    private static ExpenseCreateDTO Charge(decimal value, DateOnly? offerEndDate) => new()
    {
        Date = new DateOnly(2026, 11, 8),
        Description = "Argos",
        Value = value,
        CategoryId = Guid.Parse(ExtrasId),
        CreditCardId = Guid.Parse(PaypalId),
        OfferEndDate = offerEndDate
    };

    private static ExpenseUpdateDTO RobertDyasUpdate(DateOnly? offerEndDate) => new()
    {
        Date = new DateOnly(2026, 10, 4),
        Description = "Robert Dyas",
        Value = 102.94m,
        CategoryId = Guid.Parse(ExtrasId),
        CreditCardId = Guid.Parse(PaypalId),
        InvoiceDate = new DateOnly(2026, 10, 1),
        OfferEndDate = offerEndDate
    };

    private static AccountUpdateDTO PaypalUpdate(bool tracks, int? months) => new()
    {
        TemplateName = "CreditCard",
        Name = "Paypal Credit",
        Currency = "GBP",
        IsActive = true,
        TracksZeroPercentOffers = tracks,
        ZeroPercentOfferMinimumPurchase = tracks ? 99.00m : null,
        ZeroPercentOfferMonths = months
    };

    private async Task<AccountDTO> PaypalAsync() =>
        (await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts"))!
            .Single(account => account.Id == Guid.Parse(PaypalId));

    private async Task<AccountStatementDTO> StatementAsync(int year, int month) =>
        (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements"))!
            .Single(statement => statement.Year == year && statement.Month == month);

    private async Task<decimal> CategoryTotalAsync(int year, int month, string category)
    {
        var totals = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/{year}/{month}/category-totals");
        return totals!.Where(total => total.Category == category).Sum(total => total.TotalValue);
    }

    private static string SeededData(string trackingKey, string offerKey, string invoiceDate = "2026-10-01") => $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null{{trackingKey}} },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null },
            { "Id": "{{ReservaId}}", "Name": "Reserva", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [
              { "Id": "{{InvestimentoId}}", "Name": "Investimento", "IsActive": true, "SplitPercentage": 100 }
            ], "CategoryId": "{{ReservaCategoryId}}" }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{ViagemId}}", "Name": "Viagem", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{ReservaCategoryId}}", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            { "Id": "{{RobertDyasId}}", "Date": "2026-10-04", "Description": "Robert Dyas", "Value": 102.94, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-10-04", "InvoiceDate": "{{invoiceDate}}", "RoundUpAmount": null, "CountsAsTithe": true{{offerKey}} }
          ],
          "ReserveMovements": [
            { "Id": "7a1e0000-0000-0000-0000-000000000401", "BucketId": "{{InvestimentoId}}", "Amount": 500, "Date": "2026-09-01", "Description": "Split", "IncomeId": null }
          ],
          "Version": 5
        }
        """;
}
