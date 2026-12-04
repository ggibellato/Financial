using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Financial.Integrations.Observability;

internal sealed partial class SensitiveDataRedactor
{
    internal const string RedactedValue = "[REDACTED]";
    internal const string InvalidJsonValue = "[REDACTED: invalid JSON]";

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

    public string RedactJson(string json)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return InvalidJsonValue;
        }

        return RedactNode(root)?.ToJsonString() ?? "null";
    }

    private JsonNode? RedactNode(JsonNode? node) => node switch
    {
        JsonObject obj => RedactObject(obj),
        JsonArray array => RedactArray(array),
        JsonValue value when IsSensitiveValue(value) => JsonValue.Create(RedactedValue),
        _ => node
    };

    private JsonObject RedactObject(JsonObject obj)
    {
        foreach (var name in obj.Select(property => property.Key).ToList())
        {
            obj[name] = IsSensitiveName(name)
                ? JsonValue.Create(RedactedValue)
                : RedactNode(obj[name]?.DeepClone());
        }

        return obj;
    }

    private JsonArray RedactArray(JsonArray array)
    {
        for (var index = 0; index < array.Count; index++)
        {
            array[index] = RedactNode(array[index]?.DeepClone());
        }

        return array;
    }

    private bool IsSensitiveName(string name)
    {
        var normalized = NormalizeName(name);
        return SensitiveExactNames.Contains(normalized)
            || _additionalNames.Contains(normalized)
            || SensitiveNameSuffixes.Any(normalized.EndsWith);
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
