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
    private const string RobertDyasId = "7a1f0000-0000-0000-0000-000000000301";
    private const string ArgosId = "7a1f0000-0000-0000-0000-000000000302";
    private const string OctoberStatementId = "7a1f0000-0000-0000-0000-000000000501";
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
    public async Task HeaderAndAccountsList_ShowWhatIsStillToPay()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));

        var detail = await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{PaypalId}/2026/11");
        var groups = await Client.GetFromJsonAsync<List<AccountTemplateGroupDTO>>($"{Api}/accounts/groups/by-template/2026/11");
        var listed = groups!.SelectMany(group => group.Members).Single(member => member.AccountId == Guid.Parse(PaypalId));

        using (new AssertionScope())
        {
            detail!.ViewedStatement.Should().BeEquivalentTo(new { Status = "Unpaid", OutstandingTotal = 5.00m });
            listed.Statement.Should().BeEquivalentTo(new { OutstandingTotal = 5.00m, IsPaid = false });
            listed.NextStatement.Should().BeEquivalentTo(new { Year = 2026, Month = 11, OutstandingTotal = 5.00m });
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-20")]
    public async Task TrackingOffWithPayments_Returns400_AllowedOnceRemoved()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer, offerKey: ""));

        var refused = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: false, percentage: null, lowestAmount: null));
        var deleted = await Client.DeleteAsync($"{Api}/accounts/card-payments/{PaymentId}");
        var allowed = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: false, percentage: null, lowestAmount: null));
        var paypal = await PaypalAsync();

        using (new AssertionScope())
        {
            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await refused.Content.ReadAsStringAsync())
                .Should().Contain("This card has 0% offers or part payments. Remove them before turning tracking off.");
            deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
            allowed.IsSuccessStatusCode.Should().BeTrue();
            paypal.TracksZeroPercentOffers.Should().BeFalse();
            paypal.LowestMinimumPayment.Should().BeNull();
            paypal.HasRecordedCardPayments.Should().BeFalse();
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-03")]
    public async Task ThreePaymentsInAMonth_AreSeparateTransfers()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, transfers: ""));

        var results = new List<CardPaymentResultDTO>();
        foreach (var (day, amount) in new[] { (6, 50.00m), (10, 6.51m), (14, 78.01m) })
        {
            var response = await Client.PostAsJsonAsync($"{Api}/accounts/card-payments", Payment(new DateOnly(2026, 11, day), amount));
            response.EnsureSuccessStatusCode();
            results.Add((await response.Content.ReadFromJsonAsync<CardPaymentResultDTO>())!);
        }

        var bankRows = await Client.GetFromJsonAsync<List<AccountTransactionDTO>>($"{Api}/accounts/{BarclaysId}/transactions/2026/11");

        using (new AssertionScope())
        {
            results.Select(result => result.TransferId).Should().OnlyHaveUniqueItems();
            results.Select(result => result.Amount).Should().Equal(50.00m, 6.51m, 78.01m);
            bankRows!.Where(row => row.Kind == "CardPartPayment").Select(row => row.Amount).Should().BeEquivalentTo([-50.00m, -6.51m, -78.01m]);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-16")]
    public async Task DeletingAPayment_RestoresEveryFigure()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, transfers: ""));
        var before = await StatementsAsync();
        var offersOwedBefore = (await PaypalAsync()).ZeroPercentOffersOwed;

        var response = await Client.PostAsJsonAsync($"{Api}/accounts/card-payments", Payment(new DateOnly(2026, 10, 20), 78.01m));
        var recorded = (await response.Content.ReadFromJsonAsync<CardPaymentResultDTO>())!;
        var during = await StatementsAsync();
        var deleted = await Client.DeleteAsync($"{Api}/accounts/card-payments/{recorded.TransferId}");

        using (new AssertionScope())
        {
            recorded.Lines.Should().BeEquivalentTo(new object[]
            {
                new { Kind = "Statement", Year = 2026, Month = 10, Amount = 52.93m },
                new { Kind = "Offer", ExpenseId = Guid.Parse(RobertDyasId), OfferOwedAfter = 77.86m, Amount = 25.08m }
            }, options => options.WithStrictOrdering());
            during.Should().NotBeEquivalentTo(before);
            deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await StatementsAsync()).Should().BeEquivalentTo(before, options => options.WithStrictOrdering());
            (await PaypalAsync()).ZeroPercentOffersOwed.Should().Be(offersOwedBefore);
        }
    }

    [Theory]
    [Trait("AC", "P74-F03-part-payments-17")]
    [InlineData(0, 10, "Transfer amount must be greater than zero.")]
    [InlineData(10, 16, "Date must not be in the future.")]
    public async Task ZeroOrFuturePayment_Returns400_NothingSaved(int amount, int day, string message)
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, transfers: ""));

        var response = await Client.PostAsJsonAsync($"{Api}/accounts/card-payments", Payment(new DateOnly(2026, 11, day), amount));

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain(message);
            Repository.GetTransfers().Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-09")]
    public async Task LoweringAnOfferBelowPaid_Returns400()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{RobertDyasId}", ChargeUpdate("Robert Dyas", 25.00m, new DateOnly(2026, 10, 4), new DateOnly(2027, 2, 4)));

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync())
                .Should().Contain("£25.08 has already been paid towards this offer, so the amount can't be lower.");
            Repository.GetExpenses().Single(expense => expense.Id == Guid.Parse(RobertDyasId)).Value.Should().Be(102.94m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-19")]
    public async Task TrackedCard_HasNoPayAndIsNotPayable()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, transfers: ""));

        var response = await MarkOctoberPaidAsync();
        var payable = await Client.GetFromJsonAsync<List<PayableStatementDTO>>($"{Api}/accounts/payable-statements");

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain("This card tracks part payments; record a payment instead.");
            payable.Should().BeEmpty();
            Repository.GetTransfers().Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-18")]
    public async Task UntrackedCard_PaysAsBefore()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(minimumRuleKey: "", transfers: "", offerKey: ""));
        (await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: false, percentage: null, lowestAmount: null)))
            .EnsureSuccessStatusCode();

        var payable = await Client.GetFromJsonAsync<List<PayableStatementDTO>>($"{Api}/accounts/payable-statements");
        var response = await MarkOctoberPaidAsync();

        using (new AssertionScope())
        {
            payable.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Id = Guid.Parse(OctoberStatementId), Total = 155.87m });
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            Repository.GetTransfers().Should().ContainSingle().Which.Amount.Should().Be(155.87m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-22")]
    public async Task EditingAChargeOnAClosedStatement_Recalculates()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));

        var response = await Client.PutAsJsonAsync($"{Api}/expenses/{ArgosId}", ChargeUpdate("Argos", 60.00m, new DateOnly(2026, 10, 3), offerEndDate: null));
        var october = (await StatementsAsync()).Single(statement => statement.Month == 10);

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            october.Should().BeEquivalentTo(new { StandardBalance = 60.00m, RequiredAmount = 60.00m, AmountPaid = 78.01m, Status = "Paid" });
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-14")]
    public async Task TypedMinimum_SavesAndClears()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));

        var saved = await SetNovemberMinimumAsync(7.50m);
        var typed = (await StatementsAsync()).Single(statement => statement.Month == 11);
        var cleared = await SetNovemberMinimumAsync(null);
        var estimated = (await StatementsAsync()).Single(statement => statement.Month == 11);

        using (new AssertionScope())
        {
            new[] { saved.StatusCode, cleared.StatusCode }.Should().AllBeEquivalentTo(HttpStatusCode.NoContent);
            typed.Should().BeEquivalentTo(new
            {
                MinimumPayment = 7.50m, MinimumPaymentSource = "FromStatement", StandardBalance = 0m, RequiredAmount = 7.50m, RemainingRequired = 7.50m
            });
            estimated.Should().BeEquivalentTo(new { MinimumPayment = 5.00m, MinimumPaymentSource = "Estimated", RequiredAmount = 5.00m });
        }
    }

    [Fact]
    public async Task TypedMinimum_OutOfRange_Returns400()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));

        var response = await SetNovemberMinimumAsync(10000.01m);

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.");
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-15")]
    public async Task PercentageChange_LeavesTypedMinimums()
    {
        ReplaceCashFlowDataBeforeStart(SeededData(MinimumRuleKey, PaymentTransfer));
        await SetNovemberMinimumAsync(7.50m);

        var response = await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", PaypalUpdate(tracks: true, percentage: 10.00m, lowestAmount: 5.00m));
        var statements = await StatementsAsync();

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            statements.Single(statement => statement.Month == 11).MinimumPayment.Should().Be(7.50m);
            statements.Single(statement => statement.Month == 10).Should().BeEquivalentTo(new { MinimumPayment = 15.59m, MinimumPaymentSource = "Estimated" });
        }
    }

    private Task<HttpResponseMessage> SetNovemberMinimumAsync(decimal? minimumPayment) =>
        Client.PutAsJsonAsync(
            $"{Api}/accounts/{PaypalId}/statements/2026/11/minimum-payment", new StatementMinimumPaymentUpdateDTO { MinimumPayment = minimumPayment });

    private static CardPaymentRequestDTO Payment(DateOnly date, decimal amount) => new()
    {
        CardId = Guid.Parse(PaypalId),
        BankId = Guid.Parse(BarclaysId),
        Date = date,
        Amount = amount
    };

    private static ExpenseUpdateDTO ChargeUpdate(string description, decimal value, DateOnly date, DateOnly? offerEndDate) => new()
    {
        Date = date,
        Description = description,
        Value = value,
        CategoryId = Guid.Parse(ExtrasId),
        CreditCardId = Guid.Parse(PaypalId),
        InvoiceDate = new DateOnly(2026, 10, 1),
        OfferEndDate = offerEndDate
    };

    private Task<HttpResponseMessage> MarkOctoberPaidAsync() =>
        Client.PostAsJsonAsync(
            $"{Api}/card-statements/{OctoberStatementId}/mark-paid", new MarkCardStatementPaidDTO { PaymentSourceBankId = Guid.Parse(BarclaysId) });

    private async Task<List<AccountStatementDTO>> StatementsAsync() =>
        (await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements"))!;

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
          "CardStatements": [
            { "Id": "{{OctoberStatementId}}", "CreditCardId": "{{PaypalId}}", "Year": 2026, "Month": 10, "IsPaid": false, "DueDate": null }
          ],
          "Transfers": [
            {{transfers}}
          ],
          "Version": 5
        }
        """;
}
