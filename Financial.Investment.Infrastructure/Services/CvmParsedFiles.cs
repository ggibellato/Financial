using System.Collections.Concurrent;
using Financial.Integrations.WebPageParser;

namespace Financial.Investment.Infrastructure.Services;

internal sealed class CvmParsedFiles<T>
{
    private readonly ConcurrentDictionary<ParsedKey, T> _parsed = new();
    private readonly ConcurrentDictionary<(string FileName, DateTime Version), bool> _unreadable = new();

    public T Read(CvmCachedFile file, string cnpj, Func<string, T> read)
    {
        var key = new ParsedKey(file.FileName, file.Version, cnpj);
        if (_parsed.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var value = read(file.LocalPath!);
        foreach (var older in _parsed.Keys.Where(parsed => parsed.FileName == key.FileName && parsed.Cnpj == cnpj))
        {
            _parsed.TryRemove(older, out _);
        }

        return _parsed.GetOrAdd(key, value);
    }

    public bool TryMarkUnreadable(CvmCachedFile file) => _unreadable.TryAdd((file.FileName, file.Version), true);

    private sealed record ParsedKey(string FileName, DateTime Version, string Cnpj);
}
