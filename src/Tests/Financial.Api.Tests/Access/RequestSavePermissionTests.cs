using Financial.Api.Access;
using Financial.Integrations.GoogleSignIn;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Financial.Api.Tests.Access;

[Trait("Category", "Integration")]
public sealed class RequestSavePermissionTests : IDisposable
{
    private const string Admin = TemporaryAccessFile.AdminEmail;
    private const string Viewer = TemporaryAccessFile.ViewerEmail;

    private static readonly Endpoint Read = new(null, new EndpointMetadataCollection(), "read");
    private static readonly Endpoint Health = new(null, new EndpointMetadataCollection(new AllowAnonymousAttribute()), "health");

    private readonly TemporaryAccessFile _accessFile = new();
    private readonly RequestSavePermission _sut = new();

    public void Dispose() => _accessFile.Dispose();

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-04")]
    public async Task CanSave_FollowsTheRequest()
    {
        (await CanSaveDuringAsync(Read, Admin)).Should().BeTrue();
        (await CanSaveDuringAsync(Read, Viewer)).Should().BeFalse();
        (await CanSaveDuringAsync(Health, email: null)).Should().BeFalse();
        (await CanSaveDuringAsync(endpoint: null, email: null)).Should().BeFalse();
        (await CanSaveDuringAsync(Read, email: null, requirePerson: false)).Should().BeTrue();
        _sut.CanSave.Should().BeTrue("work that no request started may save");
    }

    [Theory]
    [InlineData(Admin, Viewer, true)]
    [InlineData(Viewer, Admin, false)]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-08")]
    public async Task CanSave_StaysTheSame_ForWorkThatEndsAfterTheRequest(string startedBy, string nextRequestBy, bool canSave)
    {
        var requestsAreOver = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<bool>? work = null;
        await SendAsync(Read, startedBy, requirePerson: true, () => work = Task.Run(async () =>
        {
            await requestsAreOver.Task;
            return _sut.CanSave;
        }));

        await SendAsync(Read, nextRequestBy, requirePerson: true, () => { });
        requestsAreOver.SetResult();

        (await work!).Should().Be(canSave);
    }

    private async Task<bool> CanSaveDuringAsync(Endpoint? endpoint, string? email, bool requirePerson = true)
    {
        bool? canSave = null;
        await SendAsync(endpoint, email, requirePerson, () => canSave = _sut.CanSave);
        return canSave!.Value;
    }

    private Task SendAsync(Endpoint? endpoint, string? email, bool requirePerson, Action onRequest)
    {
        var options = Options.Create(new AccessOptions { RequirePerson = requirePerson, FilePath = _accessFile.Path });
        var middleware = new AccessMiddleware(
            _ =>
            {
                onRequest();
                return Task.CompletedTask;
            },
            new AccessFileReader(options, NullLogger<AccessFileReader>.Instance),
            new TrustingProofChecker(),
            _sut,
            options,
            NullLogger<AccessMiddleware>.Instance);

        var context = new DefaultHttpContext();
        context.SetEndpoint(endpoint);
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers[AccessMiddleware.SecretHeader] = TemporaryAccessFile.Secret;
        context.Request.Headers[AccessMiddleware.ProofHeader] = email;
        return middleware.InvokeAsync(context);
    }

    private sealed class TrustingProofChecker : IGoogleProofChecker
    {
        public Task<GoogleProofAnswer> CheckAsync(string proof) => Task.FromResult(GoogleProofAnswer.Of(proof));
    }
}
