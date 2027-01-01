using System.Net;
using System.Text;
using Financial.Integrations.GoogleSignIn;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Financial.GoogleIntegrations.Tests;

[Trait("Category", "Unit")]
public sealed class GoogleProofCheckerTests : IDisposable
{
    private const string Email = "admin@example.com";

    private readonly GoogleSignInDouble _google = new();
    private readonly GoogleSignInDouble _newGoogleKey = new("google-key-2");
    private readonly FakeTimeProvider _clock = TestClock.At();
    private readonly RecordingLoggerProvider _logs = new();

    private Func<HttpResponseMessage>? _keysAnswer;

    public void Dispose()
    {
        _google.Dispose();
        _newGoogleKey.Dispose();
    }

    [Theory]
    [InlineData("https://accounts.google.com", true)]
    [InlineData("accounts.google.com", "true")]
    public async Task AGoodProof_GivesItsEmail(string issuer, object emailVerified)
    {
        var answer = await CreateChecker().CheckAsync(_google.ProofFor(Email, issuer: issuer, emailVerified: emailVerified));

        answer.Email.Should().Be(Email);
        answer.Problem.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-proof")]
    [InlineData("a.b.c")]
    [InlineData("e30.e30.e30")]
    public async Task TextThatIsNoProof_IsInvalid(string proof) =>
        await ShouldBeRefusedAsync(proof, GoogleProofProblem.Invalid);

    [Fact]
    public async Task AProofSignedWithAnotherKey_UnderTheNameOfGooglesKey_IsInvalid()
    {
        using var forger = new GoogleSignInDouble();

        await ShouldBeRefusedAsync(forger.ProofFor(Email), GoogleProofProblem.Invalid);
    }

    [Fact]
    public async Task AProofWithAChangedEmail_IsInvalid()
    {
        var signed = _google.ProofFor("viewer@example.com").Split('.');
        var changed = _google.ProofFor(Email).Split('.');

        await ShouldBeRefusedAsync($"{signed[0]}.{changed[1]}.{signed[2]}", GoogleProofProblem.Invalid);
    }

    [Fact]
    public async Task AProofWithoutASignature_IsInvalid()
    {
        var unsigned = _google.ProofFor(Email, algorithm: "none");

        await ShouldBeRefusedAsync(unsigned, GoogleProofProblem.Invalid);
        await ShouldBeRefusedAsync(unsigned[..(unsigned.LastIndexOf('.') + 1)], GoogleProofProblem.Invalid);
    }

    [Theory]
    [InlineData("HS256")]
    [InlineData("PS256")]
    public async Task AProofThatNamesAnotherAlgorithm_IsInvalid(string algorithm) =>
        await ShouldBeRefusedAsync(_google.ProofFor(Email, algorithm: algorithm), GoogleProofProblem.Invalid);

    [Fact]
    public async Task AProofFromAnotherIssuer_IsInvalid() =>
        await ShouldBeRefusedAsync(_google.ProofFor(Email, issuer: "https://accounts.example.com"), GoogleProofProblem.Invalid);

    [Fact]
    public async Task AProofMadeForAnotherClient_IsRefused() =>
        await ShouldBeRefusedAsync(_google.ProofFor(Email, audience: "other.apps.googleusercontent.com"), GoogleProofProblem.MadeForAnotherClient);

    [Theory]
    [InlineData(false)]
    [InlineData("false")]
    [InlineData("")]
    public async Task AnEmailGoogleDidNotVerify_IsInvalid(object emailVerified) =>
        await ShouldBeRefusedAsync(_google.ProofFor(Email, emailVerified: emailVerified), GoogleProofProblem.Invalid);

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task AProofWithNoEmail_IsInvalid(string? email) =>
        await ShouldBeRefusedAsync(_google.ProofFor(email), GoogleProofProblem.Invalid);

    [Fact]
    public async Task AProofWithNoEnd_IsRefused()
    {
        var header = new { alg = "RS256", kid = "google-key-1" };
        var claims = new { iss = "accounts.google.com", aud = GoogleSignInDouble.ClientId, email = Email, email_verified = true };

        (await CreateChecker().CheckAsync(_google.Sign(header, claims))).IsGood.Should().BeFalse();
    }

    public static TheoryData<object, object> OddlyShapedProofs => new()
    {
        { new { alg = "RS256", kid = 1 }, GoodClaims },
        { new { alg = 256, kid = "google-key-1" }, GoodClaims },
        { new { alg = "RS256", kid = "google-key-1" }, new { iss = 1, aud = new { a = 1 }, exp = "soon", email = Email, email_verified = true } },
        { new { alg = "RS256", kid = "google-key-1" }, new[] { "no", "object" } }
    };

    private static object GoodClaims => new
    {
        iss = "accounts.google.com",
        aud = GoogleSignInDouble.ClientId,
        exp = TestClock.Default.AddHours(1).ToUnixTimeSeconds(),
        email = Email,
        email_verified = true
    };

    [Theory]
    [MemberData(nameof(OddlyShapedProofs))]
    public async Task AnOddlyShapedProof_IsRefusedWithoutAnError(object header, object claims) =>
        (await CreateChecker().CheckAsync(_google.Sign(header, claims))).IsGood.Should().BeFalse();

    [Fact]
    public async Task AProof_EndsAfterItsHour_PlusOneMinuteForTheClocks()
    {
        var checker = CreateChecker();
        var proof = _google.ProofFor(Email);

        _clock.Advance(TimeSpan.FromMinutes(61) - TimeSpan.FromSeconds(1));
        var lastSecond = await checker.CheckAsync(proof);
        _clock.Advance(TimeSpan.FromSeconds(1));
        var ended = await checker.CheckAsync(proof);

        lastSecond.Email.Should().Be(Email);
        ended.Problem.Should().Be(GoogleProofProblem.Expired);
    }

    [Fact]
    public async Task TheKeys_AreReadOnceAnHour()
    {
        var checker = CreateChecker();

        await checker.CheckAsync(_google.ProofFor(Email));
        _clock.Advance(TimeSpan.FromMinutes(59));
        await checker.CheckAsync(_google.ProofFor(Email));
        var readsInTheFirstHour = _google.KeyReads;
        _clock.Advance(TimeSpan.FromMinutes(1));
        await checker.CheckAsync(_google.ProofFor(Email));

        readsInTheFirstHour.Should().Be(1);
        _google.KeyReads.Should().Be(2);
    }

    [Fact]
    public async Task ANewGoogleKey_IsReadWhenAProofNamesIt_AtMostEveryTenSeconds()
    {
        var checker = CreateChecker();
        await checker.CheckAsync(_google.ProofFor(Email));
        _keysAnswer = () => Json(GoogleSignInDouble.KeysJsonOf(_google, _newGoogleKey));

        var tooSoon = await checker.CheckAsync(_newGoogleKey.ProofFor(Email));
        _clock.Advance(TimeSpan.FromSeconds(10));
        var later = await checker.CheckAsync(_newGoogleKey.ProofFor(Email));

        using var _ = new AssertionScope();
        tooSoon.Problem.Should().Be(GoogleProofProblem.Invalid);
        later.Email.Should().Be(Email);
        _google.KeyReads.Should().Be(2);
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task WithoutAnyKeys_NobodyGetsIn_UntilTheyCanBeRead(string failure, string loggedType)
    {
        _keysAnswer = () => Failed(failure);
        var checker = CreateChecker();

        var atFirst = await checker.CheckAsync(_google.ProofFor(Email));
        _keysAnswer = null;
        var tooSoon = await checker.CheckAsync(_google.ProofFor(Email));
        _clock.Advance(TimeSpan.FromSeconds(10));
        var recovered = await checker.CheckAsync(_google.ProofFor(Email));

        using var _ = new AssertionScope();
        atFirst.Problem.Should().Be(GoogleProofProblem.KeysUnavailable);
        tooSoon.Problem.Should().Be(GoogleProofProblem.KeysUnavailable);
        recovered.Email.Should().Be(Email);
        _logs.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Warning && entry.Message.EndsWith(loggedType));
    }

    public static TheoryData<string, string> FailedAnswers => new()
    {
        { "refused", nameof(HttpRequestException) },
        { "unreachable", nameof(HttpRequestException) },
        { "timeout", nameof(TaskCanceledException) },
        { "no keys", nameof(InvalidDataException) },
        { "not json", "ArgumentException" }
    };

    [Fact]
    public async Task WhenTheKeysCanNotBeReadAgain_TheLastOnesStayInUse()
    {
        var checker = CreateChecker();
        await checker.CheckAsync(_google.ProofFor(Email));
        _keysAnswer = () => Failed("unreachable");
        _clock.Advance(TimeSpan.FromHours(5));

        var knownKey = await checker.CheckAsync(_google.ProofFor(Email, madeAt: _clock.GetUtcNow()));
        var unknownKey = await checker.CheckAsync(_newGoogleKey.ProofFor(Email, madeAt: _clock.GetUtcNow()));

        using var _ = new AssertionScope();
        knownKey.Email.Should().Be(Email);
        unknownKey.Problem.Should().Be(GoogleProofProblem.KeysUnavailable);
        _google.KeyReads.Should().Be(2);
    }

    [Fact]
    public async Task ManyRequestsAtOnce_ReadTheKeysOnce()
    {
        var checker = CreateChecker();
        var proof = _google.ProofFor(Email);

        var answers = await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => Task.Run(() => checker.CheckAsync(proof))));

        answers.Should().OnlyContain(answer => answer.Email == Email);
        _google.KeyReads.Should().Be(1);
    }

    private async Task ShouldBeRefusedAsync(string proof, GoogleProofProblem problem)
    {
        var answer = await CreateChecker().CheckAsync(proof);

        answer.Email.Should().BeNull();
        answer.Problem.Should().Be(problem);
    }

    private IGoogleProofChecker CreateChecker()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(_logs));
        services.AddSingleton<TimeProvider>(_clock);
        services.Configure<GoogleSignInOptions>(options => options.ClientId = GoogleSignInDouble.ClientId);
        services.AddGoogleProofChecker();
        services.AddHttpClient(GoogleSignInServiceCollectionExtensions.KeysHttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _google.KeysHandler(() => _keysAnswer?.Invoke() ?? Json(_google.KeysJson)));
        return services.BuildServiceProvider().GetRequiredService<IGoogleProofChecker>();
    }

    private static HttpResponseMessage Failed(string failure) => failure switch
    {
        "refused" => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
        "unreachable" => throw new HttpRequestException("unreachable"),
        "timeout" => throw new TaskCanceledException("timeout"),
        "no keys" => Json("""{ "keys": [] }"""),
        _ => Json("<html>")
    };

    private static HttpResponseMessage Json(string content) =>
        new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };
}
