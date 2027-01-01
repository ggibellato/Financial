using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Financial.Integrations.GoogleSignIn;

internal sealed class GoogleProofChecker : IGoogleProofChecker
{
    public static readonly TimeSpan AllowedClockDifference = TimeSpan.FromMinutes(1);

    private const string EmailClaim = "email";
    private const string EmailVerifiedClaim = "email_verified";

    private static readonly string[] Issuers = ["https://accounts.google.com", "accounts.google.com"];
    private static readonly JsonWebTokenHandler Handler = new();

    private readonly GoogleSigningKeys _keys;
    private readonly string _clientId;
    private readonly TimeProvider _timeProvider;

    public GoogleProofChecker(GoogleSigningKeys keys, IOptions<GoogleSignInOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        _clientId = options.Value.ClientId;
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<GoogleProofAnswer> CheckAsync(string proof)
    {
        if (KeyIdOf(proof) is not { Length: > 0 } keyId)
        {
            return GoogleProofAnswer.Refused(GoogleProofProblem.Invalid);
        }

        var lookup = await _keys.FindAsync(keyId).ConfigureAwait(false);
        if (lookup.Key is not { } key)
        {
            return GoogleProofAnswer.Refused(lookup.LastFetchFailed ? GoogleProofProblem.KeysUnavailable : GoogleProofProblem.Invalid);
        }

        var result = await Handler.ValidateTokenAsync(proof, RulesWith(key)).ConfigureAwait(false);
        if (!result.IsValid)
        {
            return GoogleProofAnswer.Refused(ProblemOf(result.Exception));
        }

        return VerifiedEmailOf((JsonWebToken)result.SecurityToken) is { } email
            ? GoogleProofAnswer.Of(email)
            : GoogleProofAnswer.Refused(GoogleProofProblem.Invalid);
    }

    private static string? KeyIdOf(string proof)
    {
        try
        {
            return Handler.ReadJsonWebToken(proof).Kid;
        }
        catch (Exception ex) when (ex is ArgumentException or SecurityTokenException)
        {
            return null;
        }
    }

    private TokenValidationParameters RulesWith(SecurityKey key) => new()
    {
        IssuerSigningKey = key,
        ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
        ValidIssuers = Issuers,
        ValidAudience = _clientId,
        LifetimeValidator = (notBefore, expires, _, _) => IsInItsTime(notBefore, expires)
    };

    private bool IsInItsTime(DateTime? notBefore, DateTime? expires)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        return expires > now - AllowedClockDifference && !(notBefore > now + AllowedClockDifference);
    }

    private static GoogleProofProblem ProblemOf(Exception problem) => problem switch
    {
        SecurityTokenInvalidLifetimeException => GoogleProofProblem.Expired,
        SecurityTokenInvalidAudienceException => GoogleProofProblem.MadeForAnotherClient,
        _ => GoogleProofProblem.Invalid
    };

    private static string? VerifiedEmailOf(JsonWebToken proof) =>
        proof.TryGetClaim(EmailVerifiedClaim, out var verified)
        && bool.TryParse(verified.Value, out var isVerified) && isVerified
        && proof.TryGetClaim(EmailClaim, out var email) && !string.IsNullOrWhiteSpace(email.Value)
            ? email.Value
            : null;
}
