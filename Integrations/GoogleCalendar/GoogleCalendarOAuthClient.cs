using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Financial.Integrations.GoogleCore;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;

namespace Financial.Integrations.GoogleCalendar;

internal sealed class GoogleCalendarOAuthClient : IGoogleCalendarOAuthClient
{
    private const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";
    private const string UserInfoEndpoint = "https://www.googleapis.com/oauth2/v2/userinfo";

    /// <summary>The narrowest set Google accepts for the calls below: calendarlist.readonly is needed
    /// only by <see cref="FindCalendarIdByNameAsync"/>, which app.created does not allow, and
    /// userinfo.email only by <see cref="GetAccountEmailAsync"/>.</summary>
    private static readonly string[] RequestedScopes =
    [
        CalendarService.Scope.CalendarAppCreated,
        CalendarService.Scope.CalendarCalendarlistReadonly,
        "https://www.googleapis.com/auth/userinfo.email"
    ];

    private readonly HttpClient _httpClient;
    private readonly Google.Apis.Http.IHttpClientFactory? _sdkHttpClientFactory;

    public GoogleCalendarOAuthClient(HttpClient httpClient)
        : this(httpClient, sdkHttpClientFactory: null)
    {
    }

    internal GoogleCalendarOAuthClient(HttpClient httpClient, Google.Apis.Http.IHttpClientFactory? sdkHttpClientFactory)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _sdkHttpClientFactory = sdkHttpClientFactory;
    }

    public string BuildAuthorizationUrl(string clientId, string redirectUri, string state)
    {
        var query = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = string.Join(' ', RequestedScopes),
            ["state"] = state,
            ["access_type"] = "offline",
            ["prompt"] = "consent"
        };

        var queryString = string.Join('&', query.Select(kvp => $"{kvp.Key}={Uri.EscapeDataString(kvp.Value)}"));
        return $"{AuthorizationEndpoint}?{queryString}";
    }

    public async Task<GoogleOAuthTokenResult> ExchangeCodeForTokenAsync(
        string clientId, string clientSecret, string redirectUri, string code, CancellationToken cancellationToken = default)
    {
        using var flow = CreateFlow(clientId, clientSecret);
        try
        {
            var tokenResponse = await flow.ExchangeCodeForTokenAsync(
                userId: "financial-user",
                code: code,
                redirectUri: redirectUri,
                taskCancellationToken: cancellationToken).ConfigureAwait(false);
            return ToResult(tokenResponse);
        }
        catch (TokenResponseException ex) when (IsInvalidGrant(ex))
        {
            throw new GoogleTokenRevokedException("Google rejected the authorization code.", ex);
        }
    }

    public async Task<GoogleOAuthTokenResult> RefreshAccessTokenAsync(
        string clientId, string clientSecret, string refreshToken, CancellationToken cancellationToken = default)
    {
        using var flow = CreateFlow(clientId, clientSecret);
        try
        {
            var tokenResponse = await flow.RefreshTokenAsync(
                userId: "financial-user",
                refreshToken: refreshToken,
                taskCancellationToken: cancellationToken).ConfigureAwait(false);
            return ToResult(tokenResponse);
        }
        catch (TokenResponseException ex) when (IsInvalidGrant(ex))
        {
            throw new GoogleTokenRevokedException("The stored refresh token was rejected by Google.", ex);
        }
    }

    public async Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token });
        using var response = await _httpClient.PostAsync(RevokeEndpoint, content, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public async Task<string> GetAccountEmailAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UserInfoEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var userInfo = await response.Content.ReadFromJsonAsync<GoogleUserInfoResponse>(cancellationToken).ConfigureAwait(false);
        return userInfo?.Email ?? throw new InvalidOperationException("Google's userinfo response did not include an email address.");
    }

    public async Task<string> CreateCalendarAsync(string accessToken, string calendarName, CancellationToken cancellationToken = default)
    {
        using var service = CreateCalendarService(accessToken);
        var created = await GoogleRetryPolicy.ExecuteWithRetryAsync(
            () => service.Calendars.Insert(new Calendar { Summary = calendarName }).ExecuteAsync(cancellationToken)).ConfigureAwait(false);
        return created.Id;
    }

    public async Task<string?> FindCalendarIdByNameAsync(string accessToken, string calendarName, CancellationToken cancellationToken = default)
    {
        using var service = CreateCalendarService(accessToken);
        string? pageToken = null;
        do
        {
            var request = service.CalendarList.List();
            request.PageToken = pageToken;
            var page = await GoogleRetryPolicy.ExecuteWithRetryAsync(
                () => request.ExecuteAsync(cancellationToken)).ConfigureAwait(false);

            foreach (var item in page.Items ?? [])
            {
                if (string.Equals(item.Summary, calendarName, StringComparison.Ordinal)
                    && await CanOpenCalendarAsync(service, item.Id, cancellationToken).ConfigureAwait(false))
                {
                    return item.Id;
                }
            }

            pageToken = page.NextPageToken;
        } while (pageToken is not null);

        return null;
    }

    private static async Task<bool> CanOpenCalendarAsync(CalendarService service, string calendarId, CancellationToken cancellationToken)
    {
        try
        {
            await GoogleRetryPolicy.ExecuteWithRetryAsync(
                () => service.Calendars.Get(calendarId).ExecuteAsync(cancellationToken)).ConfigureAwait(false);
            return true;
        }
        catch (GoogleApiException ex) when (IsNotFound(ex) || ex.HttpStatusCode == HttpStatusCode.Forbidden)
        {
            return false;
        }
    }

    public async Task DeleteCalendarAsync(string accessToken, string calendarId, CancellationToken cancellationToken = default)
    {
        using var service = CreateCalendarService(accessToken);
        await GoogleRetryPolicy.ExecuteWithRetryAsync(
            () => service.Calendars.Delete(calendarId).ExecuteAsync(cancellationToken)).ConfigureAwait(false);
    }

    public Task<string?> FindEventIdByTitlePrefixAsync(
        string accessToken, string calendarId, string titlePrefix, CancellationToken cancellationToken = default) =>
        ExecuteInCalendarAsync(accessToken, calendarId, async service =>
        {
            string? pageToken = null;
            do
            {
                var request = service.Events.List(calendarId);
                request.Q = titlePrefix;
                request.PageToken = pageToken;
                var page = await GoogleRetryPolicy.ExecuteWithRetryAsync(
                    () => request.ExecuteAsync(cancellationToken)).ConfigureAwait(false);

                var match = page.Items?.FirstOrDefault(item =>
                    item.Summary is not null && item.Summary.StartsWith(titlePrefix, StringComparison.Ordinal));
                if (match is not null)
                {
                    return match.Id;
                }

                pageToken = page.NextPageToken;
            } while (pageToken is not null);

            return null;
        });

    public Task<string> CreateEventAsync(
        string accessToken, string calendarId, string title, string description, DateOnly date, CancellationToken cancellationToken = default) =>
        ExecuteInCalendarAsync(accessToken, calendarId, async service =>
        {
            var calendarEvent = BuildEvent(title, description, date, TimeZoneInfo.Local);
            var created = await GoogleRetryPolicy.ExecuteWithRetryAsync(
                () => service.Events.Insert(calendarEvent, calendarId).ExecuteAsync(cancellationToken)).ConfigureAwait(false);
            return created.Id;
        });

    public Task UpdateEventAsync(
        string accessToken, string calendarId, string eventId, string title, string description, DateOnly date, CancellationToken cancellationToken = default) =>
        ExecuteInCalendarAsync(accessToken, calendarId, service =>
        {
            var calendarEvent = BuildEvent(title, description, date, TimeZoneInfo.Local);
            return GoogleRetryPolicy.ExecuteWithRetryAsync(
                () => service.Events.Update(calendarEvent, calendarId, eventId).ExecuteAsync(cancellationToken));
        });

    public Task DeleteEventAsync(string accessToken, string calendarId, string eventId, CancellationToken cancellationToken = default) =>
        ExecuteInCalendarAsync(accessToken, calendarId, service =>
            GoogleRetryPolicy.ExecuteWithRetryAsync(
                () => service.Events.Delete(calendarId, eventId).ExecuteAsync(cancellationToken)));

    private static readonly TimeSpan EventStartLocal = TimeSpan.FromHours(10);
    private static readonly TimeSpan EventDuration = TimeSpan.FromHours(1);
    private static readonly int[] ReminderMinutesBeforeStart = [1440, 60];

    internal static Event BuildEvent(string title, string description, DateOnly date, TimeZoneInfo timeZone)
    {
        var localStart = date.ToDateTime(TimeOnly.MinValue) + EventStartLocal;
        var start = new DateTimeOffset(localStart, timeZone.GetUtcOffset(localStart));
        return new Event
        {
            Summary = title,
            Description = description,
            Start = new EventDateTime { DateTimeDateTimeOffset = start },
            End = new EventDateTime { DateTimeDateTimeOffset = start + EventDuration },
            Reminders = new Event.RemindersData
            {
                UseDefault = false,
                Overrides = ReminderMinutesBeforeStart
                    .Select(minutes => new EventReminder { Method = "popup", Minutes = minutes })
                    .ToList()
            }
        };
    }

    /// <summary>Opens the calendar service for the call, translating a not-found API response into
    /// <see cref="GoogleCalendarNotFoundException"/> - the shape every event operation below needs.</summary>
    private async Task<T> ExecuteInCalendarAsync<T>(string accessToken, string calendarId, Func<CalendarService, Task<T>> action)
    {
        using var service = CreateCalendarService(accessToken);
        try
        {
            return await action(service).ConfigureAwait(false);
        }
        catch (GoogleApiException ex) when (IsNotFound(ex))
        {
            throw new GoogleCalendarNotFoundException($"Calendar '{calendarId}' was not found.", ex);
        }
    }

    private async Task ExecuteInCalendarAsync(string accessToken, string calendarId, Func<CalendarService, Task> action) =>
        await ExecuteInCalendarAsync(accessToken, calendarId, async service =>
        {
            await action(service).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);

    private static bool IsNotFound(GoogleApiException ex) => ex.HttpStatusCode == HttpStatusCode.NotFound;

    private GoogleAuthorizationCodeFlow CreateFlow(string clientId, string clientSecret)
    {
        var initializer = new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = new ClientSecrets { ClientId = clientId, ClientSecret = clientSecret },
            Scopes = RequestedScopes
        };
        if (_sdkHttpClientFactory is not null)
        {
            initializer.HttpClientFactory = _sdkHttpClientFactory;
        }

        return new GoogleAuthorizationCodeFlow(initializer);
    }

    private CalendarService CreateCalendarService(string accessToken)
    {
        var initializer = GoogleCredentialFactory.CreateInitializer(GoogleCredential.FromAccessToken(accessToken));
        if (_sdkHttpClientFactory is not null)
        {
            initializer.HttpClientFactory = _sdkHttpClientFactory;
        }

        return new CalendarService(initializer);
    }

    private static GoogleOAuthTokenResult ToResult(TokenResponse tokenResponse) => new(
        tokenResponse.AccessToken,
        tokenResponse.RefreshToken,
        tokenResponse.IssuedUtc.AddSeconds(tokenResponse.ExpiresInSeconds ?? 0));

    private static bool IsInvalidGrant(TokenResponseException ex) =>
        string.Equals(ex.Error?.Error, "invalid_grant", StringComparison.OrdinalIgnoreCase);

    private sealed class GoogleUserInfoResponse
    {
        [JsonPropertyName("email")]
        public string? Email { get; set; }
    }
}
