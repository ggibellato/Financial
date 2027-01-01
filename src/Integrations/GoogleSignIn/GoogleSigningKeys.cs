using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Financial.Integrations.GoogleSignIn;

internal sealed class GoogleSigningKeys
{
    public static readonly TimeSpan RefreshAfter = TimeSpan.FromHours(1);
    public static readonly TimeSpan WaitBetweenFetches = TimeSpan.FromSeconds(10);

    private readonly IHttpClientFactory _httpClients;
    private readonly Uri _keysUrl;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GoogleSigningKeys> _logger;
    private readonly SemaphoreSlim _fetching = new(1, 1);

    private volatile FetchedKeys _fetched = new([], KeysFrom: null, LastFetch: null, LastFetchFailed: false);

    public GoogleSigningKeys(
        IHttpClientFactory httpClients,
        IOptions<GoogleSignInOptions> options,
        TimeProvider timeProvider,
        ILogger<GoogleSigningKeys> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _httpClients = httpClients ?? throw new ArgumentNullException(nameof(httpClients));
        _keysUrl = options.Value.KeysUrl;
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<KeyLookup> FindAsync(string keyId)
    {
        var fetched = _fetched;
        if (!ShouldFetch(fetched, keyId))
        {
            return fetched.Find(keyId);
        }

        var waitForAnotherFetch = fetched.Find(keyId).Key is null ? Timeout.InfiniteTimeSpan : TimeSpan.Zero;
        if (!await _fetching.WaitAsync(waitForAnotherFetch).ConfigureAwait(false))
        {
            return fetched.Find(keyId);
        }

        try
        {
            if (ShouldFetch(_fetched, keyId))
            {
                _fetched = await FetchAsync().ConfigureAwait(false);
            }

            return _fetched.Find(keyId);
        }
        finally
        {
            _fetching.Release();
        }
    }

    private bool ShouldFetch(FetchedKeys fetched, string keyId)
    {
        var now = _timeProvider.GetUtcNow();
        var isFreshEnough = fetched.Find(keyId).Key is not null && now - fetched.KeysFrom < RefreshAfter;
        return !isFreshEnough && !(now - fetched.LastFetch < WaitBetweenFetches);
    }

    private async Task<FetchedKeys> FetchAsync()
    {
        try
        {
            using var client = _httpClients.CreateClient(GoogleSignInServiceCollectionExtensions.KeysHttpClientName);
            var keys = new JsonWebKeySet(await client.GetStringAsync(_keysUrl).ConfigureAwait(false)).GetSigningKeys();
            if (keys.Count == 0)
            {
                throw new InvalidDataException("Google answered with no keys.");
            }

            var now = _timeProvider.GetUtcNow();
            return new FetchedKeys([.. keys], KeysFrom: now, LastFetch: now, LastFetchFailed: false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Google's public keys could not be read, so the last ones stay in use: {ErrorType}", ex.GetType().Name);
            return _fetched with { LastFetch = _timeProvider.GetUtcNow(), LastFetchFailed = true };
        }
    }

    private sealed record FetchedKeys(
        IReadOnlyList<SecurityKey> Keys, DateTimeOffset? KeysFrom, DateTimeOffset? LastFetch, bool LastFetchFailed)
    {
        public KeyLookup Find(string keyId) => new(Keys.FirstOrDefault(key => key.KeyId == keyId), LastFetchFailed);
    }
}

internal readonly record struct KeyLookup(SecurityKey? Key, bool LastFetchFailed);
