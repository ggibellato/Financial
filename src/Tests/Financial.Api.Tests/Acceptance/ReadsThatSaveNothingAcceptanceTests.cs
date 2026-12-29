using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Financial.Api.Access;
using Financial.Api.Tests.Access;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.Investment.Application.Interfaces;
using Financial.Shared.Abstractions.Currencies.FxRates;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class ReadsThatSaveNothingAcceptanceTests
{
    private const string Api = "/api/v1/financial";
    private const string StatementsPattern = EndpointRequests.ApiPatternStart + "accounts/{id:guid}/statements";

    private const string Admin = TemporaryAccessFile.AdminEmail;
    private const string Viewer = TemporaryAccessFile.ViewerEmail;

    private const string BankId = "8f3b1c1a-2e3a-4b1a-9a7f-100000000001";
    private const string CardId = "8f3b1c1a-2e3a-4b1a-9a7f-500000000004";
    private const string ChargeDescription = "A charge by the admin";
    private const string PotsId = "8f3b1c1a-2e3a-4b1a-9a7f-900000000001";
    private const string Holding = "brokerName=XPI&portfolioName=Default&assetName=BCIA11&exchange=BVMF&ticker=BCIA11";
    private const string Query = $"?{Holding}&date=2026-10-01&months=2026-09&jurisdiction=BR&taxYear=2025&displayCurrency=GBP";

    private static readonly Dictionary<string, string> Values = new()
    {
        ["brokerName"] = "XPI",
        ["portfolioName"] = "Default",
        ["assetName"] = "BCIA11",
        ["ticker"] = "BCIA11",
        ["potsId"] = PotsId,
        ["id"] = BankId,
        ["year"] = "2026",
        ["month"] = "9"
    };

    private static readonly Dictionary<string, string> CardValues = new() { ["id"] = CardId };

    private static readonly string[] ReadsOfWhatTheTestDataDoesNotHave =
    [
        EndpointRequests.ApiPatternStart + "accounts/{id:guid}/breakdown",
        EndpointRequests.ApiPatternStart + "accounts/operations/{operationId:guid}",
        EndpointRequests.ApiPatternStart + "asset-records/{id:guid}",
        EndpointRequests.ApiPatternStart + "expenses/{id:guid}/refund-application",
        EndpointRequests.ApiPatternStart + "tax-workbook/bens-e-direitos/{brokerName}/{portfolioName}/{assetName}"
    ];

    private static readonly FxRateRecord AnyRate = new(5m, 0.8m, "test", TestClock.Default);

    [Theory]
    [InlineData(Viewer, TemporaryAccessFile.AdminAndViewer)]
    [InlineData(Admin, TemporaryAccessFile.PublicAddressReadOnly)]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-04")]
    [Trait("AC", "P79-F04-read-only-public-address-05")]
    public async Task EveryRead_ThatMayNotSave_LeavesTheDataUnchanged(string email, string accessFile)
    {
        await using var host = HostWithRealRates(accessFile);
        ConnectTheCalendar(host);
        await SaveWhatIsInMemoryAsync(host);
        var before = host.ReadDataFiles();

        await SendEveryReadAsync(host, email);

        host.ReadDataFiles().Should().Be(before);
        await SaveWhatIsInMemoryAsync(host);
        host.ReadDataFiles().Should().Be(before);
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-04")]
    public async Task TheSameReads_AsTheAdmin_ChangeTheData()
    {
        await using var host = HostWithRealRates();
        ConnectTheCalendar(host);
        await SaveWhatIsInMemoryAsync(host);
        var before = host.ReadDataFiles();

        await SendEveryReadAsync(host, Admin);

        var after = host.ReadDataFiles();
        using var _ = new AssertionScope();
        after.Investment.Should().NotBe(before.Investment);
        after.CashFlow.Should().NotBe(before.CashFlow);
        after.ExchangeRates.Should().NotBe(before.ExchangeRates);
        after.CalendarConnection.Should().NotBe(before.CalendarConnection);
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-05")]
    public async Task AViewer_GetsThePriceAndTheTithe_AndTheAdminsNextSaveHasNeither()
    {
        await using var host = new AccessTestHost();

        var price = await AccessRefusals.ReadJsonAsync(await host.GetAsync($"{Api}/prices/current?{Holding}", Viewer));
        var tithe = await host.GetAsync($"{Api}/tithe/month/2026/10", Viewer);
        await SaveAsync(host, HttpMethod.Put, $"{Api}/reporting-currency", new { currency = "USD" });
        await SaveAsync(host, HttpMethod.Post, $"{Api}/expenses", CardCharge(new DateOnly(2026, 10, 1)));

        var saved = host.ReadDataFiles();
        using var _ = new AssertionScope();
        price.GetProperty("price").GetDecimal().Should().Be(10.5m);
        tithe.StatusCode.Should().Be(HttpStatusCode.OK);
        saved.Investment.Should().Contain("USD").And.NotContain("10.5");
        JsonDocument.Parse(saved.CashFlow!).RootElement.GetProperty("TitheCarryForwardEffectiveFrom").ValueKind.Should().Be(JsonValueKind.Null);
        saved.CashFlow.Should().Contain(ChargeDescription);
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-05")]
    public async Task AViewer_GetsAFigureWithARateNotStored_AndTheRateIsNotKept()
    {
        await using var host = HostWithRealRates();

        var dashboard = await AccessRefusals.ReadJsonAsync(await host.GetAsync($"{Api}/dashboard?displayCurrency=GBP", Viewer));
        await host.Services.GetRequiredService<IFxRateStore>().SetRateAsync(new DateOnly(2020, 1, 1), AnyRate);

        using var _ = new AssertionScope();
        dashboard.GetProperty("convertedIncomeLifetime").GetDecimal().Should().Be(1.76m);
        host.ReadDataFiles().ExchangeRates.Should().Contain("2020-01-01").And.NotContain("2024-02-01");
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-08")]
    public async Task ACalendarSyncOfTheAdmin_RecordsItsResult_AfterTheAnswerAndAViewersRead()
    {
        var syncMayFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calendar = new FakeCalendarProvider { CreateEventMayFinish = syncMayFinish.Task };
        await using var host = new AccessTestHost(calendar: calendar);
        ConnectTheCalendar(host, TestClock.Default.AddHours(1));
        await SaveAsync(host, HttpMethod.Post, $"{Api}/expenses", CardCharge(new DateOnly(2026, 10, 1)));

        await SaveAsync(host, HttpMethod.Put, $"{Api}/accounts/{CardId}/statements/2026/10/due-date", new { dueDate = "2026-10-20" });
        await Eventually.HoldsAsync(() => calendar.CreatedEvents.Count == 1);
        await host.GetAsync($"{Api}/integrations/calendar/status", Viewer);
        host.ReadDataFiles().CalendarConnection.Should().NotContain(calendar.CreatedEventId);
        syncMayFinish.SetResult();

        await Eventually.HoldsAsync(() => ConnectionOf(host)!.CardEventIds.ContainsKey(Guid.Parse(CardId)));
    }

    private static object CardCharge(DateOnly date) => new
    {
        date,
        description = ChargeDescription,
        value = 55.5m,
        categoryId = "8f3b1c1a-2e3a-4b1a-9a7f-600000000008",
        creditCardId = CardId,
        invoiceDate = date
    };

    private static async Task SaveAsync(AccessTestHost host, HttpMethod method, string address, object body)
    {
        var response = await host.SendAsync(new HttpRequestMessage(method, address) { Content = JsonContent.Create(body) }, [Admin]);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());
    }

    private static CalendarConnection? ConnectionOf(AccessTestHost host) => host.Services.GetRequiredService<ICalendarConnectionStore>().Load();

    private static AccessTestHost HostWithRealRates(string accessFile = TemporaryAccessFile.AdminAndViewer) => new(accessFile, exchangeRates: new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(
            """[{ "base": "USD", "quote": "BRL", "rate": 5 }, { "base": "USD", "quote": "GBP", "rate": 0.8 }]""", Encoding.UTF8, "application/json")
    }));

    private static void ConnectTheCalendar(AccessTestHost host, DateTimeOffset? tokenExpiresAt = null) =>
        host.Services.GetRequiredService<ICalendarConnectionStore>().Save(new CalendarConnection(
            "user@gmail.com", "cal-1", "old-token", "refresh-token", tokenExpiresAt ?? TestClock.Default.AddHours(-1), TestClock.Default, new Dictionary<Guid, string>()));

    private static async Task SaveWhatIsInMemoryAsync(AccessTestHost host)
    {
        await host.Services.GetRequiredService<ICashFlowRepository>().ApplyAndSaveAsync(() => true);
        await host.Services.GetRequiredService<IInvestmentRepository>().ApplyAndSaveAsync(() => true);
        await host.Services.GetRequiredService<IFxRateStore>().SetRateAsync(new DateOnly(2020, 1, 1), AnyRate);
    }

    private static async Task SendEveryReadAsync(AccessTestHost host, string email)
    {
        var reads = EndpointRequests.EndpointsOf(host.Services).Where(IsARead).ToList();
        reads.Should().HaveCountGreaterThan(60);
        var unanswered = new List<string>();
        foreach (var read in reads)
        {
            var response = await host.SendAsync(RequestFor(read), [email]);
            if (!response.IsSuccessStatusCode)
            {
                response.StatusCode.Should().BeOneOf([HttpStatusCode.BadRequest, HttpStatusCode.NotFound], EndpointRequests.PatternOf(read));
                unanswered.Add(EndpointRequests.PatternOf(read));
            }
        }

        unanswered.Should().BeEquivalentTo(ReadsOfWhatTheTestDataDoesNotHave);
    }

    private static bool IsARead(RouteEndpoint endpoint) =>
        EndpointRequests.PatternOf(endpoint).StartsWith(EndpointRequests.ApiPatternStart, StringComparison.Ordinal)
        && (endpoint.Metadata.GetMetadata<SavesAttribute>() is { } mark
            ? !mark.Saves
            : EndpointRequests.MethodsOf(endpoint).Contains(HttpMethod.Get.Method));

    private static HttpRequestMessage RequestFor(RouteEndpoint endpoint)
    {
        var request = EndpointRequests.RequestFor(endpoint, EndpointRequests.PatternOf(endpoint) == StatementsPattern ? CardValues : Values);
        if (request.Method == HttpMethod.Post)
        {
            request.Content = JsonContent.Create(new { });
        }
        else
        {
            request.RequestUri = new Uri(request.RequestUri + Query, UriKind.Relative);
        }

        return request;
    }
}
