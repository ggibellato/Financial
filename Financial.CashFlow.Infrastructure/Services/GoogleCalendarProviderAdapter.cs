using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Infrastructure.Configuration;
using Financial.Integrations.GoogleCalendar;
using Microsoft.Extensions.Options;

namespace Financial.CashFlow.Infrastructure.Services;

/// <summary>
/// The first (and currently only) <see cref="ICalendarProvider"/> implementation - this is the
/// one place "the calendar provider is Google" becomes concrete. Translates the generic contract
/// into calls against <c>Integrations/GoogleCalendar</c>'s <see cref="IGoogleCalendarOAuthClient"/>,
/// injecting the configured client id/secret/redirect URI and the fixed scope, and mapping the
/// Integrations-level <see cref="GoogleTokenRevokedException"/> into the Application-level
/// <see cref="CalendarTokenRevokedException"/> so Application never references the vendor SDK's
/// exception type.
/// </summary>
public sealed class GoogleCalendarProviderAdapter : ICalendarProvider
{
    /// <summary>The narrowest set Google accepts for the calls this adapter makes:
    /// calendarlist.readonly is needed only by <see cref="IGoogleCalendarOAuthClient.FindCalendarIdByNameAsync"/>,
    /// which app.created does not allow, and userinfo.email only by
    /// <see cref="IGoogleCalendarOAuthClient.GetAccountEmailAsync"/>.</summary>
    private const string RequestedScopes =
        "https://www.googleapis.com/auth/calendar.app.created " +
        "https://www.googleapis.com/auth/calendar.calendarlist.readonly " +
        "https://www.googleapis.com/auth/userinfo.email";

    private readonly IGoogleCalendarOAuthClient _oAuthClient;
    private readonly GoogleCalendarSettingsOptions _settings;

    public GoogleCalendarProviderAdapter(IGoogleCalendarOAuthClient oAuthClient, IOptions<GoogleCalendarSettingsOptions> settings)
    {
        _oAuthClient = oAuthClient ?? throw new ArgumentNullException(nameof(oAuthClient));
        _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
    }

    public string BuildAuthorizationUrl(string state) =>
        _oAuthClient.BuildAuthorizationUrl(RequireClientId(), RequireRedirectUri(), RequestedScopes, state);

    public async Task<CalendarTokenResult> ExchangeCodeForTokenAsync(string code, CancellationToken cancellationToken = default)
    {
        var result = await TranslatingRevocation(() =>
            _oAuthClient.ExchangeCodeForTokenAsync(RequireClientId(), RequireClientSecret(), RequireRedirectUri(), code, cancellationToken))
            .ConfigureAwait(false);
        return ToResult(result);
    }

    public async Task<CalendarTokenResult> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var result = await TranslatingRevocation(() =>
            _oAuthClient.RefreshAccessTokenAsync(RequireClientId(), RequireClientSecret(), refreshToken, cancellationToken))
            .ConfigureAwait(false);
        return ToResult(result);
    }

    public Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default) =>
        _oAuthClient.RevokeTokenAsync(token, cancellationToken);

    public Task<string> GetAccountEmailAsync(string accessToken, CancellationToken cancellationToken = default) =>
        _oAuthClient.GetAccountEmailAsync(accessToken, cancellationToken);

    public Task<string> CreateCalendarAsync(string accessToken, string calendarName, CancellationToken cancellationToken = default) =>
        _oAuthClient.CreateCalendarAsync(accessToken, calendarName, cancellationToken);

    public Task<string?> FindCalendarByNameAsync(string accessToken, string calendarName, CancellationToken cancellationToken = default) =>
        _oAuthClient.FindCalendarIdByNameAsync(accessToken, calendarName, cancellationToken);

    public Task DeleteCalendarAsync(string accessToken, string calendarId, CancellationToken cancellationToken = default) =>
        _oAuthClient.DeleteCalendarAsync(accessToken, calendarId, cancellationToken);

    public Task<string?> FindEventIdByTitlePrefixAsync(
        string accessToken, string calendarId, string titlePrefix, CancellationToken cancellationToken = default) =>
        TranslatingNotFound(() => _oAuthClient.FindEventIdByTitlePrefixAsync(accessToken, calendarId, titlePrefix, cancellationToken));

    public Task<string> CreateEventAsync(
        string accessToken, string calendarId, string title, string description, DateOnly date, CancellationToken cancellationToken = default) =>
        TranslatingNotFound(() => _oAuthClient.CreateEventAsync(accessToken, calendarId, title, description, date, cancellationToken));

    public Task UpdateEventAsync(
        string accessToken, string calendarId, string eventId, string title, string description, DateOnly date, CancellationToken cancellationToken = default) =>
        TranslatingNotFound(() => _oAuthClient.UpdateEventAsync(accessToken, calendarId, eventId, title, description, date, cancellationToken));

    public Task DeleteEventAsync(string accessToken, string calendarId, string eventId, CancellationToken cancellationToken = default) =>
        TranslatingNotFound(() => _oAuthClient.DeleteEventAsync(accessToken, calendarId, eventId, cancellationToken));

    private static async Task<GoogleOAuthTokenResult> TranslatingRevocation(Func<Task<GoogleOAuthTokenResult>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (GoogleTokenRevokedException ex)
        {
            throw new CalendarTokenRevokedException(ex.Message);
        }
    }

    private static async Task<T> TranslatingNotFound<T>(Func<Task<T>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (GoogleCalendarNotFoundException ex)
        {
            throw new CalendarNotFoundException(ex.Message);
        }
    }

    private static async Task TranslatingNotFound(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (GoogleCalendarNotFoundException ex)
        {
            throw new CalendarNotFoundException(ex.Message);
        }
    }

    private static CalendarTokenResult ToResult(GoogleOAuthTokenResult result) =>
        new(result.AccessToken, result.RefreshToken, result.AccessTokenExpiresAtUtc);

    private string RequireClientId() => Require(_settings.ClientId, nameof(GoogleCalendarSettingsOptions.ClientId));

    private string RequireClientSecret() => Require(_settings.ClientSecret, nameof(GoogleCalendarSettingsOptions.ClientSecret));

    private string RequireRedirectUri() => Require(_settings.RedirectUri, nameof(GoogleCalendarSettingsOptions.RedirectUri));

    private static string Require(string? value, string settingName) =>
        string.IsNullOrWhiteSpace(value) ? throw MissingConfig(settingName) : value;

    private static InvalidOperationException MissingConfig(string settingName) =>
        new($"CashFlow:GoogleCalendar:{settingName} is not configured.");
}
