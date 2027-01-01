using System.Net;
using Financial.Api.Access;
using Financial.Api.Tests.Access;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Options;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public sealed class GoogleProofAcceptanceTests : IDisposable
{
    private const string Accounts = "/api/v1/financial/accounts";
    private const string Health = "/api/v1/financial/health";
    private const string EmailHeaderOfTheSignIn = "X-Forwarded-Email";
    private const string Admin = TemporaryAccessFile.AdminEmail;

    private readonly GoogleSignInDouble _forger = new();

    public void Dispose() => _forger.Dispose();

    [Theory]
    [InlineData("none", "NoProof")]
    [InlineData("text", "InvalidProof")]
    [InlineData("forged", "InvalidProof")]
    [InlineData("expired", "ExpiredProof")]
    [InlineData("another client", "ProofForAnotherClient")]
    public async Task WithoutAGoodProof_EveryAddressIsRefused_AndHealthStillAnswers(string kind, string reason)
    {
        await using var host = new AccessTestHost();
        string[] proofs = kind switch
        {
            "none" => [],
            "text" => [Admin],
            "forged" => [_forger.ProofFor(Admin)],
            "expired" => [host.Google.ProofFor(Admin, madeAt: TestClock.Default.AddHours(-2))],
            _ => [host.Google.ProofFor(Admin, audience: "other.apps.googleusercontent.com")]
        };

        await AccessRefusals.ShouldRefuseEveryAddressAsync(host, proofs, HttpStatusCode.Unauthorized, "signInRequired");

        using var _ = new AssertionScope();
        AccessRefusals.LoggedReasons(host).Distinct().Should().Equal(reason);
        (await host.SendProofsAsync(Get(Health), proofs, secret: null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheEmailOfTheSignIn_IsNeverBelieved()
    {
        await using var host = new AccessTestHost();

        var emailAlone = await host.SendProofsAsync(WithEmail(Admin), []);
        var emailOfSomeoneElse = await host.SendProofsAsync(WithEmail(Admin), [host.Google.ProofFor(TemporaryAccessFile.ViewerEmail)]);

        using var _ = new AssertionScope();
        emailAlone.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        emailOfSomeoneElse.StatusCode.Should().Be(HttpStatusCode.OK);
        host.LastPerson.Should().Be(new SignedInPerson(TemporaryAccessFile.ViewerEmail, AccessRole.Viewer));
    }

    [Fact]
    public async Task WithoutGooglesKeys_NobodyGetsIn_AndHealthStillAnswers()
    {
        await using var host = new AccessTestHost(googleKeys: new FakeHttpMessageHandler(_ => throw new HttpRequestException("unreachable")));

        var response = await host.GetAsync(Accounts, Admin);
        var problem = await AccessRefusals.ReadJsonAsync(response);

        using var _ = new AssertionScope();
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        problem.GetProperty("code").GetString().Should().Be("accessUnavailable");
        problem.GetProperty("detail").GetString().Should().Be("The app can't check your Google sign-in right now. Try again in a minute.");
        AccessRefusals.LoggedReasons(host).Should().Equal("GoogleKeysUnavailable");
        (await host.GetAsync(Health, secret: null)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void WithoutTheGoogleClient_TheAppDoesNotStart(string clientId)
    {
        var start = () => new AccessTestHost(settings: new Dictionary<string, string> { ["GoogleSignIn:ClientId"] = clientId });

        start.Should().Throw<OptionsValidationException>().WithMessage("*GoogleSignIn:ClientId*");
    }

    private static HttpRequestMessage Get(string address) => new(HttpMethod.Get, address);

    private static HttpRequestMessage WithEmail(string email)
    {
        var request = Get(Accounts);
        request.Headers.Add(EmailHeaderOfTheSignIn, email);
        return request;
    }
}
