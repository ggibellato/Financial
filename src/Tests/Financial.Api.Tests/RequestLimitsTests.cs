using System.Net;
using System.Text;
using FluentAssertions;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class RequestLimitsTests : ApiEndpointTests
{
    private const string BankId = "8f3b1c1a-2e3a-4b1a-9a7f-100000000001";
    private const string OtherBankId = "8f3b1c1a-2e3a-4b1a-9a7f-100000000003";
    private const string CategoryId = "8f3b1c1a-2e3a-4b1a-9a7f-600000000008";
    private const string PotsId = "8f3b1c1a-2e3a-4b1a-9a7f-900000000001";
    private const string NumberMessage = "Enter a number between -1,000,000,000 and 1,000,000,000.";
    private const string EmptyEntryMessage = "A list in the request has an empty entry.";

    [Theory]
    [InlineData("1000000000.01")]
    [InlineData("79228162514264337593543950335")]
    [InlineData("\"1000000000.01\"")]
    public async Task Transfer_AmountOverTheLimit_IsRefused(string amount)
    {
        var response = await SendAsync(HttpMethod.Post, "accounts/transfers", TransferOf(amount));

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, NumberMessage);
    }

    [Theory]
    [InlineData("1000000000")]
    [InlineData("\"10.50\"")]
    public async Task Transfer_AmountWithinTheLimit_IsSaved(string amount)
    {
        var response = await SendAsync(HttpMethod.Post, "accounts/transfers", TransferOf(amount));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("-1000000000", HttpStatusCode.OK)]
    [InlineData("-1000000000.01", HttpStatusCode.BadRequest)]
    public async Task Expense_NegativeValue_HasTheSameLimit(string value, HttpStatusCode expected)
    {
        var body = $$"""
            { "date": "2026-07-25", "description": "Refund", "value": {{value}},
              "categoryId": "{{CategoryId}}", "paymentSourceBankId": "{{BankId}}" }
            """;

        var response = await SendAsync(HttpMethod.Post, "expenses", body);

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task Credit_AbsurdValue_IsNotSavedAndTheSummaryStillOpens()
    {
        const string body = """
            { "brokerName": "XPI", "portfolioName": "Default", "assetName": "BCIA11", "type": "Dividend",
              "date": "2026-06-15T00:00:00", "value": 79228162514264337593543950335 }
            """;

        var response = await SendAsync(HttpMethod.Post, "credits", body);

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, NumberMessage);
        SavedInvestmentData().Should().NotContain("79228162514264337593543950335");
        (await Client.GetAsync($"{Api}/summary/broker/XPI")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(2_000, HttpStatusCode.OK)]
    [InlineData(2_001, HttpStatusCode.BadRequest)]
    public async Task Broker_NameLength_IsLimited(int length, HttpStatusCode expected)
    {
        var body = $$"""{ "name": "{{new string('A', length)}}", "currency": "GBP" }""";

        var response = await SendAsync(HttpMethod.Post, "brokers", body);

        response.StatusCode.Should().Be(expected);
    }

    [Theory]
    [InlineData("POST", "asset-records", """{ "date": "2026-06-15", "values": [null] }""")]
    [InlineData("POST", $"accounts/{PotsId}/deposits", """{ "amount": 10, "date": "2026-06-15", "description": "Test", "fundingLines": [null] }""")]
    [InlineData("PUT", $"accounts/{PotsId}/pots", """{ "pots": [null] }""")]
    [InlineData("PUT", "price-check/prices", """{ "prices": [null] }""")]
    [InlineData("POST", "transactions/recalculate-quotas", """{ "brokerName": "XPI", "portfolioName": "Default", "assetName": "BCIA11", "purchases": [null] }""")]
    public async Task ListWithAnEmptyEntry_IsRefused(string method, string path, string body)
    {
        var response = await SendAsync(new HttpMethod(method), path, body);

        await ShouldBeProblemAsync(response, HttpStatusCode.BadRequest, EmptyEntryMessage);
    }

    private static string TransferOf(string amount) =>
        $$"""{ "date": "2026-07-25", "sourceAccountId": "{{BankId}}", "destinationAccountId": "{{OtherBankId}}", "amount": {{amount}} }""";

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string body) =>
        Client.SendAsync(new HttpRequestMessage(method, $"{Api}/{path}") { Content = new StringContent(body, Encoding.UTF8, "application/json") });
}
