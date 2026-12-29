using System.Diagnostics.CodeAnalysis;
using Financial.Api.Middleware;
using Financial.Shared.Abstractions.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Financial.Api.Access;

internal sealed class AccessMiddleware
{
    public const string SecretHeader = "X-Door-In-Secret";
    public const string EmailHeader = "X-Forwarded-Email";

    private const char EmailSeparator = ',';
    private const string ProblemEmailKey = "email";

    private static readonly Refusal AccessFileUnusable = new(
        "AccessFileUnusable",
        StatusCodes.Status503ServiceUnavailable,
        "accessUnavailable",
        "The app can't check who may open it. Look at the app's log.");

    private readonly RequestDelegate _next;
    private readonly AccessFileReader _accessFile;
    private readonly ILogger<AccessMiddleware> _logger;
    private readonly bool _requirePerson;

    public AccessMiddleware(RequestDelegate next, AccessFileReader accessFile, IOptions<AccessOptions> options, ILogger<AccessMiddleware> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _accessFile = accessFile ?? throw new ArgumentNullException(nameof(accessFile));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _requirePerson = options.Value.RequirePerson is not false;

        if (!_requirePerson)
        {
            _logger.LogWarning("The access check is off (Access:RequirePerson): anyone who can reach the port can read and change the data");
        }
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!_requirePerson)
        {
            SignedInPerson.AnyoneWhileTheCheckIsOff.KeepOn(context);
        }
        else if (!IsOpenToAnyone(context.GetEndpoint()))
        {
            if (!TryIdentify(context.Request.Headers, out var person, out var refusal))
            {
                await RefuseAsync(context, refusal);
                return;
            }

            person.KeepOn(context);
        }

        await _next(context);
    }

    private static bool IsOpenToAnyone(Endpoint? endpoint) =>
        endpoint is null || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

    private bool TryIdentify(
        IHeaderDictionary headers,
        [NotNullWhen(true)] out SignedInPerson? person,
        [NotNullWhen(false)] out Refusal? refusal)
    {
        person = null;
        if (_accessFile.Current() is not { } file)
        {
            refusal = AccessFileUnusable;
            return false;
        }

        var emails = headers[EmailHeader];
        refusal = RefusalOfSecret(headers[SecretHeader], file) ?? RefusalOfEmails(emails);
        if (refusal is not null)
        {
            return false;
        }

        person = file.Find(emails.ToString());
        refusal = person is null ? NotOnTheList(emails.ToString()) : null;
        return person is not null;
    }

    private static Refusal? RefusalOfSecret(StringValues secrets, AccessFile file)
    {
        if (StringValues.IsNullOrEmpty(secrets))
        {
            return SignInRequired("NoSecret");
        }

        return secrets.Count == 1 && file.HasSecret(secrets.ToString()) ? null : SignInRequired("WrongSecret");
    }

    private static Refusal? RefusalOfEmails(StringValues emails)
    {
        if (string.IsNullOrWhiteSpace(emails.ToString()))
        {
            return SignInRequired("NoEmail");
        }

        return emails.Count == 1 && !emails.ToString().Contains(EmailSeparator) ? null : SignInRequired("SeveralEmails");
    }

    private static Refusal SignInRequired(string reason) =>
        new(reason, StatusCodes.Status401Unauthorized, "signInRequired", "Sign in to open this app.");

    private static Refusal NotOnTheList(string email) =>
        new("NotOnTheList", StatusCodes.Status403Forbidden, "accessDenied", "This account can't open this app.", email.Trim());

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

    private sealed record Refusal(string Reason, int StatusCode, string Code, string Detail, string? Email = null);
}
