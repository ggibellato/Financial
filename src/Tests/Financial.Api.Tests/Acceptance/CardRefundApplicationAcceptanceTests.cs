using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardRefundApplicationAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "7f050000-0000-0000-0000-000000000001";
    private const string BarclaysId = "7f050000-0000-0000-0000-000000000002";
    private const string AmexId = "7f050000-0000-0000-0000-000000000003";
    private const string ExtrasId = "7f050000-0000-0000-0000-000000000201";
    private const string BackmarketId = "7f050000-0000-0000-0000-000000000301";
    private const string RobertDyasId = "7f050000-0000-0000-0000-000000000302";

    public CardRefundApplicationAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero)))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-01")]
    public async Task ApplyWayfairRefund()
    {
        await RecordAsync(new DateOnly(2026, 11, 8), 60m, "SHEIN");
        var wayfair = await RecordAsync(new DateOnly(2026, 11, 27), 192.99m, "Wayfair", new DateOnly(2027, 3, 27));
        var before = await BreakdownAsync();
        var refund = await RecordAsync(new DateOnly(2026, 12, 4), -192.99m, "Wayfair refund");

        var suggested = await ApplicationAsync(refund.Id);
        var applied = await ApplyAsSuggestedAsync(refund.Id);
        var after = await BreakdownAsync();

        using (new AssertionScope())
        {
            suggested.Targets.Where(target => target.SuggestedAmount > 0m).Should().ContainSingle()
                .Which.Should().BeEquivalentTo(new { Kind = "Offer", ChargeId = wayfair.Id, SuggestedAmount = 192.99m });
            applied.Should().BeEquivalentTo(new { Status = "Applied", NotApplied = 0m });
            before.Lines.Should().Contain(line => line.ExpenseId == wayfair.Id && line.Amount == 192.99m);
            after.Lines.Should().BeEquivalentTo(before.Lines.Where(line => line.ExpenseId != wayfair.Id), options => options.WithStrictOrdering());
            after.Should().BeEquivalentTo(new { TotalOwed = before.TotalOwed - 192.99m, AddsUp = true });
        }
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-03")]
    [Trait("AC", "P74-F05-refund-applications-05")]
    [InlineData(0, 80, "NotApplied")]
    [InlineData(60, 20, "PartlyApplied")]
    public async Task NotApplied_RaisesTheTotalEverywhere(int toTheStatement, int notApplied, string status)
    {
        await RecordAsync(new DateOnly(2026, 11, 8), 60m, "SHEIN");
        var refund = await RecordAsync(new DateOnly(2026, 12, 8), -80m, "SHEIN refund");
        var before = await TotalsAsync();
        var categoryTotals = await Client.GetStringAsync($"{Api}/expenses/month/2027/1/category-totals");

        var applied = await ApplyAsync(refund.Id, toTheStatement == 0 ? [] : [DecemberStatement(toTheStatement)]);

        using (new AssertionScope())
        {
            before.Should().Be(new Totals(191.14m, 191.14m, 191.14m, AddsUp: true));
            applied.Should().BeEquivalentTo(new { Status = status, NotApplied = (decimal)notApplied });
            (await TotalsAsync()).Should().Be(
                new Totals(191.14m + notApplied, 191.14m + notApplied, 191.14m + notApplied, AddsUp: true));
            categoryTotals.Should().Contain("-80");
            (await Client.GetStringAsync($"{Api}/expenses/month/2027/1/category-totals")).Should().Be(categoryTotals);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-07")]
    public async Task ChangingAndRemovingAChoice_IsSavedAndMovesTheFigures()
    {
        await RecordAsync(new DateOnly(2026, 11, 8), 60m, "SHEIN");
        var refund = await RecordAsync(new DateOnly(2026, 12, 8), -60m, "SHEIN refund");
        var undecided = await BreakdownAsync();

        await ApplyAsync(refund.Id, DecemberStatement(60m));
        var savedWhileApplied = SavedRefundTargets(refund.Id);
        await ApplyAsync(refund.Id, new RefundTargetUpdateDTO { Kind = "Offer", ChargeId = Guid.Parse(RobertDyasId), Amount = 40m });
        var changed = await BreakdownAsync();
        var removed = await Client.DeleteAsync($"{Api}/expenses/{refund.Id}/refund-application");

        using (new AssertionScope())
        {
            savedWhileApplied.Should().Contain("2026-12-01").And.Contain("60");
            changed.Lines.Select(line => (line.Kind, line.Amount)).Should().Equal(("Statement", 60m), ("Offer", 108.20m), ("Offer", 62.94m));
            (await removed.Content.ReadFromJsonAsync<RefundApplicationDTO>())!.Status.Should().Be("NotDecided");
            SavedRefundTargets(refund.Id).Should().BeNull();
            (await BreakdownAsync()).Should().BeEquivalentTo(undecided);
        }
    }

    [Theory]
    [InlineData("""{ "targets": [ { "kind": "Statement", "year": 2026, "month": 12, "amount": 60.01 } ] }""", "December statement only owes £60.00.")]
    [InlineData("""{ "targets": null }""", null)]
    [InlineData("{}", null)]
    [InlineData("""{ "targets": [ { "kind": "Credit" } ] }""", null)]
    public async Task ARefusedChoice_Returns400AndStoresNothing(string body, string? detail)
    {
        await RecordAsync(new DateOnly(2026, 11, 8), 60m, "SHEIN");
        var refund = await RecordAsync(new DateOnly(2026, 12, 8), -80m, "SHEIN refund");

        var response = await Client.PutAsync(
            $"{Api}/expenses/{refund.Id}/refund-application", new StringContent(body, Encoding.UTF8, "application/json"));

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await ProblemDetailAsync(response)).Should().Be(detail);
            SavedRefundTargets(refund.Id).Should().BeNull();
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-08")]
    public async Task ARefundOnAnUntrackedCard_CannotBeApplied()
    {
        var refund = await RecordAsync(new DateOnly(2026, 12, 8), -80m, "Amex refund", cardId: AmexId);

        var response = await Client.GetAsync($"{Api}/expenses/{refund.Id}/refund-application");
        var rows = await Client.GetFromJsonAsync<List<AccountTransactionDTO>>($"{Api}/accounts/{AmexId}/transactions/2026/12");

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "Only a refund on a card that tracks part payments can be applied.");
        rows.Should().ContainSingle().Which.Refund.Should().BeNull();
    }

    [Fact]
    public async Task AnUnknownExpense_Returns404()
    {
        var response = await Client.GetAsync($"{Api}/expenses/{Guid.NewGuid()}/refund-application");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-14")]
    public async Task RefundThatCancelsTheDebt()
    {
        await PayAsync(new DateOnly(2026, 11, 6), 211.14m);
        await RecordAsync(new DateOnly(2026, 11, 8), 60m, "SHEIN");
        var refund = await RecordAsync(new DateOnly(2026, 12, 8), -60m, "SHEIN refund");
        await MakeDecemberDueSoonAsync();
        var bannerBefore = await PaymentsDueAsync();

        await ApplyAsync(refund.Id, DecemberStatement(60m));
        var breakdown = await BreakdownAsync();

        using (new AssertionScope())
        {
            bannerBefore.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Paypal Credit", Amount = 60m });
            (await PaymentsDueAsync()).Should().BeEmpty();
            breakdown.ToPay.Should().BeNull();
            breakdown.Lines.Should().BeEmpty();
            breakdown.TotalOwed.Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-09")]
    public async Task RefundSentToCardCredit_LowersWhatTheStatementAsksForOnEveryScreen()
    {
        await PayAsync(new DateOnly(2026, 11, 6), 108.20m);
        await RecordAsync(new DateOnly(2026, 11, 8), 60m, "SHEIN");
        var refund = await RecordAsync(new DateOnly(2026, 12, 8), -60m, "SHEIN refund");
        await MakeDecemberDueSoonAsync();

        await ApplyAsync(refund.Id, new RefundTargetUpdateDTO { Kind = "Credit", Amount = 60m });

        var header = (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{PaypalId}/2026/12"))!;
        var statements = (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements"))!;
        var breakdown = await BreakdownAsync();
        using (new AssertionScope())
        {
            header.ViewedStatement!.OutstandingTotal.Should().Be(5m);
            statements.Single(statement => statement is { Year: 2026, Month: 12 }).Should().BeEquivalentTo(
                new { RequiredAmount = 60m, AmountPaid = 0m, RemainingRequired = 5m, Status = "Unpaid" });
            breakdown.ToPay!.Amount.Should().Be(5m);
            breakdown.Lines.Select(line => (line.Kind, line.Amount)).Should().Equal(("Offer", 102.94m));
            breakdown.Should().BeEquivalentTo(new { TotalOwed = 102.94m, AddsUp = true });
            (await PaymentsDueAsync()).Should().ContainSingle().Which.Amount.Should().Be(5m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-15")]
    public async Task DecemberStatement2026()
    {
        await RecordAsync(new DateOnly(2026, 11, 8), 19.76m, "SHEIN");
        await RecordAsync(new DateOnly(2026, 11, 8), 18.27m, "SHEIN");
        await RecordAsync(new DateOnly(2026, 11, 18), 14.90m, "UNIQLO");
        await RecordAsync(new DateOnly(2026, 11, 24), 1.36m, "SHEIN");
        await RecordAsync(new DateOnly(2026, 11, 25), 58.95m, "Sonic Dental");
        var wayfair = await RecordAsync(new DateOnly(2026, 11, 27), 192.99m, "Wayfair", new DateOnly(2027, 3, 27));
        await PayAsync(new DateOnly(2026, 11, 17), 78.01m);
        await PayAsync(new DateOnly(2026, 11, 30), 5.00m);
        var sheinRefund = await RecordAsync(new DateOnly(2026, 11, 8), -18.27m, "SHEIN refund");
        var secondSheinRefund = await RecordAsync(new DateOnly(2026, 11, 9), -11.92m, "SHEIN refund");
        var wayfairRefund = await RecordAsync(new DateOnly(2026, 12, 4), -192.99m, "Wayfair refund");

        RefundApplicationDTO[] applied =
        [
            await ApplyAsSuggestedAsync(sheinRefund.Id),
            await ApplyAsSuggestedAsync(secondSheinRefund.Id),
            await ApplyAsSuggestedAsync(wayfairRefund.Id)
        ];

        var statements = (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements"))!;
        var breakdown = await BreakdownAsync();
        var rows = await Client.GetFromJsonAsync<List<AccountTransactionDTO>>($"{Api}/accounts/{PaypalId}/transactions/2026/12");
        using (new AssertionScope())
        {
            applied.Select(application => application.Targets.Single(target => target.AppliedAmount > 0m))
                .Select(target => (target.ChargeId, target.AppliedAmount)).Should().Equal(
                    (Guid.Parse(BackmarketId), 18.27m), (Guid.Parse(BackmarketId), 11.92m), (wayfair.Id, 192.99m));
            breakdown.Lines.Where(line => line.Kind == "Offer").Should().ContainSingle()
                .Which.Should().BeEquivalentTo(new { ExpenseId = Guid.Parse(RobertDyasId), Amount = 97.94m });
            breakdown.Should().BeEquivalentTo(new { TotalOwed = 211.18m, AddsUp = true });
            statements.Single(statement => statement is { Year: 2026, Month: 11 }).Should().BeEquivalentTo(new
            {
                StandardBalance = 0m, RequiredAmount = 5.00m, AmountPaid = 83.01m, RemainingRequired = 0m, Status = "Paid"
            });
            statements.Single(statement => statement is { Year: 2026, Month: 12 }).Should().BeEquivalentTo(new
            {
                StandardBalance = 113.24m, StatementBalance = 211.18m, MinimumPayment = 5.00m, MinimumPaymentSource = "Estimated",
                RequiredAmount = 113.24m, DueDate = new DateOnly(2026, 12, 30)
            });
            rows!.Where(row => row.Kind == "CardRefund").Should().HaveCount(3)
                .And.OnlyContain(row => row.Refund!.Status == "Applied" && row.Refund.NotApplied == 0m);
        }
    }

    private sealed record Totals(decimal? Header, decimal? Overview, decimal Breakdown, bool AddsUp);

    private async Task<Totals> TotalsAsync()
    {
        var header = await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{PaypalId}/2026/12");
        var overview = await Client.GetFromJsonAsync<AccountGroupSummaryDTO>($"{Api}/accounts/groups/default/summary/2026/12");
        var breakdown = await BreakdownAsync();
        return new(
            header!.TotalOwed,
            overview!.Members.Single(member => member.AccountId == Guid.Parse(PaypalId)).TotalOwed,
            breakdown.TotalOwed,
            breakdown.AddsUp);
    }

    private static RefundTargetUpdateDTO DecemberStatement(decimal amount) => new() { Kind = "Statement", Year = 2026, Month = 12, Amount = amount };

    private async Task<CardBreakdownDTO> BreakdownAsync() =>
        (await Client.GetFromJsonAsync<CardBreakdownDTO>($"{Api}/accounts/{PaypalId}/breakdown"))!;

    private async Task<List<PaymentDueDTO>> PaymentsDueAsync() => (await Client.GetFromJsonAsync<List<PaymentDueDTO>>($"{Api}/payments-due"))!;

    private async Task<RefundApplicationDTO> ApplicationAsync(Guid refundId) =>
        (await Client.GetFromJsonAsync<RefundApplicationDTO>($"{Api}/expenses/{refundId}/refund-application"))!;

    private async Task<RefundApplicationDTO> ApplyAsync(Guid refundId, params RefundTargetUpdateDTO[] targets)
    {
        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{refundId}/refund-application", new RefundApplicationUpdateDTO { Targets = targets });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RefundApplicationDTO>())!;
    }

    private async Task<RefundApplicationDTO> ApplyAsSuggestedAsync(Guid refundId)
    {
        var suggested = (await ApplicationAsync(refundId)).Targets.Where(target => target.SuggestedAmount > 0m);
        return await ApplyAsync(refundId, suggested.Select(target => new RefundTargetUpdateDTO
        {
            Kind = target.Kind,
            Year = target.Year,
            Month = target.Month,
            ChargeId = target.ChargeId,
            Amount = target.SuggestedAmount
        }).ToArray());
    }

    private async Task<ExpenseDTO> RecordAsync(
        DateOnly date, decimal value, string description, DateOnly? offerEndDate = null, string cardId = PaypalId)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = date,
            Description = description,
            Value = value,
            CategoryId = Guid.Parse(ExtrasId),
            CreditCardId = Guid.Parse(cardId),
            OfferEndDate = offerEndDate
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private async Task PayAsync(DateOnly date, decimal amount)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/accounts/card-payments", new CardPaymentRequestDTO
        {
            CardId = Guid.Parse(PaypalId),
            BankId = Guid.Parse(BarclaysId),
            Date = date,
            Amount = amount
        });
        response.EnsureSuccessStatusCode();
    }

    private async Task MakeDecemberDueSoonAsync()
    {
        var response = await Client.PutAsJsonAsync(
            $"{Api}/accounts/{PaypalId}/statements/2026/12/due-date", new StatementDueDateUpdateDTO { DueDate = new DateOnly(2026, 12, 14) });
        response.EnsureSuccessStatusCode();
    }

    private string? SavedRefundTargets(Guid refundId)
    {
        using var document = JsonDocument.Parse(SavedCashFlowData());
        var refund = document.RootElement.GetProperty("Expenses").EnumerateArray().Single(expense => expense.GetProperty("Id").GetGuid() == refundId);
        return refund.TryGetProperty("RefundTargets", out var targets) ? targets.GetRawText() : null;
    }

    private static readonly string SeededData = $$"""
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
            {{Offer(BackmarketId, "2026-10-01", "108.20", "Backmarket", "2027-02-01")}},
            {{Offer(RobertDyasId, "2026-10-04", "102.94", "Robert Dyas", "2027-02-05")}}
          ],
          "CardStatements": [
            { "Id": "7f050000-0000-0000-0000-000000000501", "CreditCardId": "{{PaypalId}}", "Year": 2026, "Month": 10, "IsPaid": false, "DueDate": null, "SettledOn": "2026-10-10" }
          ],
          "Transfers": [],
          "Version": 5
        }
        """;

    private static string Offer(string id, string date, string value, string description, string endDate) => $$"""
        { "Id": "{{id}}", "Date": "{{date}}", "Description": "{{description}}", "Value": {{value}}, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "{{date}}", "InvoiceDate": "2026-10-01", "RoundUpAmount": null, "CountsAsTithe": true, "OfferEndDate": "{{endDate}}" }
        """;
}
