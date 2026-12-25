using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Financial.Integrations.Observability;

internal sealed partial class SensitiveDataRedactor
{
    private const string RedactedValue = "[REDACTED]";
    private const string InvalidJsonValue = "[REDACTED: invalid JSON]";
    private const string NullJson = "null";

    private const int OpaqueTokenMinLength = 32;
    private const int CardNumberMinDigits = 13;
    private const int CardNumberMaxDigits = 19;

    private static readonly string[] SensitiveNameSuffixes =
    [
        "password", "passwd", "passphrase", "secret", "token", "apikey", "privatekey", "authorization",
        "cookie", "credential", "credentials", "cardnumber", "accountnumber", "iban", "sortcode"
    ];

    private static readonly HashSet<string> SensitiveExactNames =
        new(["key", "pin", "cvv", "cvc", "cpf", "ssn", "pwd"], StringComparer.Ordinal);

    private readonly HashSet<string> _additionalNames;

    public SensitiveDataRedactor(IEnumerable<string> additionalRedactedFields)
    {
        ArgumentNullException.ThrowIfNull(additionalRedactedFields);
        _additionalNames = additionalRedactedFields.Select(NormalizeName).ToHashSet(StringComparer.Ordinal);
    }

    public string RedactJson(string json) => RedactJson(System.Text.Encoding.UTF8.GetBytes(json));

    public string RedactJson(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            return RedactNode(JsonNode.Parse(utf8Json))?.ToJsonString() ?? NullJson;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return InvalidJsonValue;
        }
    }

    private JsonNode? RedactNode(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                RedactObject(obj);
                return obj;
            case JsonArray array:
                RedactArray(array);
                return array;
            case JsonValue value when IsSensitiveValue(value):
                return JsonValue.Create(RedactedValue);
            default:
                return node;
        }
    }

    private void RedactObject(JsonObject obj)
    {
        foreach (var name in obj.Select(property => property.Key).ToArray())
        {
            if (IsSensitiveName(name))
            {
                obj[name] = RedactedValue;
                continue;
            }

            ReplaceIfRedacted(obj[name], redacted => obj[name] = redacted);
        }
    }

    private void RedactArray(JsonArray array)
    {
        for (var index = 0; index < array.Count; index++)
        {
            var position = index;
            ReplaceIfRedacted(array[position], redacted => array[position] = redacted);
        }
    }

    private void ReplaceIfRedacted(JsonNode? child, Action<JsonNode?> replace)
    {
        var redacted = RedactNode(child);
        if (!ReferenceEquals(redacted, child))
        {
            replace(redacted);
        }
    }

    private bool IsSensitiveName(string name)
    {
        var normalized = NormalizeName(name);
        if (SensitiveExactNames.Contains(normalized) || _additionalNames.Contains(normalized))
        {
            return true;
        }

        foreach (var suffix in SensitiveNameSuffixes)
        {
            if (normalized.EndsWith(suffix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeName(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static bool IsSensitiveValue(JsonValue value) => value.GetValueKind() switch
    {
        JsonValueKind.String => IsSensitiveText(value.GetValue<string>()),
        JsonValueKind.Number => IsCardNumber(value.ToJsonString()),
        _ => false
    };

    private static bool IsSensitiveText(string text)
    {
        var trimmed = text.Trim();
        return JwtPattern().IsMatch(trimmed)
            || AuthorizationSchemePattern().IsMatch(trimmed)
            || IsOpaqueToken(trimmed)
            || IsCardNumber(trimmed);
    }

    private static bool IsOpaqueToken(string text) =>
        text.Length >= OpaqueTokenMinLength
        && OpaqueTokenPattern().IsMatch(text)
        && text.Any(char.IsLetter)
        && text.Any(char.IsDigit)
        && !Guid.TryParse(text, out _);

    private static bool IsCardNumber(string text)
    {
        if (!CardNumberPattern().IsMatch(text))
        {
            return false;
        }

        var digits = text.Where(char.IsDigit).Select(digit => digit - '0').ToArray();
        return digits.Length is >= CardNumberMinDigits and <= CardNumberMaxDigits && PassesLuhnCheck(digits);
    }

    private static bool PassesLuhnCheck(int[] digits)
    {
        var sum = 0;
        for (var position = 0; position < digits.Length; position++)
        {
            var digit = digits[digits.Length - 1 - position];
            if (position % 2 == 1)
            {
                digit = digit * 2 > 9 ? digit * 2 - 9 : digit * 2;
            }

            sum += digit;
        }

        return sum % 10 == 0;
    }

    [GeneratedRegex(@"^eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*$")]
    private static partial Regex JwtPattern();

    [GeneratedRegex(@"^(Bearer|Basic)\s+\S+", RegexOptions.IgnoreCase)]
    private static partial Regex AuthorizationSchemePattern();

    [GeneratedRegex(@"^[A-Za-z0-9+/=_.\-]+$")]
    private static partial Regex OpaqueTokenPattern();

    [GeneratedRegex(@"^\d[\d -]*\d$")]
    private static partial Regex CardNumberPattern();
}
