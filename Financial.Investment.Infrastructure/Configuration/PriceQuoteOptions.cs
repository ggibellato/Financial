using System.Globalization;
using Financial.Integrations.WebPageParser;

namespace Financial.Investment.Infrastructure.Configuration;

public sealed class PriceQuoteOptions
{
    public const string CacheDurationKey = "Investment:PriceQuotes:CacheDuration";
    public const string ProviderFailureCooldownKey = "Investment:PriceQuotes:ProviderFailureCooldown";
    public const string CvmCacheDirectoryKey = "Investment:PriceQuotes:Cvm:CacheDirectory";
    public const string CvmDownloadTimeoutKey = "Investment:PriceQuotes:Cvm:DownloadTimeout";
    public const string CvmRevalidateAfterKey = "Investment:PriceQuotes:Cvm:RevalidateAfter";
    public const string CvmKeepMonthsKey = "Investment:PriceQuotes:Cvm:KeepMonths";

    public static readonly TimeSpan DefaultCacheDuration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan DefaultProviderFailureCooldown = TimeSpan.FromMinutes(30);
    public const string DefaultCvmCacheDirectory = "data/cvm-cache";
    public static readonly TimeSpan DefaultCvmDownloadTimeout = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan DefaultCvmRevalidateAfter = TimeSpan.FromHours(12);
    public const int DefaultCvmKeepMonths = 3;
    public const int MinimumCvmKeepMonths = 2;

    public TimeSpan CacheDuration { get; set; } = DefaultCacheDuration;
    public TimeSpan ProviderFailureCooldown { get; set; } = DefaultProviderFailureCooldown;
    public string CvmCacheDirectory { get; set; } = DefaultCvmCacheDirectory;
    public TimeSpan CvmDownloadTimeout { get; set; } = DefaultCvmDownloadTimeout;
    public TimeSpan CvmRevalidateAfter { get; set; } = DefaultCvmRevalidateAfter;
    public int CvmKeepMonths { get; set; } = DefaultCvmKeepMonths;

    public CvmMonthFileStoreSettings CvmStoreSettings() =>
        new(ResolveRelativeToBaseDirectory(CvmCacheDirectory), CvmRevalidateAfter, ProviderFailureCooldown, CvmKeepMonths);

    public void Load(Func<string, string?> readValue)
    {
        ArgumentNullException.ThrowIfNull(readValue);

        CacheDuration = ReadDuration(readValue, CacheDurationKey, DefaultCacheDuration);
        ProviderFailureCooldown = ReadDuration(readValue, ProviderFailureCooldownKey, DefaultProviderFailureCooldown);
        var cacheDirectory = readValue(CvmCacheDirectoryKey);
        CvmCacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory) ? DefaultCvmCacheDirectory : cacheDirectory;
        CvmDownloadTimeout = ReadDuration(readValue, CvmDownloadTimeoutKey, DefaultCvmDownloadTimeout);
        CvmRevalidateAfter = ReadDuration(readValue, CvmRevalidateAfterKey, DefaultCvmRevalidateAfter);
        CvmKeepMonths = ReadMonthCount(readValue, CvmKeepMonthsKey, DefaultCvmKeepMonths);
    }

    private static string ResolveRelativeToBaseDirectory(string path) =>
        Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));

    private static int ReadMonthCount(Func<string, string?> readValue, string key, int defaultValue)
    {
        var value = readValue(key);
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var months) || months < MinimumCvmKeepMonths)
        {
            throw new InvalidOperationException($"Configuration value '{key}' must be a whole number of months, {MinimumCvmKeepMonths} or more.");
        }

        return months;
    }

    private static TimeSpan ReadDuration(Func<string, string?> readValue, string key, TimeSpan defaultValue)
    {
        var value = readValue(key);
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        if (!TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var duration) || duration < TimeSpan.Zero)
        {
            throw new InvalidOperationException($"Configuration value '{key}' must be a non-negative duration such as 00:05:00.");
        }

        return duration;
    }
}
