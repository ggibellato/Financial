using Financial.Api.Access;
using Financial.Integrations.Frankfurter;
using Financial.Integrations.GoogleSignIn;
using Financial.TestUtilities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Financial.Api.Tests.Access;

internal sealed class AccessTestHost : IAsyncDisposable
{
    private readonly ApiTestFactory _baseFactory;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly PersonRecorder _people = new();
    private readonly GoogleSignInDouble _google = new();

    public AccessTestHost(
        string? accessFile = TemporaryAccessFile.AdminAndViewer,
        bool requirePerson = true,
        IReadOnlyDictionary<string, string>? webRootFiles = null,
        IReadOnlyDictionary<string, string>? settings = null,
        FakeCalendarProvider? calendar = null,
        HttpMessageHandler? exchangeRates = null,
        HttpMessageHandler? googleKeys = null)
    {
        AccessFile = new TemporaryAccessFile(accessFile);
        var marketData = new FixedMarketData();
        _baseFactory = new ApiTestFactory(
            calendarProviderOverride: calendar ?? new FakeCalendarProvider(),
            useRealExchangeRates: exchangeRates is not null,
            webRootFiles: webRootFiles,
            assetPriceServiceOverride: marketData,
            dividendServiceOverride: marketData);
        _factory = _baseFactory.WithWebHostBuilder(builder =>
        {
            if (requirePerson)
            {
                builder.UseSetting("Access:RequirePerson", "true");
                builder.UseSetting("Access:FilePath", AccessFile.Path);
                builder.UseSetting("GoogleSignIn:ClientId", GoogleSignInDouble.ClientId);
            }

            foreach (var (key, value) in settings ?? new Dictionary<string, string>())
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ILoggerProvider>(Logs).AddSingleton<IStartupFilter>(_people);
                services.AddHttpClient(GoogleSignInServiceCollectionExtensions.KeysHttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => googleKeys ?? _google.KeysHandler());
                if (exchangeRates is not null)
                {
                    services.AddHttpClient(nameof(FrankfurterExchangeRateProvider)).ConfigurePrimaryHttpMessageHandler(() => exchangeRates);
                }
            });
        });
        _client = _factory.CreateClient();
    }

    public TemporaryAccessFile AccessFile { get; }

    public RecordingLoggerProvider Logs { get; } = new();

    public IServiceProvider Services => _factory.Services;

    public GoogleSignInDouble Google => _google;

    public SignedInPerson? LastPerson => _people.Last;

    public DataFiles ReadDataFiles() => _baseFactory.ReadDataFiles();

    public Task<HttpResponseMessage> GetAsync(string path, string? email = null, string? secret = TemporaryAccessFile.Secret) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Get, path), email is null ? [] : [email], secret);

    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string[] emails, string? secret = TemporaryAccessFile.Secret) =>
        SendProofsAsync(request, [.. emails.Select(email => _google.ProofFor(email))], secret);

    public async Task<HttpResponseMessage> SendProofsAsync(
        HttpRequestMessage request, string[] proofs, string? secret = TemporaryAccessFile.Secret)
    {
        using (request)
        {
            if (proofs.Length > 0)
            {
                request.Headers.Add(AccessMiddleware.ProofHeader, proofs);
            }

            if (secret is not null)
            {
                request.Headers.Add(AccessMiddleware.SecretHeader, secret);
            }

            return await _client.SendAsync(request);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _baseFactory.DisposeAsync();
        AccessFile.Dispose();
        _google.Dispose();
    }

    private sealed class PersonRecorder : IStartupFilter
    {
        public SignedInPerson? Last { get; private set; }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, following) =>
            {
                await following();
                Last = context.Features.Get<SignedInPerson>();
            });
            next(app);
        };
    }
}
