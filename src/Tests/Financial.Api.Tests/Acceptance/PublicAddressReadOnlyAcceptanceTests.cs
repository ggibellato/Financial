using System.Net;
using System.Text;
using Financial.Api.Access;
using Financial.Api.Tests.Access;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class PublicAddressReadOnlyAcceptanceTests
{
    private const string Api = "/api/v1/financial";
    private const string Expenses = $"{Api}/expenses";

    private const string Admin = TemporaryAccessFile.AdminEmail;
    private const string Viewer = TemporaryAccessFile.ViewerEmail;
    private const string ThisComputer = "local";
    private const string PublicAddress = "public";
    private const string PublicCode = "publicReadOnly";
    private const string ViewerCode = "readOnlyAccess";
    private const string Groceries = "Weekly groceries";

    private const string ValidExpense = $$"""
        {
          "date": "2026-07-15",
          "description": "{{Groceries}}",
          "value": 54.32,
          "categoryId": "8f3b1c1a-2e3a-4b1a-9a7f-600000000008",
          "paymentSourceBankId": "8f3b1c1a-2e3a-4b1a-9a7f-100000000001"
        }
        """;

    [Fact]
    [Trait("AC", "P79-F04-read-only-public-address-01")]
    [Trait("AC", "P79-CF-cross-feature-04")]
    public async Task EveryAddressThatSaves_AsTheAdminThroughThePublicAddress_Returns403()
    {
        await using var host = new AccessTestHost(TemporaryAccessFile.PublicAddressReadOnly);
        var requests = EndpointRequests.EndpointsOf(host.Services)
            .Where(EndpointRequests.IsNotAPlainRead)
            .Select(EndpointRequests.RequestFor)
            .Select(request => Through(request, PublicAddress))
            .ToList();
        requests.Should().HaveCountGreaterThan(80);
        var before = host.ReadDataFiles();

        await AccessRefusals.ShouldMeetEveryRequestAsync(
            host, requests, [Admin], TemporaryAccessFile.Secret, HttpStatusCode.Forbidden, PublicCode);

        host.ReadDataFiles().Should().Be(before);
    }

    [Fact]
    [Trait("AC", "P79-F04-read-only-public-address-01")]
    public async Task ASaveOfTheAdmin_IsRefusedThroughThePublicAddress_AndStoredFromThisComputer()
    {
        await using var host = new AccessTestHost(TemporaryAccessFile.PublicAddressReadOnly);

        var refused = await SaveAsync(host, Admin, PublicAddress);
        var afterTheRefusal = host.ReadDataFiles().CashFlow;
        var saved = await SaveAsync(host, Admin, ThisComputer);

        var problem = await AccessRefusals.ReadJsonAsync(refused);
        using var _ = new AssertionScope();
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        problem.GetProperty("code").GetString().Should().Be(PublicCode);
        problem.GetProperty("detail").GetString().Should().Be("Saving from the public address is turned off. Nothing was saved.");
        afterTheRefusal.Should().NotContain(Groceries);
        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        host.ReadDataFiles().CashFlow.Should().Contain(Groceries);
    }

    [Theory]
    [InlineData(TemporaryAccessFile.AdminAndViewer)]
    [InlineData(TemporaryAccessFile.PublicAddressNotReadOnly)]
    [Trait("AC", "P79-F04-read-only-public-address-02")]
    public async Task WithTheSwitchOff_TheAdminSavesThroughBothAddresses_AndAViewerThroughNeither(string accessFile)
    {
        await using var host = new AccessTestHost(accessFile);

        using var _ = new AssertionScope();
        foreach (var address in new[] { PublicAddress, ThisComputer })
        {
            (await SaveAsync(host, Admin, address)).StatusCode.Should().Be(HttpStatusCode.OK, address);
            (await SaveAsync(host, Viewer, address)).StatusCode.Should().Be(HttpStatusCode.Forbidden, address);
        }
    }

    [Theory]
    [InlineData]
    [InlineData("")]
    [InlineData("home")]
    [InlineData("Local")]
    [InlineData("local,local")]
    [InlineData("local", "local")]
    [InlineData("local", "public")]
    [Trait("AC", "P79-F04-read-only-public-address-03")]
    public async Task AnAddressThatIsMissingUnknownOrRepeated_CountsAsPublic(params string[] addresses)
    {
        await using var host = new AccessTestHost(TemporaryAccessFile.PublicAddressReadOnly);

        var response = await SaveAsync(host, Admin, addresses);

        using var _ = new AssertionScope();
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AccessRefusals.ReadJsonAsync(response)).GetProperty("code").GetString().Should().Be(PublicCode);
    }

    [Fact]
    [Trait("AC", "P79-F04-read-only-public-address-04")]
    public async Task TurningTheSwitchOnAndOff_AppliesToTheNextSave()
    {
        await using var host = new AccessTestHost();
        var before = await SaveAsync(host, Admin, PublicAddress);

        host.AccessFile.Write(TemporaryAccessFile.PublicAddressReadOnly);
        var whileOn = await SaveAsync(host, Admin, PublicAddress);
        host.AccessFile.Write(TemporaryAccessFile.PublicAddressNotReadOnly);
        var after = await SaveAsync(host, Admin, PublicAddress);

        using var _ = new AssertionScope();
        before.StatusCode.Should().Be(HttpStatusCode.OK);
        whileOn.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        after.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Admin, PublicAddress, "false", PublicCode)]
    [InlineData(Admin, ThisComputer, "true", null)]
    [InlineData(Viewer, PublicAddress, "false", ViewerCode)]
    [InlineData(Viewer, ThisComputer, "false", ViewerCode)]
    [Trait("AC", "P79-CF-cross-feature-03")]
    public async Task TheAccessAnswer_SaysWhySavingIsNotAllowed(string email, string address, string canSave, string? reason)
    {
        await using var host = new AccessTestHost(TemporaryAccessFile.PublicAddressReadOnly);

        var response = await host.SendAsync(Through(new HttpRequestMessage(HttpMethod.Get, $"{Api}/access"), address), [email]);

        var answer = await AccessRefusals.ReadJsonAsync(response);
        using var _ = new AssertionScope();
        answer.GetProperty("canSave").GetRawText().Should().Be(canSave);
        answer.GetProperty("readOnlyReason").GetString().Should().Be(reason);
    }

    [Fact]
    public async Task WithTheCheckOff_TheAddressChangesNothing()
    {
        await using var host = new AccessTestHost(TemporaryAccessFile.PublicAddressReadOnly, requirePerson: false);

        (await SaveAsync(host, Admin, PublicAddress)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ARefusedSave_IsLoggedWithItsReason_AndNoEmail()
    {
        await using var host = new AccessTestHost(TemporaryAccessFile.PublicAddressReadOnly);

        await SaveAsync(host, Admin, PublicAddress);

        using var _ = new AssertionScope();
        AccessRefusals.LoggedReasons(host).Should().Equal("PublicReadOnly");
        host.Logs.Entries.Select(entry => $"{entry.Message} {entry.Exception}").Should().NotContain(entry => entry.Contains(Admin));
    }

    private static Task<HttpResponseMessage> SaveAsync(AccessTestHost host, string email, params string[] addresses)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Expenses)
        {
            Content = new StringContent(ValidExpense, Encoding.UTF8, "application/json")
        };
        return host.SendAsync(Through(request, addresses), [email]);
    }

    private static HttpRequestMessage Through(HttpRequestMessage request, params string[] addresses)
    {
        if (addresses.Length > 0)
        {
            request.Headers.Add(AccessMiddleware.AddressHeader, addresses);
        }

        return request;
    }
}
