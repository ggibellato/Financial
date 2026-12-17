using System.Net;
using System.Net.Http.Json;
using Financial.CashFlow.Application.DTOs;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class TrackedCardPotWithdrawalsAcceptanceTests : ApiEndpointTests
{
    private const string PaypalId = "7a2f0000-0000-0000-0000-000000000001";
    private const string BarclaysId = "7a2f0000-0000-0000-0000-000000000002";
    private const string ReservaId = "7a2f0000-0000-0000-0000-000000000003";
    private const string InvestimentoId = "7a2f0000-0000-0000-0000-000000000101";
    private const string ExtrasId = "7a2f0000-0000-0000-0000-000000000201";
    private const string SaudeId = "7a2f0000-0000-0000-0000-000000000202";
    private const string ReservaCategoryId = "7a2f0000-0000-0000-0000-000000000203";

    private static readonly DateTimeOffset ThirtiethOfDecember = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly PaymentDate = new(2026, 12, 30);

    public TrackedCardPotWithdrawalsAcceptanceTests()
        : base(timeProvider: TestClock.At(ThirtiethOfDecember))
    {
        ReplaceCashFlowDataBeforeStart(SeededData);
    }

    [Theory]
    [Trait("AC", "P74-F06-pot-withdrawals-02")]
    [Trait("AC", "P74-F06-pot-withdrawals-03")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PayPalDecember2026(bool isTracked)
    {
        await SaveCardAsync(isTracked);
        foreach (var (day, amount) in new[] { (8, 19.76m), (8, 18.27m), (15, 14.90m), (20, 29.47m) })
        {
            await BuyAsync(new DateOnly(2026, 11, day), amount);
        }

        var withdrawals = new[] { await WithdrawAsync(1.36m), await WithdrawAsync(29.48m) };
        var potBefore = await PotBalanceAsync();
        var fromPotsBefore = (await AccountAsync(PaypalId, 2026, 12)).PotLinkedOwed;

        await (isTracked ? RecordPaymentAsync(113.24m) : MarkDecemberPaidAsync());

        using (new AssertionScope())
        {
            fromPotsBefore.Should().Be(30.84m);
            (await AccountAsync(BarclaysId, 2026, 12)).Balance.Should().Be(1000m - 82.40m);
            potBefore.Should().Be(500m - 30.84m);
            (await PotBalanceAsync()).Should().Be(potBefore);
            foreach (var withdrawal in withdrawals)
            {
                await ShouldBeTakenFromThePotsAsync(withdrawal);
            }

            (await CategoryTotalsAsync()).Should().BeEquivalentTo(new Dictionary<string, decimal>
            {
                ["Extras"] = 82.40m, ["Saude"] = 30.84m, ["Reserva"] = -30.84m
            });
            foreach (var (year, month) in new[] { (2026, 12), (2027, 1), (2027, 2) })
            {
                var paypal = await AccountAsync(PaypalId, year, month);
                var listed = await ListedPaypalAsync(year, month);
                paypal.TotalOwed.Should().Be(0m);
                paypal.PotLinkedOwed.Should().Be(0m);
                listed.PotLinkedOwed.Should().Be(0m);
                (listed.NextStatement?.PotLinkedTotal ?? 0m).Should().Be(0m);
            }
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-09")]
    public async Task TurnTrackingOnThenPay()
    {
        await SaveCardAsync(isTracked: false);
        var withdrawal = await WithdrawAsync(29.48m);

        await SaveCardAsync(isTracked: true);
        var pending = await OperationAsync(withdrawal);
        await RecordPaymentAsync(29.48m);

        using (new AssertionScope())
        {
            pending.InvestmentWithdrawal.Should().Be("Pending");
            await ShouldBeTakenFromThePotsAsync(withdrawal);
            (await AccountAsync(BarclaysId, 2026, 12)).Balance.Should().Be(1000m);
        }
    }

    private async Task ShouldBeTakenFromThePotsAsync(Guid operationId)
    {
        var operation = await OperationAsync(operationId);
        operation.InvestmentWithdrawal.Should().Be("Done");
        operation.InvestmentWithdrawalBankId.Should().Be(Guid.Parse(BarclaysId));
        operation.InvestmentWithdrawalDate.Should().Be(PaymentDate);
    }

    private async Task SaveCardAsync(bool isTracked) =>
        (await Client.PutAsJsonAsync($"{Api}/accounts/{PaypalId}", new AccountUpdateDTO
        {
            TemplateName = "CreditCard",
            Name = "Paypal Credit",
            Currency = "GBP",
            IsActive = true,
            StatementClosingDay = 5,
            PaymentDueDays = 25,
            TracksZeroPercentOffers = isTracked,
            ZeroPercentOfferMinimumPurchase = isTracked ? 99m : null,
            ZeroPercentOfferMonths = isTracked ? 4 : null
        })).EnsureSuccessStatusCode();

    private async Task BuyAsync(DateOnly date, decimal value) =>
        (await Client.PostAsJsonAsync($"{Api}/expenses", new ExpenseCreateDTO
        {
            Date = date,
            Description = "Purchase",
            Value = value,
            CategoryId = Guid.Parse(ExtrasId),
            CreditCardId = Guid.Parse(PaypalId)
        })).EnsureSuccessStatusCode();

    private async Task<Guid> WithdrawAsync(decimal amount)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/accounts/{ReservaId}/withdrawals", new PotWithdrawalRequestDTO
        {
            PotId = Guid.Parse(InvestimentoId),
            Amount = amount,
            Date = new DateOnly(2026, 12, 1),
            Description = "Dentist",
            CreditCardId = Guid.Parse(PaypalId),
            StatementYear = 2026,
            StatementMonth = 12,
            CategoryId = Guid.Parse(SaudeId)
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PotOperationDTO>())!.OperationId;
    }

    private async Task RecordPaymentAsync(decimal amount) =>
        (await Client.PostAsJsonAsync($"{Api}/accounts/card-payments", new CardPaymentRequestDTO
        {
            CardId = Guid.Parse(PaypalId),
            BankId = Guid.Parse(BarclaysId),
            Date = PaymentDate,
            Amount = amount
        })).EnsureSuccessStatusCode();

    private async Task MarkDecemberPaidAsync()
    {
        var statements = await Client.GetFromJsonAsync<List<AccountStatementDTO>>($"{Api}/accounts/{PaypalId}/statements");
        var december = statements!.Single(statement => statement is { Year: 2026, Month: 12 });
        (await Client.PostAsJsonAsync($"{Api}/card-statements/{december.Id}/mark-paid", new MarkCardStatementPaidDTO
        {
            PaymentSourceBankId = Guid.Parse(BarclaysId),
            Date = PaymentDate
        })).EnsureSuccessStatusCode();
    }

    private async Task<PotOperationDTO> OperationAsync(Guid operationId) =>
        (await Client.GetFromJsonAsync<PotOperationDTO>($"{Api}/accounts/operations/{operationId}"))!;

    private async Task<AccountDetailDTO> AccountAsync(string id, int year, int month) =>
        (await Client.GetFromJsonAsync<AccountDetailDTO>($"{Api}/accounts/{id}/{year}/{month}"))!;

    private async Task<AccountGroupMemberDTO> ListedPaypalAsync(int year, int month) =>
        (await Client.GetFromJsonAsync<List<AccountTemplateGroupDTO>>($"{Api}/accounts/groups/by-template/{year}/{month}"))!
            .SelectMany(group => group.Members)
            .Single(member => member.AccountId == Guid.Parse(PaypalId));

    private async Task<decimal> PotBalanceAsync() => (await AccountAsync(ReservaId, 2026, 12)).Balance;

    private async Task<Dictionary<string, decimal>> CategoryTotalsAsync() =>
        (await Client.GetFromJsonAsync<List<CategoryTotalDTO>>($"{Api}/expenses/month/2026/12/category-totals"))!
            .Where(total => total.TotalValue != 0m)
            .ToDictionary(total => total.Category, total => total.TotalValue);

    private const string SeededData = $$"""
        {
          "Accounts": [
            { "Id": "{{PaypalId}}", "Name": "Paypal Credit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "{{BarclaysId}}", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 1000, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null },
            { "Id": "{{ReservaId}}", "Name": "Reserva", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [
              { "Id": "{{InvestimentoId}}", "Name": "Investimento", "IsActive": true, "SplitPercentage": 100 }
            ], "CategoryId": "{{ReservaCategoryId}}" }
          ],
          "Categories": [
            { "Id": "{{ExtrasId}}", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{SaudeId}}", "Name": "Saude", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "{{ReservaCategoryId}}", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "ReserveMovements": [
            { "Id": "7a2f0000-0000-0000-0000-000000000401", "BucketId": "{{InvestimentoId}}", "Amount": 500, "Date": "2026-09-01", "Description": "Split", "IncomeId": null }
          ],
          "Version": 5
        }
        """;
}
