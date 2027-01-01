using Financial.Api.Middleware;
using Financial.Integrations.GoogleSignIn;
using Financial.Shared.Abstractions.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Financial.Api.Access;

internal sealed class AccessMiddleware
{
    public const string SecretHeader = "X-Door-In-Secret";
    public const string ProofHeader = "X-Google-Id-Token";
    public const string AddressHeader = "X-Door-In-Address";

    private const string ThisComputersAddress = "local";
    private const string ProblemEmailKey = "email";
    private const string SignInRequiredProblemCode = "signInRequired";
    private const string AccessDeniedProblemCode = "accessDenied";
    private const string AccessUnavailableProblemCode = "accessUnavailable";

    private static readonly Refusal AccessFileUnusable = new(
        RefusalReason.AccessFileUnusable,
        StatusCodes.Status503ServiceUnavailable,
        AccessUnavailableProblemCode,
        "The app can't check who may open it. Look at the app's log.");

    private static readonly Refusal GoogleKeysUnavailable = new(
        RefusalReason.GoogleKeysUnavailable,
        StatusCodes.Status503ServiceUnavailable,
        AccessUnavailableProblemCode,
        "The app can't check your Google sign-in right now. Try again in a minute.");

    private readonly RequestDelegate _next;
    private readonly AccessFileReader _accessFile;
    private readonly IGoogleProofChecker _googleProof;
    private readonly RequestSavePermission _savePermission;
    private readonly ILogger<AccessMiddleware> _logger;
    private readonly bool _requirePerson;

    public AccessMiddleware(
        RequestDelegate next,
        AccessFileReader accessFile,
        IGoogleProofChecker googleProof,
        RequestSavePermission savePermission,
        IOptions<AccessOptions> options,
        ILogger<AccessMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _accessFile = accessFile ?? throw new ArgumentNullException(nameof(accessFile));
        _googleProof = googleProof ?? throw new ArgumentNullException(nameof(googleProof));
        _savePermission = savePermission ?? throw new ArgumentNullException(nameof(savePermission));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _requirePerson = options.Value.RequirePerson is not false;

        if (!_requirePerson)
        {
            _logger.LogWarning("The access check is off (Access:RequirePerson): anyone who can reach the port can read and change the data");
        }
    }

    public async Task InvokeAsync(HttpContext context)
    {
        _savePermission.SetForThisRequest(!_requirePerson);
        if (!_requirePerson)
        {
            SignedInPerson.AnyoneWhileTheCheckIsOff.KeepOn(context);
        }
        else if (context.GetEndpoint() is { } endpoint && !IsOpenToAnyone(endpoint))
        {
            var (person, refusal) = await IdentifyAsync(context.Request.Headers);
            if (person is null)
            {
                await RefuseAsync(context, refusal!);
                return;
            }

            if (person.ReadOnlyReason is { } readOnlyReason && !OnlyReads(context.Request.Method, endpoint))
            {
                await RefuseAsync(context, RefusalOfSave(readOnlyReason));
                return;
            }

            person.KeepOn(context);
            _savePermission.SetForThisRequest(person.CanSave);
        }

        await _next(context);
    }

    private static bool IsOpenToAnyone(Endpoint endpoint) => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

    private static bool OnlyReads(string method, Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<SavesAttribute>() is { } mark
            ? !mark.Saves
            : HttpMethods.IsGet(method) || HttpMethods.IsHead(method);

    private async Task<(SignedInPerson? Person, Refusal? Refusal)> IdentifyAsync(IHeaderDictionary headers)
    {
        if (_accessFile.Current() is not { } file)
        {
            return (null, AccessFileUnusable);
        }

        var proofs = headers[ProofHeader];
        if ((RefusalOfSecret(headers[SecretHeader], file) ?? RefusalOfProofHeader(proofs)) is { } refusal)
        {
            return (null, refusal);
        }

        var answer = await _googleProof.CheckAsync(proofs.ToString());
        if (!answer.IsGood)
        {
            return (null, RefusalOfProof(answer.Problem.Value));
        }

        return file.Find(answer.Email) is { } person
            ? (person with { IsSavingTurnedOff = file.IsPublicAddressReadOnly && !CameThroughThisComputer(headers[AddressHeader]) }, null)
            : (null, NotOnTheList(answer.Email));
    }

    private static bool CameThroughThisComputer(StringValues addresses) => addresses.Count == 1 && addresses.ToString() == ThisComputersAddress;

    private static Refusal? RefusalOfSecret(StringValues secrets, AccessFile file)
    {
        if (StringValues.IsNullOrEmpty(secrets))
        {
            return SignInRequired(RefusalReason.NoSecret);
        }

        return secrets.Count == 1 && file.HasSecret(secrets.ToString()) ? null : SignInRequired(RefusalReason.WrongSecret);
    }

    private static Refusal? RefusalOfProofHeader(StringValues proofs)
    {
        if (string.IsNullOrWhiteSpace(proofs.ToString()))
        {
            return SignInRequired(RefusalReason.NoProof);
        }

        return proofs.Count == 1 ? null : SignInRequired(RefusalReason.SeveralProofs);
    }

    private static Refusal RefusalOfProof(GoogleProofProblem problem) => problem switch
    {
        GoogleProofProblem.KeysUnavailable => GoogleKeysUnavailable,
        GoogleProofProblem.Expired => SignInRequired(RefusalReason.ExpiredProof),
        GoogleProofProblem.MadeForAnotherClient => SignInRequired(RefusalReason.ProofForAnotherClient),
        _ => SignInRequired(RefusalReason.InvalidProof)
    };

    private static Refusal SignInRequired(RefusalReason reason) =>
        new(reason, StatusCodes.Status401Unauthorized, SignInRequiredProblemCode, "Sign in to open this app.");

    private static Refusal NotOnTheList(string email) =>
        new(RefusalReason.NotOnTheList, StatusCodes.Status403Forbidden, AccessDeniedProblemCode, "This account can't open this app.", email.Trim());

    private static Refusal RefusalOfSave(string readOnlyReason) => readOnlyReason == SignedInPerson.PublicReadOnlyReason
        ? new(RefusalReason.PublicReadOnly, StatusCodes.Status403Forbidden, readOnlyReason, "Saving from the public address is turned off. Nothing was saved.")
        : new(RefusalReason.ReadOnlyAccess, StatusCodes.Status403Forbidden, readOnlyReason, "This account can only read. Nothing was saved.");

    private async Task RefuseAsync(HttpContext context, Refusal refusal)
    {
        _logger.LogWarning(
            "Request {RequestMethod} {RequestRoute} refused with {StatusCode}: {RefusalReason}",
            LogValue.SingleLine(context.Request.Method),
            DomainExceptionMappingMiddleware.RoutePatternOf(context),
            refusal.StatusCode,
            refusal.Reason);

        var extensions = new Dictionary<string, object?> { [DomainExceptionMappingMiddleware.ProblemCodeKey] = refusal.Code };
        if (refusal.Email is not null)
        {
            extensions[ProblemEmailKey] = refusal.Email;
        }

        await DomainExceptionMappingMiddleware.WriteProblemAsync(context, refusal.StatusCode, refusal.Detail, extensions);
    }

    private enum RefusalReason
    {
        AccessFileUnusable,
        NoSecret,
        WrongSecret,
        NoProof,
        SeveralProofs,
        InvalidProof,
        ExpiredProof,
        ProofForAnotherClient,
        GoogleKeysUnavailable,
        NotOnTheList,
        ReadOnlyAccess,
        PublicReadOnly
    }

    private sealed record Refusal(RefusalReason Reason, int StatusCode, string Code, string Detail, string? Email = null);
}
