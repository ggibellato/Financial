using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardCalculatedDueDateAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "5c4e0000-0000-0000-0000-000000000101";
    private const string AmexId = "5c4e0000-0000-0000-0000-000000000102";
    private const string ExtrasId = "5c4e0000-0000-0000-0000-000000000111";
    private const string ClosingDay5DueDays25 = """, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }""";
    private const string NovemberPaid = """
        { "Id": "5c4e0000-0000-0000-0000-000000000131", "CreditCardId": "5c4e0000-0000-0000-0000-000000000101", "Year": 2026, "Month": 11, "IsPaid": true }
        """;

    private static readonly DateTimeOffset TwentySeventhOfNovember = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeCalendarProvider _calendar;

    public CardCalculatedDueDateAcceptanceTests() : this(new FakeCalendarProvider())
    {
    }

    private CardCalculatedDueDateAcceptanceTests(FakeCalendarProvider calendar)
        : base(timeProvider: TestClock.At(TwentySeventhOfNovember), calendarProvider: calendar)
    {
        _calendar = calendar;
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-06")]
    public async Task Statements_ShowCalculatedDueDates()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(ClosingDay5DueDays25));

        var statements = await DueDatesAsync(PaypalId);

        statements.Should().Equal(
            (12, new DateOnly(2026, 12, 30), "Calculated"),
            (11, new DateOnly(2026, 11, 30), "Calculated"));
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-07")]
    [Trait("AC", "P74-F01-card-statement-settings-14")]
    public async Task TypedDueDate_WinsAndSurvivesSettingChange()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(ClosingDay5DueDays25));

        (await PutDueDateAsync(PaypalId, 12, new DateOnly(2026, 12, 29))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var typed = await DueDatesAsync(PaypalId);
        (await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(closingDay: 5, dueDays: 20))).EnsureSuccessStatusCode();
        var afterSettingChange = await DueDatesAsync(PaypalId);
        (await PutDueDateAsync(PaypalId, 12, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var cleared = await DueDatesAsync(PaypalId);

        using (new AssertionScope())
        {
            typed.Should().Equal((12, new DateOnly(2026, 12, 29), "FromStatement"), (11, new DateOnly(2026, 11, 30), "Calculated"));
            afterSettingChange.Should().Equal((12, new DateOnly(2026, 12, 29), "FromStatement"), (11, new DateOnly(2026, 11, 25), "Calculated"));
            cleared.Should().Equal((12, new DateOnly(2026, 12, 25), "Calculated"), (11, new DateOnly(2026, 11, 25), "Calculated"));
        }
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-09")]
    public async Task ClosingDay20_DueDateWindow()
    {
        ReplaceCashFlowDataBeforeStart(SeededData("""
            , "StatementSchedule": { "ClosingDay": 20 }
            """));

        var inWindow = await PutDueDateAsync(PaypalId, 11, new DateOnly(2026, 12, 10));
        var onClosingDay = await PutDueDateAsync(PaypalId, 11, new DateOnly(2026, 11, 20));
        var afterSixtyDays = await PutDueDateAsync(PaypalId, 11, new DateOnly(2027, 1, 20));
        var november = (await StatementsAsync(PaypalId)).Single(statement => statement.Month == 11);

        using (new AssertionScope())
        {
            inWindow.StatusCode.Should().Be(HttpStatusCode.NoContent);
            foreach (var refused in new[] { onClosingDay, afterSixtyDays })
            {
                refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
                (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail
                    .Should().Be("The due date must be between 21 November 2026 and 19 January 2027.");
            }

            november.DueDate.Should().Be(new DateOnly(2026, 12, 10));
            november.DueDateEarliest.Should().Be(new DateOnly(2026, 11, 21));
            november.DueDateLatest.Should().Be(new DateOnly(2027, 1, 19));
        }
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-10")]
    public async Task PaymentsDue_FollowTheOldestClosedUnpaidStatement()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(ClosingDay5DueDays25));
        Connect();

        var paymentsDue = await Client.GetFromJsonAsync<List<PaymentDueDTO>>($"{Api}/payments-due");
        var paypal = await PaypalAsync();
        (await Client.PostAsync($"{Api}/integrations/calendar/credit-cards/{PaypalId}/resync", content: null)).EnsureSuccessStatusCode();

        using (new AssertionScope())
        {
            paymentsDue.Should().ContainSingle(payment => payment.Name == "Paypal Credit")
                .Which.Should().BeEquivalentTo(new { DueDate = new DateOnly(2026, 11, 30), DaysRemaining = 3 });
            paypal.DueDate.Should().Be(new DateOnly(2026, 11, 30));
            _calendar.CreatedEvents.Should().ContainSingle(e => e.Date == new DateOnly(2026, 11, 30) && e.Title == "Paypal Credit — Due 40.00");
        }
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-10")]
    public async Task PaymentsDue_OldestClosedStatementPaid_FollowTheNextToClose()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(ClosingDay5DueDays25, NovemberPaid));
        Connect();

        var paymentsDue = await Client.GetFromJsonAsync<List<PaymentDueDTO>>($"{Api}/payments-due");
        var paypal = await PaypalAsync();
        (await Client.PostAsync($"{Api}/integrations/calendar/credit-cards/{PaypalId}/resync", content: null)).EnsureSuccessStatusCode();

        using (new AssertionScope())
        {
            paymentsDue.Should().NotContain(payment => payment.Name == "Paypal Credit");
            paypal.DueDate.Should().Be(new DateOnly(2026, 12, 30));
            _calendar.CreatedEvents.Should().ContainSingle(e => e.Date == new DateOnly(2026, 12, 30) && e.Title == "Paypal Credit — Due 15.00");
        }
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-11")]
    public async Task CardWithoutDueDays_KeepsTodaysBehaviour()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(scheduleKey: ""));

        var outsideTheMonth = await PutDueDateAsync(AmexId, 11, new DateOnly(2026, 12, 1));
        (await PutDueDateAsync(AmexId, 11, new DateOnly(2026, 11, 18))).EnsureSuccessStatusCode();
        (await PutDueDateAsync(AmexId, 10, new DateOnly(2026, 10, 20))).EnsureSuccessStatusCode();
        var statements = await StatementsAsync(AmexId);
        var amex = (await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts"))!.Single(account => account.Id == Guid.Parse(AmexId));

        using (new AssertionScope())
        {
            outsideTheMonth.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await outsideTheMonth.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Be("The due date must be in November 2026.");
            statements.Select(statement => (statement.Month, statement.DueDate, statement.DueDateSource, statement.DueDateEarliest, statement.DueDateLatest))
                .Should().Equal(
                    (11, null, null, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)),
                    (10, new DateOnly(2026, 10, 20), "FromStatement", new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)));
            amex.DueDate.Should().Be(new DateOnly(2026, 10, 20));
        }
    }

    private void Connect() =>
        Services.GetRequiredService<ICalendarConnectionStore>().Save(new CalendarConnection(
            "user@gmail.com", "cal-1", "access-token", "refresh-token",
            TwentySeventhOfNovember.AddHours(1), TwentySeventhOfNovember.AddDays(-1), new Dictionary<Guid, string>()));

    private Task<HttpResponseMessage> PutDueDateAsync(string cardId, int month, DateOnly? dueDate) =>
        Client.PutAsJsonAsync($"{Api}/accounts/{cardId}/statements/2026/{month}/due-date", new StatementDueDateUpdateDTO { DueDate = dueDate });

    private async Task<List<AccountStatementDTO>> StatementsAsync(string cardId) =>
        (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{cardId}/statements"))!;

    private async Task<List<(int Month, DateOnly? DueDate, string? Source)>> DueDatesAsync(string cardId) =>
        (await StatementsAsync(cardId)).Select(statement => (statement.Month, statement.DueDate, statement.DueDateSource)).ToList();

    private async Task<AccountDTO> PaypalAsync() =>
        (await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts"))!.Single(account => account.Id == Guid.Parse(PaypalId));

    private static AccountUpdateDTO PaypalUpdate(int? closingDay, int? dueDays) => new()
    {
        TemplateName = "CreditCard",
        Name = "Paypal Credit",
        Currency = "GBP",
        IsActive = true,
        StatementClosingDay = closingDay,
        PaymentDueDays = dueDays
    };

    private static string SeededData(string scheduleKey, string cardStatements = "") => $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null{{scheduleKey}} },
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            { "Id": "5c4e0000-0000-0000-0000-000000000121", "Date": "2026-11-03", "Description": "Shoes", "Value": 40, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-11-03", "InvoiceDate": "2026-11-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "5c4e0000-0000-0000-0000-000000000122", "Date": "2026-11-20", "Description": "Books", "Value": 15, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-11-20", "InvoiceDate": "2026-12-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "5c4e0000-0000-0000-0000-000000000123", "Date": "2026-10-20", "Description": "Taxi", "Value": 30, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{AmexId}}", "ChargeDate": "2026-10-20", "InvoiceDate": "2026-10-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "5c4e0000-0000-0000-0000-000000000124", "Date": "2026-11-10", "Description": "Lunch", "Value": 12, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{AmexId}}", "ChargeDate": "2026-11-10", "InvoiceDate": "2026-11-01", "RoundUpAmount": null, "CountsAsTithe": true }
          ],
          "CardStatements": [{{cardStatements}}],
          "Version": 5
        }
        """;
}
