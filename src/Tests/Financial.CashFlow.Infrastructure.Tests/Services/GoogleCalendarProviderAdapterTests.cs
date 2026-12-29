using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Infrastructure.Configuration;
using Financial.CashFlow.Infrastructure.Services;
using Financial.Integrations.GoogleCalendar;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Financial.CashFlow.Infrastructure.Tests.Services;

[Trait("Category", "Unit")]
public class GoogleCalendarProviderAdapterTests
{
    private readonly FakeGoogleCalendarOAuthClient _oAuthClient = new();
    private readonly GoogleCalendarSettingsOptions _settings = new()
    {
        ClientId = "client-id",
        ClientSecret = "client-secret",
        RedirectUri = "https://example.test/callback"
    };

    private GoogleCalendarProviderAdapter CreateAdapter() => new(_oAuthClient, Options.Create(_settings));

    [Fact]
    public void BuildAuthorizationUrl_ForwardsConfiguredClientIdRedirectUriAndState()
    {
        var adapter = CreateAdapter();

        adapter.BuildAuthorizationUrl("state-value");

        _oAuthClient.LastClientId.Should().Be("client-id");
        _oAuthClient.LastRedirectUri.Should().Be("https://example.test/callback");
        _oAuthClient.LastState.Should().Be("state-value");
    }

    [Fact]
    public async Task ExchangeCodeForTokenAsync_ForwardsConfiguredClientCredentials()
    {
        var adapter = CreateAdapter();

        await adapter.ExchangeCodeForTokenAsync("auth-code");

        _oAuthClient.LastClientId.Should().Be("client-id");
        _oAuthClient.LastClientSecret.Should().Be("client-secret");
        _oAuthClient.LastRedirectUri.Should().Be("https://example.test/callback");
        _oAuthClient.LastCode.Should().Be("auth-code");
    }

    [Fact]
    public async Task ExchangeCodeForTokenAsync_WithASecretFile_SendsItsTrimmedContentInsteadOfTheSetting()
    {
        using var secretFile = new TemporarySecretFile("secret-from-file\r\n");
        _settings.ClientSecretPath = secretFile.Path;

        await CreateAdapter().ExchangeCodeForTokenAsync("auth-code");

        _oAuthClient.LastClientSecret.Should().Be("secret-from-file");
    }

    [Fact]
    public async Task ExchangeCodeForTokenAsync_WithAnEmptySecretFile_Throws()
    {
        using var secretFile = new TemporarySecretFile(" ");
        _settings.ClientSecretPath = secretFile.Path;
        var adapter = CreateAdapter();

        Func<Task> act = () => adapter.ExchangeCodeForTokenAsync("auth-code");

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*ClientSecretPath*");
    }

    [Fact]
    public async Task AMissingSecretFile_FailsOnlyTheCallsThatNeedTheSecret()
    {
        _settings.ClientSecretPath = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.txt");
        var adapter = CreateAdapter();

        Func<Task> refresh = () => adapter.RefreshAccessTokenAsync("refresh-token");

        await refresh.Should().ThrowAsync<FileNotFoundException>();
        await adapter.RevokeTokenAsync("access-token");
    }

    private sealed class TemporarySecretFile : IDisposable
    {
        public TemporarySecretFile(string content) => File.WriteAllText(Path, content);

        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"client-secret-{Guid.NewGuid():N}.txt");

        public void Dispose() => File.Delete(Path);
    }

    [Fact]
    public async Task RefreshAccessTokenAsync_WhenGoogleRejectsTheRefreshToken_ThrowsApplicationLevelException()
    {
        _oAuthClient.RefreshThrowsRevoked = true;
        var adapter = CreateAdapter();

        Func<Task> act = () => adapter.RefreshAccessTokenAsync("refresh-token");

        await act.Should().ThrowAsync<CalendarTokenRevokedException>();
    }

    [Fact]
    public void BuildAuthorizationUrl_WhenClientIdNotConfigured_Throws()
    {
        _settings.ClientId = null;
        var adapter = CreateAdapter();

        Action act = () => adapter.BuildAuthorizationUrl("state");

        act.Should().Throw<InvalidOperationException>().WithMessage("*ClientId*");
    }

    [Fact]
    public void BuildAuthorizationUrl_WhenClientIdIsAnEmptyString_Throws()
    {
        // appsettings.json ships an empty-string placeholder (not an absent key), which reads back
        // as "" rather than null - this must be treated as "not configured" too.
        _settings.ClientId = "";
        var adapter = CreateAdapter();

        Action act = () => adapter.BuildAuthorizationUrl("state");

        act.Should().Throw<InvalidOperationException>().WithMessage("*ClientId*");
    }

    [Fact]
    public async Task CreateEventAsync_ForwardsTitleDescriptionAndDate_AndReturnsTheNewEventId()
    {
        var adapter = CreateAdapter();

        var eventId = await adapter.CreateEventAsync("access-token", "cal-1", "title", "description", new DateOnly(2026, 9, 10));

        eventId.Should().Be("event-id");
        _oAuthClient.LastCalendarId.Should().Be("cal-1");
        _oAuthClient.LastTitle.Should().Be("title");
        _oAuthClient.LastDescription.Should().Be("description");
        _oAuthClient.LastDate.Should().Be(new DateOnly(2026, 9, 10));
    }

    [Fact]
    public async Task UpdateEventAsync_ForwardsEventIdTitleDescriptionAndDate()
    {
        var adapter = CreateAdapter();

        await adapter.UpdateEventAsync("access-token", "cal-1", "event-1", "title", "description", new DateOnly(2026, 9, 15));

        _oAuthClient.LastEventId.Should().Be("event-1");
        _oAuthClient.LastTitle.Should().Be("title");
        _oAuthClient.LastDate.Should().Be(new DateOnly(2026, 9, 15));
    }

    [Fact]
    public async Task DeleteEventAsync_ForwardsCalendarIdAndEventId()
    {
        var adapter = CreateAdapter();

        await adapter.DeleteEventAsync("access-token", "cal-1", "event-1");

        _oAuthClient.LastCalendarId.Should().Be("cal-1");
        _oAuthClient.LastEventId.Should().Be("event-1");
    }

    [Fact]
    public async Task CreateEventAsync_WhenTheCalendarWasNotFound_ThrowsApplicationLevelException()
    {
        _oAuthClient.EventCallsThrowNotFound = true;
        var adapter = CreateAdapter();

        Func<Task> act = () => adapter.CreateEventAsync("access-token", "cal-1", "title", "description", new DateOnly(2026, 9, 10));

        await act.Should().ThrowAsync<CalendarNotFoundException>();
    }

    [Fact]
    public async Task UpdateEventAsync_WhenTheCalendarWasNotFound_ThrowsApplicationLevelException()
    {
        _oAuthClient.EventCallsThrowNotFound = true;
        var adapter = CreateAdapter();

        Func<Task> act = () => adapter.UpdateEventAsync("access-token", "cal-1", "event-1", "title", "description", new DateOnly(2026, 9, 10));

        await act.Should().ThrowAsync<CalendarNotFoundException>();
    }

    [Fact]
    public async Task DeleteEventAsync_WhenTheCalendarWasNotFound_ThrowsApplicationLevelException()
    {
        _oAuthClient.EventCallsThrowNotFound = true;
        var adapter = CreateAdapter();

        Func<Task> act = () => adapter.DeleteEventAsync("access-token", "cal-1", "event-1");

        await act.Should().ThrowAsync<CalendarNotFoundException>();
    }

    [Fact]
    public async Task FindCalendarByNameAsync_ForwardsTheCalendarNameAndReturnsWhatTheOAuthClientFound()
    {
        _oAuthClient.ExistingCalendarId = "existing-cal-1";
        var adapter = CreateAdapter();

        var found = await adapter.FindCalendarByNameAsync("access-token", "Financial Calendar");

        found.Should().Be("existing-cal-1");
        _oAuthClient.LastFindCalendarByNameCalendarName.Should().Be("Financial Calendar");
    }

    [Fact]
    public async Task FindCalendarByNameAsync_WhenNoneExists_ReturnsNull()
    {
        var adapter = CreateAdapter();

        var found = await adapter.FindCalendarByNameAsync("access-token", "Financial Calendar");

        found.Should().BeNull();
    }

    [Fact]
    public async Task FindEventIdByTitlePrefixAsync_ForwardsCalendarIdAndTitlePrefix_AndReturnsWhatTheOAuthClientFound()
    {
        _oAuthClient.ExistingEventIdForTitlePrefix = "existing-event-1";
        var adapter = CreateAdapter();

        var found = await adapter.FindEventIdByTitlePrefixAsync("access-token", "cal-1", "BaAmex — Due ");

        found.Should().Be("existing-event-1");
        _oAuthClient.LastCalendarId.Should().Be("cal-1");
        _oAuthClient.LastTitlePrefix.Should().Be("BaAmex — Due ");
    }

    [Fact]
    public async Task FindEventIdByTitlePrefixAsync_WhenTheCalendarWasNotFound_ThrowsApplicationLevelException()
    {
        _oAuthClient.EventCallsThrowNotFound = true;
        var adapter = CreateAdapter();

        Func<Task> act = () => adapter.FindEventIdByTitlePrefixAsync("access-token", "cal-1", "BaAmex — Due ");

        await act.Should().ThrowAsync<CalendarNotFoundException>();
    }

    private sealed class FakeGoogleCalendarOAuthClient : IGoogleCalendarOAuthClient
    {
        public bool RefreshThrowsRevoked { get; set; }
        public string? LastClientId { get; private set; }
        public string? LastClientSecret { get; private set; }
        public string? LastRedirectUri { get; private set; }
        public string? LastState { get; private set; }
        public string? LastCode { get; private set; }

        public string BuildAuthorizationUrl(string clientId, string redirectUri, string state)
        {
            LastClientId = clientId;
            LastRedirectUri = redirectUri;
            LastState = state;
            return "https://accounts.google.com/o/oauth2/v2/auth?state=" + state;
        }

        public Task<GoogleOAuthTokenResult> ExchangeCodeForTokenAsync(
            string clientId, string clientSecret, string redirectUri, string code, CancellationToken cancellationToken = default)
        {
            LastClientId = clientId;
            LastClientSecret = clientSecret;
            LastRedirectUri = redirectUri;
            LastCode = code;
            return Task.FromResult(new GoogleOAuthTokenResult("access-token", "refresh-token", TestClock.Default.AddHours(1)));
        }

        public Task<GoogleOAuthTokenResult> RefreshAccessTokenAsync(
            string clientId, string clientSecret, string refreshToken, CancellationToken cancellationToken = default)
        {
            LastClientId = clientId;
            LastClientSecret = clientSecret;
            if (RefreshThrowsRevoked)
            {
                throw new GoogleTokenRevokedException("revoked", new InvalidOperationException());
            }

            return Task.FromResult(new GoogleOAuthTokenResult("refreshed-access-token", null, TestClock.Default.AddHours(1)));
        }

        public Task RevokeTokenAsync(string token, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<string> GetAccountEmailAsync(string accessToken, CancellationToken cancellationToken = default) =>
            Task.FromResult("user@gmail.com");

        public Task<string> CreateCalendarAsync(string accessToken, string calendarName, CancellationToken cancellationToken = default) =>
            Task.FromResult("calendar-id");

        public string? ExistingCalendarId { get; set; }
        public string? LastFindCalendarByNameCalendarName { get; private set; }

        public Task<string?> FindCalendarIdByNameAsync(string accessToken, string calendarName, CancellationToken cancellationToken = default)
        {
            LastFindCalendarByNameCalendarName = calendarName;
            return Task.FromResult(ExistingCalendarId);
        }

        public Task DeleteCalendarAsync(string accessToken, string calendarId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public bool EventCallsThrowNotFound { get; set; }
        public string CreatedEventId { get; set; } = "event-id";
        public string? LastCalendarId { get; private set; }
        public string? LastEventId { get; private set; }
        public string? LastTitle { get; private set; }
        public string? LastDescription { get; private set; }
        public DateOnly? LastDate { get; private set; }

        public string? ExistingEventIdForTitlePrefix { get; set; }
        public string? LastTitlePrefix { get; private set; }

        public Task<string?> FindEventIdByTitlePrefixAsync(
            string accessToken, string calendarId, string titlePrefix, CancellationToken cancellationToken = default)
        {
            LastCalendarId = calendarId;
            LastTitlePrefix = titlePrefix;
            if (EventCallsThrowNotFound)
            {
                throw new GoogleCalendarNotFoundException("not found", new InvalidOperationException());
            }

            return Task.FromResult(ExistingEventIdForTitlePrefix);
        }

        public Task<string> CreateEventAsync(
            string accessToken, string calendarId, string title, string description, DateOnly date, CancellationToken cancellationToken = default)
        {
            LastCalendarId = calendarId;
            LastTitle = title;
            LastDescription = description;
            LastDate = date;
            if (EventCallsThrowNotFound)
            {
                throw new GoogleCalendarNotFoundException("not found", new InvalidOperationException());
            }

            return Task.FromResult(CreatedEventId);
        }

        public Task UpdateEventAsync(
            string accessToken, string calendarId, string eventId, string title, string description, DateOnly date, CancellationToken cancellationToken = default)
        {
            LastCalendarId = calendarId;
            LastEventId = eventId;
            LastTitle = title;
            LastDescription = description;
            LastDate = date;
            if (EventCallsThrowNotFound)
            {
                throw new GoogleCalendarNotFoundException("not found", new InvalidOperationException());
            }

            return Task.CompletedTask;
        }

        public Task DeleteEventAsync(string accessToken, string calendarId, string eventId, CancellationToken cancellationToken = default)
        {
            LastCalendarId = calendarId;
            LastEventId = eventId;
            if (EventCallsThrowNotFound)
            {
                throw new GoogleCalendarNotFoundException("not found", new InvalidOperationException());
            }

            return Task.CompletedTask;
        }
    }
}
