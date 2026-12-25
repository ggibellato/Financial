using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CardPendingStatusAcceptanceTests : ApiEndpointTests
{
    private const string AmexId = "7b1e0000-0000-0000-0000-000000000001";
    private const string PaypalId = "7b1e0000-0000-0000-0000-000000000002";
    private const string VisaId = "7b1e0000-0000-0000-0000-000000000003";
    private const string ClosedCardId = "7b1e0000-0000-0000-0000-000000000004";
    private const string BarclaysId = "7b1e0000-0000-0000-0000-000000000005";
    private const string ExtrasId = "7b1e0000-0000-0000-0000-000000000201";
    private const string DizimoId = "7b1e0000-0000-0000-0000-000000000202";
    private const string AmexLunchId = "7b1e0000-0000-0000-0000-000000000301";
    private const string PaypalDonationId = "7b1e0000-0000-0000-0000-000000000302";
    private const string ClosedCardChargeId = "7b1e0000-0000-0000-0000-000000000304";
    private const string AmexDecemberId = "7b1e0000-0000-0000-0000-000000000501";
    private const string PendingChargeOnTheClosedCard = $$"""
        , { "Id": "{{ClosedCardChargeId}}", "Date": "2026-12-02", "Description": "Old charge", "Value": 9.00, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{ClosedCardId}}", "ChargeDate": "2026-12-02", "InvoiceDate": "2026-12-01", "RoundUpAmount": null, "CountsAsTithe": true, "IsPending": true }
        """;

    private static readonly DateOnly SecondOfDecember = new(2026, 12, 2);

    public CardPendingStatusAcceptanceTests()
        : base(timeProvider: TestClock.At(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero)))
    {
        ReplaceCashFlowDataBeforeStart(SeededData(extraExpense: ""));
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-01")]
    public async Task CreateAPendingCharge_ReadsBackPending()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);

        using (new AssertionScope())
        {
            created.IsPending.Should().BeTrue();
            (await ChargeAsync(AmexId, created.Id)).IsPending.Should().BeTrue();
            (await ChargeAsync(AmexId, Guid.Parse(AmexLunchId))).IsPending.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-02")]
    public async Task PendingOnACardThatDoesNotTrackIt_Returns400()
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(VisaId, SecondOfDecember, isPending: true));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "This card doesn't track pending charges.");
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-05")]
    public async Task ConfirmAPendingCharge_ClearsTheStatus()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);

        var response = await ConfirmAsync(created.Id);
        var confirmed = await response.Content.ReadFromJsonAsync<ExpenseDTO>();
        var again = await ConfirmAsync(created.Id);
        var unknown = await ConfirmAsync(Guid.Parse(BarclaysId));

        using (new AssertionScope())
        {
            confirmed!.IsPending.Should().BeFalse();
            (await ChargeAsync(AmexId, created.Id)).IsPending.Should().BeFalse();
            again.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await ProblemDetailAsync(again)).Should().Be("This charge is not pending.");
            unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-06")]
    public async Task UpdateWithoutPending_ConfirmsTheCharge()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);

        var updated = await UpdateChargeAsync(created, isPending: false);

        updated.IsPending.Should().BeFalse();
    }

    [Theory]
    [Trait("AC", "P76-F02-pending-status-07")]
    [InlineData(5, 2026, 12)]
    [InlineData(6, 2027, 1)]
    public async Task PendingCharge_FollowsTheClosingDay(int day, int statementYear, int statementMonth)
    {
        var created = await CreateChargeAsync(AmexId, new DateOnly(2026, 12, day), isPending: true);

        using (new AssertionScope())
        {
            created.IsPending.Should().BeTrue();
            created.InvoiceDate.Should().Be(new DateOnly(statementYear, statementMonth, 1));
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-08")]
    public async Task MoveOrRedateAPendingCharge_KeepsItPending()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);

        var redated = await UpdateChargeAsync(created, isPending: true, date: new DateOnly(2026, 12, 8));
        var response = await Client.PostAsJsonAsync(
            $"{Api}/expenses/{created.Id}/move-to-statement", new MoveChargeToStatementDTO { Year = 2027, Month = 2 });
        var moved = await response.Content.ReadFromJsonAsync<ExpenseDTO>();

        using (new AssertionScope())
        {
            redated.Should().BeEquivalentTo(new { IsPending = true, InvoiceDate = new DateOnly(2027, 1, 1) });
            moved.Should().BeEquivalentTo(new { IsPending = true, InvoiceDate = new DateOnly(2027, 2, 1) });
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-09")]
    public async Task MarkPendingOnAPaidStatement_Returns400()
    {
        var lunch = await ChargeAsync(AmexId, Guid.Parse(AmexLunchId));
        await PayAmexDecemberAsync();

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{AmexLunchId}", Update(lunch, isPending: true, lunch.Date));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, "A charge on a paid statement can't be pending.");
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-09")]
    [Trait("AC", "P76-F02-pending-status-10")]
    public async Task PayAStatementWithAPendingCharge_KeepsItPending_AndItCanBeConfirmed()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);

        await PayAmexDecemberAsync();
        var oncePaid = await ChargeAsync(AmexId, created.Id);
        var confirmed = await ConfirmAsync(created.Id);
        var december = await StatementAsync(AmexId);

        using (new AssertionScope())
        {
            oncePaid.IsPending.Should().BeTrue();
            confirmed.StatusCode.Should().Be(HttpStatusCode.OK);
            december.Should().BeEquivalentTo(new { IsPaid = true, PaidAmount = 90m });
            (await ChargeAsync(AmexId, created.Id)).IsPending.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-12")]
    public async Task TheFile_HoldsTheKeyOnlyWhilePending_AndStaysAtVersion5()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);
        var whilePending = SavedCashFlowData();
        (await ConfirmAsync(created.Id)).EnsureSuccessStatusCode();
        var onceConfirmed = SavedCashFlowData();
        using var savedDocument = JsonDocument.Parse(onceConfirmed);

        using (new AssertionScope())
        {
            whilePending.Split("IsPending").Should().HaveCount(2);
            onceConfirmed.Should().NotContain("IsPending");
            savedDocument.RootElement.GetProperty("Version").GetInt32().Should().Be(5);
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-13")]
    public async Task MarkingAndConfirming_ChangeNoFigure()
    {
        var donation = await ChargeAsync(PaypalId, Guid.Parse(PaypalDonationId));
        var expected = new Figures(
            AmountToPay: 350m, MinimumPayment: 7m, TotalOwed: 350m, BreakdownToPay: 350m,
            ExtrasTotal: 340m, DizimoTotal: 50m, TithePaid: 50m);
        var before = await FiguresAsync();

        var marked = await UpdateChargeAsync(donation, isPending: true);
        var whilePending = await FiguresAsync();
        (await ConfirmAsync(donation.Id)).EnsureSuccessStatusCode();
        var onceConfirmed = await FiguresAsync();

        using (new AssertionScope())
        {
            marked.IsPending.Should().BeTrue();
            before.Should().Be(expected);
            whilePending.Should().Be(expected);
            onceConfirmed.Should().Be(expected);
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-14")]
    public async Task TurnTrackingOffWithAPendingCharge_Returns400_ThenSavesOnceConfirmed()
    {
        var created = await CreateChargeAsync(AmexId, SecondOfDecember, isPending: true);

        var refused = await SaveAmexAsync(tracksPendingCharges: false);
        var whileRefused = await AmexAsync();
        (await ConfirmAsync(created.Id)).EnsureSuccessStatusCode();
        var saved = await SaveAmexAsync(tracksPendingCharges: false);
        var onceSaved = await AmexAsync();

        await ShouldBeProblemAsync(refused, HttpStatusCode.BadRequest, "Confirm this card's pending charges before turning pending charges off.");
        using (new AssertionScope())
        {
            whileRefused.Should().BeEquivalentTo(new { TracksPendingCharges = true, HasPendingCharges = true });
            saved.StatusCode.Should().Be(HttpStatusCode.OK);
            onceSaved.Should().BeEquivalentTo(new { TracksPendingCharges = false, HasPendingCharges = false });
        }
    }

    [Fact]
    [Trait("AC", "P76-F02-pending-status-16")]
    public async Task ConfirmOnAnInactiveCard_Returns400()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(PendingChargeOnTheClosedCard));

        var response = await ConfirmAsync(Guid.Parse(ClosedCardChargeId));

        await ShouldBeProblemAsync(
            response, HttpStatusCode.BadRequest, "Credit card 'Closed Card' is inactive and cannot be used for new entries.");
        (await ChargeAsync(ClosedCardId, Guid.Parse(ClosedCardChargeId))).IsPending.Should().BeTrue();
    }

    [Fact]
    public async Task TurnOn_MarkPending_ConfirmAll_TurnOff_LeavesTheFileIdentical()
    {
        (await SaveAmexAsync(tracksPendingCharges: false)).EnsureSuccessStatusCode();
        var before = SavedCashFlowData();
        var lunch = await ChargeAsync(AmexId, Guid.Parse(AmexLunchId));

        (await SaveAmexAsync(tracksPendingCharges: true)).EnsureSuccessStatusCode();
        await UpdateChargeAsync(lunch, isPending: true);
        var during = SavedCashFlowData();
        (await ConfirmAsync(lunch.Id)).EnsureSuccessStatusCode();
        (await SaveAmexAsync(tracksPendingCharges: false)).EnsureSuccessStatusCode();

        using (new AssertionScope())
        {
            during.Should().Contain("IsPending").And.Contain("TracksPendingCharges");
            SavedCashFlowData().Should().Be(before);
        }
    }

    private sealed record Figures(
        decimal AmountToPay, decimal? MinimumPayment, decimal? TotalOwed, decimal BreakdownToPay,
        decimal ExtrasTotal, decimal DizimoTotal, decimal TithePaid);

    private async Task<Figures> FiguresAsync()
    {
        var december = await StatementAsync(PaypalId);
        var detail = await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{PaypalId}/2026/12");
        var breakdown = await Client.GetFromJsonAsync<CardBreakdownDTO>($"{Api}/accounts/{PaypalId}/breakdown");
        var categories = await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/12/category-totals");
        var tithe = await Client.GetFromJsonAsync<TitheSummaryDTO>($"{Api}/tithe/month/2026/12");
        return new Figures(
            december.OutstandingTotal,
            december.MinimumPayment,
            detail!.TotalOwed,
            breakdown!.ToPay!.Amount,
            categories!.Single(total => total.Category == "Extras").TotalValue,
            categories!.Single(total => total.Category == "Dizimo").TotalValue,
            tithe!.TithePaid);
    }

    private static ExpenseCreateDTO Charge(string cardId, DateOnly date, bool isPending) => new()
    {
        Date = date,
        Description = "Train tickets",
        Value = 50m,
        CategoryId = Guid.Parse(ExtrasId),
        CreditCardId = Guid.Parse(cardId),
        IsPending = isPending
    };

    private async Task<ExpenseDTO> CreateChargeAsync(string cardId, DateOnly date, bool isPending)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/expenses", Charge(cardId, date, isPending));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private static ExpenseUpdateDTO Update(ExpenseDTO charge, bool isPending, DateOnly date) => new()
    {
        Date = date,
        Description = charge.Description,
        Value = charge.Value,
        CategoryId = charge.CategoryId,
        CreditCardId = charge.CreditCardId,
        CountsAsTithe = charge.CountsAsTithe,
        IsPending = isPending
    };

    private async Task<ExpenseDTO> UpdateChargeAsync(ExpenseDTO charge, bool isPending, DateOnly? date = null)
    {
        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{charge.Id}", Update(charge, isPending, date ?? charge.Date));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ExpenseDTO>())!;
    }

    private Task<HttpResponseMessage> ConfirmAsync(Guid id) => Client.PostAsync($"{Api}/expenses/{id}/confirm", content: null);

    private async Task<ExpenseDTO> ChargeAsync(string cardId, Guid id) =>
        (await Client.GetFromJsonAsync<List<AccountTransactionDTO>>($"{Api}/accounts/{cardId}/transactions/2026/12"))!
            .Single(row => row.Expense?.Id == id).Expense!;

    private async Task<AccountStatementDTO> StatementAsync(string cardId) =>
        (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{cardId}/statements"))!
            .Single(statement => statement is { Year: 2026, Month: 12 });

    private async Task PayAmexDecemberAsync()
    {
        var response = await Client.PostAsJsonAsync(
            $"{Api}/card-statements/{AmexDecemberId}/mark-paid", new MarkCardStatementPaidDTO { PaymentSourceBankId = Guid.Parse(BarclaysId) });
        response.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> SaveAmexAsync(bool tracksPendingCharges) =>
        Client.PutAsJsonAsync($"{Api}/accounts/{AmexId}", new AccountUpdateDTO
        {
            TemplateName = "CreditCard",
            Name = "Amex",
            Currency = "GBP",
            IsActive = true,
            StatementClosingDay = 5,
            PaymentDueDays = 25,
            TracksPendingCharges = tracksPendingCharges
        });

    private async Task<AccountDTO> AmexAsync() =>
        (await Client.GetFromJsonAsync<List<AccountDTO>>($"{Api}/accounts"))!.Single(account => account.Id == Guid.Parse(AmexId));

    private static string SeededData(string extraExpense) => $$"""
        {
          "Accounts": [
            { "Id": "{{AmexId}}", "Name": "Amex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "TracksPendingCharges": true },
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "StatementSchedule": { "ClosingDay": 5, "DueDays": 25 }, "ZeroPercentOffers": { "MinimumPurchase": 99.00, "LengthMonths": 4 }, "MinimumPayment": { "Percentage": 2.00, "LowestAmount": 5.00 }, "TracksPendingCharges": true },
            { "Id": "{{VisaId}}", "Name": "Visa", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{ClosedCardId}}", "Name": "Closed Card", "Template": "CreditCard", "Currency": "GBP", "IsActive": false, "OpeningBalance": null, "RoundUp": null, "TracksPendingCharges": true },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{DizimoId}}", "Name": "Dizimo", "Active": true, "IsInvestment": false, "IsTithe": true }
          ],
          "Expenses": [
            { "Id": "{{AmexLunchId}}", "Date": "2026-12-02", "Description": "Lunch", "Value": 40.00, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{AmexId}}", "ChargeDate": "2026-12-02", "InvoiceDate": "2026-12-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "{{PaypalDonationId}}", "Date": "2026-12-04", "Description": "Donation", "Value": 50.00, "CategoryId": "{{DizimoId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-12-04", "InvoiceDate": "2026-12-01", "RoundUpAmount": null, "CountsAsTithe": true },
            { "Id": "7b1e0000-0000-0000-0000-000000000303", "Date": "2026-12-03", "Description": "Argos", "Value": 300.00, "CategoryId": "{{ExtrasId}}", "PaymentSourceAccountId": null, "CreditCardId": "{{PaypalId}}", "ChargeDate": "2026-12-03", "InvoiceDate": "2026-12-01", "RoundUpAmount": null, "CountsAsTithe": true }{{extraExpense}}
          ],
          "CardStatements": [
            { "Id": "{{AmexDecemberId}}", "CreditCardId": "{{AmexId}}", "Year": 2026, "Month": 12, "IsPaid": false, "DueDate": null },
            { "Id": "7b1e0000-0000-0000-0000-000000000502", "CreditCardId": "{{PaypalId}}", "Year": 2026, "Month": 12, "IsPaid": false, "DueDate": null }
          ],
          "Version": 5
        }
        """;
}
