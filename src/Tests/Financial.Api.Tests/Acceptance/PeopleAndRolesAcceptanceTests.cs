using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Financial.Api.Access;
using Financial.Api.Tests.Access;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class PeopleAndRolesAcceptanceTests
{
    private const string Accounts = "/api/v1/financial/accounts";
    private const string Health = "/api/v1/financial/health";
    private const string HealthPattern = "api/v{version:apiVersion}/financial/health";
    private const string WebAppFallbackPattern = "{*path:nonfile}";

    private const string Admin = TemporaryAccessFile.AdminEmail;
    private const string Viewer = TemporaryAccessFile.ViewerEmail;
    private const string Stranger = TemporaryAccessFile.StrangerEmail;
    private const string WrongSecret = "another-made-up-secret-0123456789-abcdef";

    private static readonly string[] SwaggerAddresses =
        ["/swagger", "/swagger/", "/swagger/index.html", "/swagger/index.js", "/swagger/swagger-ui.css", "/openapi/v1.json"];

    private static readonly Dictionary<string, string> WebApp = new()
    {
        ["index.html"] = "<html>web-app</html>",
        ["assets/index-Ab12Cd34.js"] = "console.log('web-app');"
    };

    [Theory]
    [InlineData(" ADMIN@example.com ", Admin, "Admin")]
    [InlineData("Viewer@Example.com", Viewer, "Viewer")]
    [Trait("AC", "P79-F01-people-and-roles-01")]
    public async Task EmailOnTheList_InAnyLetterCase_OpensTheApi(string sentEmail, string emailInTheFile, string role)
    {
        await using var host = new AccessTestHost();

        var api = await host.GetAsync(Accounts, sentEmail);
        var person = host.LastPerson;
        var swagger = await host.GetAsync("/swagger/index.html", sentEmail);

        using var _ = new AssertionScope();
        api.StatusCode.Should().Be(HttpStatusCode.OK);
        swagger.StatusCode.Should().Be(HttpStatusCode.OK);
        person.Should().Be(new SignedInPerson(emailInTheFile, Enum.Parse<AccessRole>(role)));
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-02")]
    public async Task EveryAddress_WithNoEmail_Returns401()
    {
        await using var host = new AccessTestHost();

        await ShouldRefuseEveryAddressAsync(host, [], TemporaryAccessFile.Secret, HttpStatusCode.Unauthorized, "signInRequired");
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-02")]
    public async Task EveryAddress_WithAnEmailNotOnTheList_Returns403()
    {
        await using var host = new AccessTestHost();

        await ShouldRefuseEveryAddressAsync(host, [Stranger], TemporaryAccessFile.Secret, HttpStatusCode.Forbidden, "accessDenied");

        var problem = await ProblemAsync(await host.GetAsync(Accounts, Stranger));
        problem.GetProperty("detail").GetString().Should().Be("This account can't open this app.");
        problem.GetProperty("email").GetString().Should().Be(Stranger);
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-02")]
    public async Task SeveralEmails_Return401()
    {
        await using var host = new AccessTestHost();

        var twoHeaders = await host.SendAsync(new HttpRequestMessage(HttpMethod.Get, Accounts), [Admin, Viewer]);
        var oneWithAComma = await host.GetAsync(Accounts, $"{Admin},{Viewer}");

        using var _ = new AssertionScope();
        twoHeaders.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        oneWithAComma.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        RefusalReasons(host).Should().Equal("SeveralEmails", "SeveralEmails");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(WrongSecret)]
    [Trait("AC", "P79-F01-people-and-roles-09")]
    public async Task EveryAddress_WithAnAdminEmailAndNoOrAWrongSecret_Returns401(string? secret)
    {
        await using var host = new AccessTestHost();

        await ShouldRefuseEveryAddressAsync(host, [Admin], secret, HttpStatusCode.Unauthorized, "signInRequired");

        var withNoSecretOrAWrongOne = await ProblemAsync(await host.GetAsync(Accounts, Admin, secret));
        var withNoEmail = await ProblemAsync(await host.GetAsync(Accounts));
        withNoSecretOrAWrongOne.GetProperty("detail").GetString().Should().Be("Sign in to open this app.");
        withNoEmail.GetProperty("detail").GetString().Should().Be("Sign in to open this app.");
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-03")]
    public async Task Health_AndTheWebApp_AnswerWithNoHeaders()
    {
        await using var host = new AccessTestHost(webRootFiles: WebApp);

        using var _ = new AssertionScope();
        foreach (var address in new[] { Health, "/", "/some/client/route", "/index.html", "/assets/index-Ab12Cd34.js" })
        {
            (await host.GetAsync(address, secret: null)).StatusCode.Should().Be(HttpStatusCode.OK, address);
        }
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-03")]
    public async Task OnlyHealthAndTheWebAppFallback_AreOpen()
    {
        await using var host = new AccessTestHost();

        var open = EndpointRequests.EndpointsOf(host.Services)
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/'));

        open.Should().BeEquivalentTo(HealthPattern, WebAppFallbackPattern);
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-04")]
    public async Task RemovingAndAddingAnEmail_TakesEffectOnTheNextRequest()
    {
        await using var host = new AccessTestHost();

        var onTheList = await host.GetAsync(Accounts, Viewer);
        host.AccessFile.Write(TemporaryAccessFile.AdminOnly);
        var removed = await host.GetAsync(Accounts, Viewer);
        host.AccessFile.Write(TemporaryAccessFile.AdminAndViewer);
        var addedAgain = await host.GetAsync(Accounts, Viewer);

        using var _ = new AssertionScope();
        onTheList.StatusCode.Should().Be(HttpStatusCode.OK);
        removed.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        addedAgain.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-05")]
    public async Task AnUnusableFile_Returns503EverywhereExceptHealth_AndRecoversWhenCorrected()
    {
        await using var host = new AccessTestHost(accessFile: null);
        await ShouldRefuseEveryAddressAsync(host, [Admin], TemporaryAccessFile.Secret, HttpStatusCode.ServiceUnavailable, "accessUnavailable");

        using var _ = new AssertionScope();
        foreach (var content in new[] { "{ not json", TemporaryAccessFile.NoAdmin, TemporaryAccessFile.NoSecret })
        {
            host.AccessFile.Write(content);
            (await host.GetAsync(Accounts, Admin)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, content);
            (await host.GetAsync(Health, secret: null)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        host.AccessFile.Write(TemporaryAccessFile.AdminAndViewer);
        (await host.GetAsync(Accounts, Admin)).StatusCode.Should().Be(HttpStatusCode.OK);

        var problems = host.Logs.Entries.Where(entry => entry.Level == LogLevel.Error).Select(entry => entry.Message.Split(' ')[^1]);
        problems.Should().Equal("Missing", "NotValidJson", "NoAdmin", "NoSecret");
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-06")]
    public async Task WithTheCheckOff_EveryoneOpensTheApi_AndTheLogWarnsOnce()
    {
        await using var host = new AccessTestHost(requirePerson: false);

        var noHeaders = await host.GetAsync(Accounts, secret: null);
        var refusedIfOn = await host.GetAsync(Accounts, Stranger, WrongSecret);

        using var _ = new AssertionScope();
        noHeaders.StatusCode.Should().Be(HttpStatusCode.OK);
        refusedIfOn.StatusCode.Should().Be(HttpStatusCode.OK);
        host.LastPerson.Should().Be(new SignedInPerson(null, AccessRole.Admin));
        host.Logs.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("access check is off"));
    }

    [Fact]
    [Trait("AC", "P79-F01-people-and-roles-07")]
    public async Task LogsTracesAndMetrics_HoldNoEmailAndNoSecret()
    {
        using var telemetry = new TelemetryRecorder();
        await using var host = new AccessTestHost(settings: new Dictionary<string, string>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Endpoint"] = "http://localhost:4319"
        });

        await host.GetAsync(Accounts, Admin);
        await host.GetAsync(Accounts, Stranger);
        await host.GetAsync(Accounts, Admin, WrongSecret);
        await host.GetAsync(Accounts, Admin, secret: null);
        await host.GetAsync(Accounts);
        await host.GetAsync(Accounts, $"{Admin},{Viewer}");
        host.AccessFile.Write($$"""{ "doorInSecret": "{{TemporaryAccessFile.Secret}}", "people": [ "{{Admin}}" ] }""");
        await host.GetAsync(Accounts, Admin);
        await Eventually.HoldsAsync(() => telemetry.Refusals >= 6);

        var logged = host.Logs.Entries.Select(entry => $"{entry.Message} {entry.Exception}");
        using var _ = new AssertionScope();
        RefusalReasons(host).Should().Equal("NotOnTheList", "WrongSecret", "NoSecret", "NoEmail", "SeveralEmails", "AccessFileUnusable");
        logged.Concat(telemetry.Values).Should().NotContain(value =>
            value.Contains("@example.com") || value.Contains(TemporaryAccessFile.Secret) || value.Contains(WrongSecret));
    }

    [Fact]
    public async Task ARefusal_ToAClientThatTakesNoJson_KeepsItsStatus()
    {
        await using var host = new AccessTestHost();
        var request = new HttpRequestMessage(HttpMethod.Get, "/swagger");
        request.Headers.Add("Accept", "text/html");

        var response = await host.SendAsync(request, []);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("true", "")]
    [InlineData("true", " ")]
    [InlineData("yes", "access.json")]
    [InlineData("", "access.json")]
    public void WrongSettings_StopTheStart(string requirePerson, string filePath)
    {
        var start = () => new AccessTestHost(settings: new Dictionary<string, string>
        {
            ["Access:RequirePerson"] = requirePerson,
            ["Access:FilePath"] = filePath
        });

        start.Should().Throw<Exception>().Which.Should().Match(ex => ex is OptionsValidationException || ex is InvalidOperationException);
    }

    [Theory]
    [InlineData("""{ "Access": { "RequirePerson": null } }""")]
    [InlineData("""{ "Access": { "RequirePerson": {} } }""")]
    [InlineData("""{ "Access": { "RequirePersn": true, "FilePath": "access.json" } }""")]
    public async Task AMistypedSetting_StopsTheStart_InsteadOfLeavingTheCheckOff(string settings)
    {
        await using var baseFactory = new ApiTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(settings)))));

        var start = () => factory.CreateClient();

        start.Should().Throw<Exception>().WithMessage("*RequirePers*");
    }

    private static async Task ShouldRefuseEveryAddressAsync(
        AccessTestHost host, string[] emails, string? secret, HttpStatusCode status, string code)
    {
        var requests = EndpointRequests.EndpointsOf(host.Services)
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(EndpointRequests.RequestFor)
            .Concat(SwaggerAddresses.Select(address => new HttpRequestMessage(HttpMethod.Get, address)))
            .ToList();
        requests.Should().HaveCountGreaterThan(100);

        var offenders = new List<string>();
        foreach (var request in requests)
        {
            var response = await host.SendAsync(request, emails, secret);
            if (response.StatusCode != status || (await ProblemAsync(response)).GetProperty("code").GetString() != code)
            {
                offenders.Add($"{request.Method} {request.RequestUri} -> {(int)response.StatusCode}");
            }
        }

        offenders.Should().BeEmpty();
    }

    private static Task<JsonElement> ProblemAsync(HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>();

    private static IEnumerable<string> RefusalReasons(AccessTestHost host) =>
        host.Logs.Entries.Where(entry => entry.Message.Contains(" refused with ")).Select(entry => entry.Message.Split(' ')[^1].Trim('"'));

    private sealed class TelemetryRecorder : IDisposable
    {
        private readonly ConcurrentQueue<string> _values = new();
        private readonly ActivityListener _spans;
        private readonly MeterListener _measurements = new();
        private int _refusals;

        public TelemetryRecorder()
        {
            _spans = new ActivityListener
            {
                ShouldListenTo = _ => true,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = Record
            };
            ActivitySource.AddActivityListener(_spans);

            _measurements.InstrumentPublished = (instrument, listener) => listener.EnableMeasurementEvents(instrument);
            _measurements.SetMeasurementEventCallback<double>((_, _, tags, _) => Record(tags));
            _measurements.SetMeasurementEventCallback<long>((_, _, tags, _) => Record(tags));
            _measurements.Start();
        }

        public IEnumerable<string> Values => _values;

        public int Refusals => _refusals;

        public void Dispose()
        {
            _spans.Dispose();
            _measurements.Dispose();
        }

        private void Record(Activity span)
        {
            _values.Enqueue($"{span.DisplayName} {span.StatusDescription}");
            Record(span.TagObjects.ToArray());
            foreach (var spanEvent in span.Events)
            {
                Record(spanEvent.Tags.ToArray());
            }

            if (span.GetTagItem("http.response.status_code") is 401 or 403 or 503)
            {
                Interlocked.Increment(ref _refusals);
            }
        }

        private void Record(ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            foreach (var tag in tags)
            {
                _values.Enqueue($"{tag.Key}={tag.Value}");
            }
        }
    }
}
