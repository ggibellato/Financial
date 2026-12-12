using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardStatementScheduleAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "5c4e0000-0000-0000-0000-000000000001";
    private const string AmexId = "5c4e0000-0000-0000-0000-000000000002";
    private const string ExtrasId = "5c4e0000-0000-0000-0000-000000000011";
    private const string ShoesId = "5c4e0000-0000-0000-0000-000000000021";
    private const string TaxiId = "5c4e0000-0000-0000-0000-000000000022";
    private const string PaypalScheduleKey = """, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }""";

    private static readonly DateTimeOffset TwelfthOfNovember = new(2026, 11, 12, 12, 0, 0, TimeSpan.Zero);

    public CardStatementScheduleAcceptanceTests()
        : base(timeProvider: TestClock.At(TwelfthOfNovember))
    {
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-02")]
    [Trait("AC", "P74-F01-card-statement-settings-03")]
    public async Task SeededClosingDay5_ChargesFollowTheClosingDay()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(PaypalScheduleKey));

        var afterClosing = await PostChargeAsync(PaypalId, new DateOnly(2026, 11, 8));
        var onClosing = await PostChargeAsync(PaypalId, new DateOnly(2026, 11, 5));
        var withoutClosingDay = await PostChargeAsync(AmexId, new DateOnly(2026, 11, 8));

        using (new AssertionScope())
        {
            afterClosing.InvoiceDate.Should().Be(new DateOnly(2026, 12, 1));
            onClosing.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
            withoutClosingDay.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
        }
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-04")]
    public async Task ExistingCharges_StayOnTheirStatement()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(PaypalScheduleKey));

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{ShoesId}", new ExpenseUpdateDTO
        {
            Date = new DateOnly(2026, 11, 8),
            Description = "Shoes",
            Value = 45m,
            CategoryId = Guid.Parse(ExtrasId),
            CreditCardId = Guid.Parse(PaypalId)
        });

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var edited = (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
            edited.Value.Should().Be(45m);
            edited.InvoiceDate.Should().Be(new DateOnly(2026, 11, 1));
            (await StatementsAsync(PaypalId)).Select(statement => (statement.Year, statement.Month, statement.Total))
                .Should().BeEquivalentTo([(2026, 11, 45m)]);
        }
    }

    [Fact]
    [Trait("AC", "P74-F01-card-statement-settings-13")]
    public async Task FileWithoutSchedules_LoadsUnchangedAtVersion5()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(scheduleKey: ""));

        var paypalStatements = await StatementsAsync(PaypalId);
        var amexStatements = await StatementsAsync(AmexId);
        await PostChargeAsync(AmexId, new DateOnly(2026, 11, 8));
        var saved = SavedCashFlowData();
        using var savedDocument = JsonDocument.Parse(saved);

        using (new AssertionScope())
        {
            paypalStatements.Select(statement => (statement.Year, statement.Month, statement.Total))
                .Should().BeEquivalentTo([(2026, 11, 40m)]);
            amexStatements.Select(statement => (statement.Year, statement.Month, statement.Total))
                .Should().BeEquivalentTo([(2026, 11, 0m), (2026, 10, 30m)]);
            saved.Should().NotContain("StatementSchedule");
            savedDocument.RootElement.GetProperty("Version").GetInt32().Should().Be(5);
        }
    }

    private async Task<ExpenseDTO> PostChargeAsync(string cardId, DateOnly date)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = date,
            Description = "Lunch",
            Value = 12m,
            CategoryId = Guid.Parse(ExtrasId),
            CreditCardId = Guid.Parse(cardId)
        });
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private async Task<List<AccountStatementDTO>> StatementsAsync(string cardId) =>
        (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{cardId}/statements"))!;

    private static string SeededData(string scheduleKey) => $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null{{scheduleKey}} },
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Expenses": [
            { "Id": "{{ShoesId}}", "Date": "2026-11-08", "Description": "Shoes", "Value": 40, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-11-08", "InvoiceDate": "2026-11-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "{{TaxiId}}", "Date": "2026-10-20", "Description": "Taxi", "Value": 30, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{AmexId}}", "ChargeDate": "2026-10-20", "InvoiceDate": "2026-10-01", "RoundUpAmount": null, "CountsAsTithe": true }
          ],
          "Version": 5
        }
        """;
}
