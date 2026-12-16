using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardTotalsExcludingPendingAcceptanceTests : ApiEndpointTests
{
    private const string AmexId = "7c1e0000-0000-0000-0000-000000000001";
    private const string PaypalId = "7c1e0000-0000-0000-0000-000000000002";
    private const string BarclaysId = "7c1e0000-0000-0000-0000-000000000003";
    private const string ExtrasId = "7c1e0000-0000-0000-0000-000000000201";
    private const string AmexDecemberId = "7c1e0000-0000-0000-0000-000000000501";

    private static readonly DateOnly OnTheDecemberStatement = new(2026, 12, 2);
    private static readonly DateOnly OnTheJanuaryStatement = new(2026, 12, 8);

    public CardTotalsExcludingPendingAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero)))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P76-F03-totals-01")]
    public async Task APendingCharge_IsLeftOutOfBothAmounts()
    {
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 300m);
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 50m, isPending: true);

        (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 350m, StatementExcluding: 300m, Total: 350m, TotalExcluding: 300m));
    }

    [Fact]
    [Trait("AC", "P76-F03-totals-02")]
    public async Task AnotherStatementsCharge_ChangesOnlyTotalOwed()
    {
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 300m);
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 50m, isPending: true);
        await AddChargeAsync(AmexId, OnTheJanuaryStatement, 500m);

        (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 350m, StatementExcluding: 300m, Total: 850m, TotalExcluding: 800m));
    }

    [Fact]
    [Trait("AC", "P76-F03-totals-03")]
    public async Task APendingChargeOnTheNextStatement_IsLeftOutThere()
    {
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 300m);
        await AddChargeAsync(AmexId, OnTheJanuaryStatement, 50m, isPending: true);

        using (new AssertionScope())
        {
            (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 300m, StatementExcluding: 300m, Total: 350m, TotalExcluding: 300m));
            (await JanuaryAsync(AmexId)).Should().Be(new Header(Statement: 50m, StatementExcluding: 0m, Total: 350m, TotalExcluding: 300m));
        }
    }

    [Fact]
    [Trait("AC", "P76-F03-totals-04")]
    public async Task ConfirmingTheCharge_BringsTheAmountsTogether()
    {
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 300m);
        var pending = await AddChargeAsync(AmexId, OnTheDecemberStatement, 50m, isPending: true);

        (await Client.PostAsync($"{Api}/expenses/{pending.Id}/confirm", content: null)).EnsureSuccessStatusCode();

        (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 350m, StatementExcluding: 350m, Total: 350m, TotalExcluding: 350m));
    }

    [Fact]
    [Trait("AC", "P76-F03-totals-05")]
    public async Task NoPendingCharges_RepeatsTheMainAmounts()
    {
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 300m);

        (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 300m, StatementExcluding: 300m, Total: 300m, TotalExcluding: 300m));
    }

    [Theory]
    [Trait("AC", "P76-F03-totals-10")]
    [InlineData(AmexId)]
    [InlineData(PaypalId)]
    public async Task MarkingAChargePending_ChangesNoOtherRead(string cardId)
    {
        await AddChargeAsync(cardId, OnTheDecemberStatement, 300m);
        var charge = await AddChargeAsync(cardId, OnTheDecemberStatement, 50m);
        var before = await OtherReadsAsync();

        await MarkPendingAsync(charge);

        using (new AssertionScope())
        {
            (await DecemberAsync(cardId)).Should().Be(new Header(Statement: 350m, StatementExcluding: 300m, Total: 350m, TotalExcluding: 300m));
            (await OtherReadsAsync()).Should().Equal(before);
            before["payments-due"].Should().Contain("2026-12-18");
        }
    }

    [Fact]
    [Trait("AC", "P76-F03-totals-13")]
    public async Task PayingAStatementWithAPendingCharge_LeavesCreditExcludingPending()
    {
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 300m);
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 50m, isPending: true);

        var response = await Client.PostAsJsonAsync(
            $"{Api}/card-statements/{AmexDecemberId}/mark-paid", new MarkCardStatementPaidDTO { PaymentSourceBankId = Guid.Parse(BarclaysId) });
        response.EnsureSuccessStatusCode();

        (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 0m, StatementExcluding: null, Total: 0m, TotalExcluding: -50m));
    }

    [Fact]
    public async Task ExcludingPending_OnACardWithCredit_EqualsTheFiguresAfterDeletingThePendingCharge()
    {
        await AddChargeAsync(AmexId, new DateOnly(2026, 11, 2), -80m);
        await AddChargeAsync(AmexId, OnTheDecemberStatement, 40m);
        await AddChargeAsync(AmexId, OnTheJanuaryStatement, 200m);
        var pending = await AddChargeAsync(AmexId, OnTheDecemberStatement, 50m, isPending: true);
        var december = await DecemberAsync(AmexId);
        var january = await JanuaryAsync(AmexId);

        await DeleteAsync(pending);

        using (new AssertionScope())
        {
            december.Should().Be(new Header(Statement: 10m, StatementExcluding: 0m, Total: 210m, TotalExcluding: 160m));
            january.Should().Be(new Header(Statement: 200m, StatementExcluding: 160m, Total: 210m, TotalExcluding: 160m));
            (await DecemberAsync(AmexId)).Should().Be(new Header(Statement: 0m, StatementExcluding: 0m, Total: 160m, TotalExcluding: 160m));
            (await JanuaryAsync(AmexId)).Should().Be(new Header(Statement: 160m, StatementExcluding: 160m, Total: 160m, TotalExcluding: 160m));
        }
    }

    [Fact]
    public async Task ExcludingPending_OnACardTrackingPartPayments_EqualsTheFiguresAfterDeletingThePendingCharges()
    {
        var (charge, offer) = await PartPaidPaypalWithPendingChargesAsync();
        var december = await DecemberAsync(PaypalId);

        await DeleteAsync(charge);
        await DeleteAsync(offer);

        using (new AssertionScope())
        {
            december.Should().Be(new Header(Statement: 230m, StatementExcluding: 180m, Total: 6230m, TotalExcluding: 180m));
            (await DecemberAsync(PaypalId)).Should().Be(new Header(Statement: 180m, StatementExcluding: 180m, Total: 180m, TotalExcluding: 180m));
        }
    }

    [Fact]
    public async Task WithPendingCharges_TheHeaderMatchesTheStatementsTabAndTheAccountsOverview()
    {
        await PartPaidPaypalWithPendingChargesAsync();

        var header = await DecemberAsync(PaypalId);
        var statements = await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements");
        var overview = await Client.GetFromJsonAsync<AccountGroupSummaryDTO>($"{Api}/accounts/groups/default/summary/2026/12");

        using (new AssertionScope())
        {
            header.Should().BeEquivalentTo(new { Statement = 230m, Total = 6230m });
            statements!.Single(statement => statement is { Year: 2026, Month: 12 }).OutstandingTotal.Should().Be(230m);
            overview!.Members.Single(member => member.AccountId == Guid.Parse(PaypalId)).TotalOwed.Should().Be(6230m);
        }
    }

    private sealed record Header(decimal Statement, decimal? StatementExcluding, decimal? Total, decimal? TotalExcluding);

    private Task<Header> DecemberAsync(string cardId) => HeaderAsync(cardId, 2026, 12);

    private Task<Header> JanuaryAsync(string cardId) => HeaderAsync(cardId, 2027, 1);

    private async Task<Header> HeaderAsync(string cardId, int year, int month)
    {
        var detail = (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{cardId}/{year}/{month}"))!;
        return new Header(
            detail.ViewedStatement!.OutstandingTotal, detail.StatementAmountExcludingPending, detail.TotalOwed, detail.TotalOwedExcludingPending);
    }

    private async Task<Dictionary<string, string>> OtherReadsAsync()
    {
        var reads = new Dictionary<string, string>();
        foreach (var path in new[]
                 {
                     $"accounts/{AmexId}/statements", $"accounts/{PaypalId}/statements", $"accounts/{PaypalId}/breakdown", "payments-due",
                     "accounts/groups/default/summary/2026/12", "accounts/groups/by-template/2026/12"
                 })
        {
            var response = await Client.GetAsync($"{Api}/{path}");
            response.EnsureSuccessStatusCode();
            reads[path] = await response.Content.ReadAsStringAsync();
        }

        return reads;
    }

    private async Task<(ExpenseDTO Charge, ExpenseDTO Offer)> PartPaidPaypalWithPendingChargesAsync()
    {
        await AddChargeAsync(PaypalId, OnTheDecemberStatement, 300m);
        var charge = await AddChargeAsync(PaypalId, OnTheDecemberStatement, 50m, isPending: true);
        var offer = await AddChargeAsync(PaypalId, OnTheDecemberStatement, 6000m, isPending: true, offerEndDate: new DateOnly(2027, 4, 2));
        var payment = await Client.PostAsJsonAsync($"{Api}/accounts/card-payments", new CardPaymentRequestDTO
        {
            CardId = Guid.Parse(PaypalId),
            BankId = Guid.Parse(BarclaysId),
            Date = new DateOnly(2026, 12, 10),
            Amount = 120m
        });
        payment.EnsureSuccessStatusCode();
        return (charge, offer);
    }

    private async Task<ExpenseDTO> AddChargeAsync(
        string cardId, DateOnly date, decimal value, bool isPending = false, DateOnly? offerEndDate = null)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = date,
            Description = "Train tickets",
            Value = value,
            CategoryId = Guid.Parse(ExtrasId),
            CreditCardId = Guid.Parse(cardId),
            OfferEndDate = offerEndDate,
            IsPending = isPending
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private async Task MarkPendingAsync(ExpenseDTO charge)
    {
        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{charge.Id}", new ExpenseUpdateDTO
        {
            Date = charge.Date,
            Description = charge.Description,
            Value = charge.Value,
            CategoryId = charge.CategoryId,
            CreditCardId = charge.CreditCardId,
            CountsAsTithe = charge.CountsAsTithe,
            IsPending = true
        });
        response.EnsureSuccessStatusCode();
    }

    private async Task DeleteAsync(ExpenseDTO charge) =>
        (await Client.DeleteAsync($"{Api}/expenses/{charge.Id}")).EnsureSuccessStatusCode();

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "TracksPendingCharges": true },
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "ZeroPercentOffers": { "MinimumPurchase": 99.00, "LengthMonths": 4 }, "MinimumPayment": { "Percentage": 2.00, "LowestAmount": 5.00 }, "TracksPendingCharges": true },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [],
          "CardStatements": [
            { "Id": "{{AmexDecemberId}}", "CreditCardId": "{{AmexId}}", "Year": 2026, "Month": 12, "IsPaid": false, "DueDate": "2026-12-18" },
            { "Id": "7c1e0000-0000-0000-0000-000000000502", "CreditCardId": "{{PaypalId}}", "Year": 2026, "Month": 12, "IsPaid": false, "DueDate": "2026-12-18" }
          ],
          "Version": 5
        }
        """;
}
