using System.Net;
using System.Text;
using System.Text.Json;
using Financial.Api.Access;
using Financial.Api.Tests.Access;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Routing;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class SavesRefusedAcceptanceTests
{
    private const string Api = "/api/v1/financial";
    private const string Expenses = $"{Api}/expenses";
    private const string Accounts = $"{Api}/accounts";
    private const string BarclaysId = "8f3b1c1a-2e3a-4b1a-9a7f-100000000001";

    private const string PatternStart = "api/v{version:apiVersion}/financial/";
    private const string SearchPattern = PatternStart + "accounts/{id:guid}/transactions/search";
    private const string ConnectPattern = PatternStart + "integrations/calendar/connect";
    private const string CallbackPattern = PatternStart + "integrations/calendar/callback";

    private const string Admin = TemporaryAccessFile.AdminEmail;
    private const string Viewer = TemporaryAccessFile.ViewerEmail;
    private const string ReadOnlyCode = "readOnlyAccess";
    private const string Groceries = "Weekly groceries";

    private const string ValidExpense = $$"""
        {
          "date": "2026-07-15",
          "description": "{{Groceries}}",
          "value": 54.32,
          "categoryId": "8f3b1c1a-2e3a-4b1a-9a7f-600000000008",
          "paymentSourceBankId": "{{BarclaysId}}"
        }
        """;

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-01")]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-03")]
    public async Task EveryAddressThatIsNotAPlainRead_AsAViewer_Returns403()
    {
        await using var host = new AccessTestHost();
        var requests = EndpointRequests.EndpointsOf(host.Services)
            .Where(IsNotAPlainRead)
            .Select(EndpointRequests.RequestFor)
            .Append(new HttpRequestMessage(HttpMethod.Post, $"{Api}/an-address-that-does-not-exist"))
            .Append(new HttpRequestMessage(HttpMethod.Delete, Accounts))
            .ToList();
        requests.Should().HaveCountGreaterThan(80);
        var before = host.ReadDataFiles();

        await AccessRefusals.ShouldMeetEveryRequestAsync(
            host, requests, [Viewer], TemporaryAccessFile.Secret, HttpStatusCode.Forbidden, ReadOnlyCode);

        host.ReadDataFiles().Should().Equal(before);
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-01")]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-03")]
    public async Task OnlyTheSearchAndTheCalendarConnection_AreMarked()
    {
        await using var host = new AccessTestHost();

        var marked = EndpointRequests.EndpointsOf(host.Services)
            .Select(endpoint => (Pattern: PatternOf(endpoint), Mark: endpoint.Metadata.GetMetadata<SavesAttribute>()))
            .Where(endpoint => endpoint.Mark is not null)
            .Select(endpoint => (endpoint.Pattern, endpoint.Mark!.Saves));

        marked.Should().BeEquivalentTo([(SearchPattern, false), (ConnectPattern, true), (CallbackPattern, true)]);
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-01")]
    public async Task WhatOnlyReads_AsAViewer_Answers()
    {
        await using var host = new AccessTestHost();

        var search = await SendAsync(host, HttpMethod.Post, $"{Accounts}/{BarclaysId}/transactions/search", Viewer, "{}");
        var get = await host.GetAsync(Accounts, Viewer);
        var head = await SendAsync(host, HttpMethod.Head, Accounts, Viewer);

        using var _ = new AssertionScope();
        search.StatusCode.Should().Be(HttpStatusCode.OK);
        get.StatusCode.Should().Be(HttpStatusCode.OK);
        head.StatusCode.Should().NotBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(ValidExpense)]
    [InlineData("{ not json")]
    [InlineData(null)]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-02")]
    public async Task ASave_WithAValidAnInvalidAndNoBody_GetsTheSameRefusal(string? body)
    {
        await using var host = new AccessTestHost();

        var response = await SendAsync(host, HttpMethod.Post, Expenses, Viewer, body);

        var problem = await AccessRefusals.ReadJsonAsync(response);
        using var _ = new AssertionScope();
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        problem.GetProperty("status").GetInt32().Should().Be(403);
        problem.GetProperty("code").GetString().Should().Be(ReadOnlyCode);
        problem.GetProperty("detail").GetString().Should().Be("This account can only read. Nothing was saved.");
        problem.TryGetProperty("email", out JsonElement _).Should().BeFalse();
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-07")]
    public async Task EveryAddress_AsTheAdmin_IsNotRefused()
    {
        await using var host = new AccessTestHost();
        var refused = new List<string>();

        foreach (var request in EndpointRequests.EndpointsOf(host.Services).Select(EndpointRequests.RequestFor))
        {
            var response = await host.SendAsync(request, [Admin]);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                refused.Add($"{request.Method} {request.RequestUri}");
            }
        }

        refused.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-07")]
    public async Task AnExpenseSavedByTheAdmin_WithTheCheckOn_IsStored()
    {
        await using var host = new AccessTestHost();

        var response = await SendAsync(host, HttpMethod.Post, Expenses, Admin, ValidExpense);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        host.ReadCashFlowData().Should().Contain(Groceries);
    }

    [Fact]
    [Trait("AC", "P79-CF-cross-feature-01")]
    public async Task AnAdminMadeViewer_HasTheNextSaveRefused()
    {
        var twoAdmins = TemporaryAccessFile.AdminAndViewer.Replace("\"viewer\"", "\"admin\"");
        await using var host = new AccessTestHost(twoAdmins);
        var asAdmin = await SendAsync(host, HttpMethod.Post, Expenses, Viewer, ValidExpense);
        var saved = host.ReadCashFlowData();

        host.AccessFile.Write(TemporaryAccessFile.AdminAndViewer);
        var asViewer = await SendAsync(host, HttpMethod.Post, Expenses, Viewer, ValidExpense);

        using var _ = new AssertionScope();
        asAdmin.StatusCode.Should().Be(HttpStatusCode.OK);
        asViewer.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        host.ReadCashFlowData().Should().Be(saved);
    }

    [Theory]
    [InlineData(Admin, true)]
    [InlineData(Viewer, false)]
    [Trait("AC", "P79-CF-cross-feature-02")]
    public async Task TheAccessAnswerAndTheRefusal_GiveTheSameReason(string email, bool canSave)
    {
        await using var host = new AccessTestHost();

        var answer = await AccessRefusals.ReadJsonAsync(await host.GetAsync($"{Api}/access", email));
        var save = await SendAsync(host, HttpMethod.Post, Expenses, email, ValidExpense);

        using var _ = new AssertionScope();
        answer.GetProperty("canSave").GetBoolean().Should().Be(canSave);
        save.IsSuccessStatusCode.Should().Be(canSave);
        if (!canSave)
        {
            var refusal = await AccessRefusals.ReadJsonAsync(save);
            refusal.GetProperty("code").GetString().Should().Be(answer.GetProperty("readOnlyReason").GetString());
        }
    }

    [Fact]
    public async Task ARefusedSave_IsLoggedWithNoEmailAndNoContent()
    {
        await using var host = new AccessTestHost();

        await SendAsync(host, HttpMethod.Post, Expenses, Viewer, ValidExpense);

        using var _ = new AssertionScope();
        AccessRefusals.LoggedReasons(host).Should().Equal("ReadOnlyAccess");
        host.Logs.Entries.Select(entry => $"{entry.Message} {entry.Exception}").Should()
            .NotContain(entry => entry.Contains(Viewer) || entry.Contains(Groceries));
    }

    private static bool IsNotAPlainRead(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [HttpMethod.Get.Method];
        return PatternOf(endpoint) switch
        {
            SearchPattern => false,
            ConnectPattern or CallbackPattern => true,
            _ => methods.Any(method => method != HttpMethod.Get.Method && method != HttpMethod.Head.Method)
        };
    }

    private static string PatternOf(RouteEndpoint endpoint) => endpoint.RoutePattern.RawText!.TrimStart('/');

    private static Task<HttpResponseMessage> SendAsync(AccessTestHost host, HttpMethod method, string address, string email, string? body = null)
    {
        var request = new HttpRequestMessage(method, address);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return host.SendAsync(request, [email]);
    }
}
