using System.Text.Json;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.ValueObjects;
using Financial.Investment.Infrastructure.DTOs;
using Financial.Investment.Infrastructure.Interfaces;

namespace Financial.Investment.Infrastructure.Services;

/// <summary>
/// Fallback finance service for tickers Google Finance doesn't track (e.g. B3 fractional-lot
/// tickers like BBAS3F). Uses Yahoo Finance's unauthenticated chart JSON endpoint.
/// </summary>
public sealed class YahooFinanceService : IFinanceService
{
    private const string BaseAddress = "https://query1.finance.yahoo.com/";

    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/128.0.0.0 Safari/537.36";

    private static readonly IReadOnlyDictionary<string, string> ExchangeSuffixes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["BVMF"] = "SA",
            ["NASDAQ"] = string.Empty,
            ["NYSE"] = string.Empty,
            ["LON"] = "L",
        };

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;

    public YahooFinanceService(HttpClient httpClient, TimeProvider timeProvider)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _httpClient.BaseAddress = new Uri(BaseAddress);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    public AssetValueSnapshot GetAssetValue(AssetValueRequestDTO request)
    {
        if (string.IsNullOrWhiteSpace(request.Ticker))
        {
            throw new ArgumentException("Ticker is required.", nameof(request));
        }

        if (!string.IsNullOrWhiteSpace(request.Exchange))
        {
            return FetchSnapshot(StockSymbol(request.Exchange, request.Ticker), request.Ticker);
        }

        if (!string.IsNullOrWhiteSpace(request.Currency))
        {
            return FetchSnapshot($"{request.Ticker}-{request.Currency}", request.Ticker);
        }

        throw new ArgumentException("Either Exchange or Currency must be provided.", nameof(request));
    }

    private static string StockSymbol(string exchange, string ticker)
    {
        if (!ExchangeSuffixes.TryGetValue(exchange, out var suffix))
        {
            throw new InvalidOperationException($"Exchange '{exchange}' is not supported by the Yahoo Finance fallback.");
        }

        return suffix.Length == 0 ? ticker : $"{ticker}.{suffix}";
    }

    private AssetValueSnapshot FetchSnapshot(string symbol, string ticker)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, $"v8/finance/chart/{symbol}");

        HttpResponseMessage httpResponse;
        try
        {
            httpResponse = _httpClient.Send(httpRequest);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException($"Yahoo Finance request failed for ticker '{ticker}'.", ex);
        }

        using (httpResponse)
        {
            if (!httpResponse.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Yahoo Finance returned {(int)httpResponse.StatusCode} for ticker '{ticker}'.");
            }

            YahooChartResponse? response;
            try
            {
                using var stream = httpResponse.Content.ReadAsStream();
                response = JsonSerializer.Deserialize<YahooChartResponse>(stream, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Yahoo Finance returned an unreadable response for ticker '{ticker}'.", ex);
            }

            var meta = response?.Chart?.Result?.FirstOrDefault()?.Meta;
            if (meta?.RegularMarketPrice is not decimal price)
            {
                throw new InvalidOperationException($"Yahoo Finance response did not include a price for ticker '{ticker}'.");
            }

            var name = string.IsNullOrWhiteSpace(meta.ShortName) ? ticker : meta.ShortName.Trim();
            var quotedAt = meta.RegularMarketTime is long unixSeconds
                ? DateTimeOffset.FromUnixTimeSeconds(unixSeconds)
                : (DateTimeOffset?)null;
            var publishedOn = quotedAt is { } published ? DateOnly.FromDateTime(published.UtcDateTime) : (DateOnly?)null;

            return new AssetValueSnapshot(
                ticker, name, price, quotedAt ?? _timeProvider.GetUtcNow(), PriceSource.Yahoo, PublishedOn: publishedOn);
        }
    }

    private sealed class YahooChartResponse
    {
        public YahooChart? Chart { get; set; }
    }

    private sealed class YahooChart
    {
        public List<YahooChartResult>? Result { get; set; }
    }

    private sealed class YahooChartResult
    {
        public YahooChartMeta? Meta { get; set; }
    }

    private sealed class YahooChartMeta
    {
        public decimal? RegularMarketPrice { get; set; }

        public long? RegularMarketTime { get; set; }

        public string? ShortName { get; set; }
    }
}
