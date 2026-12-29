using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Financial.Api.Access;

internal enum AccessFileProblem
{
    Missing,
    Unreadable,
    NotValidJson,
    UnknownKey,
    NoSecret,
    InvalidPerson,
    RepeatedEmail,
    NoAdmin
}

internal sealed class AccessFile
{
    public const int MinSecretLength = 32;

    private static readonly JsonSerializerOptions JsonOptions = new() { AllowDuplicateProperties = false };

    private readonly byte[] _doorInSecret;
    private readonly Dictionary<string, SignedInPerson> _peopleByEmail;

    private AccessFile(string doorInSecret, bool isPublicAddressReadOnly, Dictionary<string, SignedInPerson> peopleByEmail)
    {
        IsPublicAddressReadOnly = isPublicAddressReadOnly;
        _doorInSecret = Encoding.UTF8.GetBytes(doorInSecret);
        _peopleByEmail = peopleByEmail;
    }

    public bool IsPublicAddressReadOnly { get; }

    public static bool TryRead(
        string json,
        [NotNullWhen(true)] out AccessFile? file,
        [NotNullWhen(false)] out AccessFileProblem? problem)
    {
        file = null;
        if (!TryParse(json, out var content))
        {
            problem = AccessFileProblem.NotValidJson;
            return false;
        }

        var peopleByEmail = new Dictionary<string, SignedInPerson>(StringComparer.OrdinalIgnoreCase);
        problem = ProblemOfKeysAndSecret(content) ?? AddPeople(content.People ?? [], peopleByEmail);
        if (problem is not null)
        {
            return false;
        }

        file = new AccessFile(content.DoorInSecret!, content.PublicAddressReadOnly, peopleByEmail);
        return true;
    }

    public bool HasSecret(string secret) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), _doorInSecret);

    public SignedInPerson? Find(string email) => _peopleByEmail.GetValueOrDefault(email.Trim());

    private static bool TryParse(string json, [NotNullWhen(true)] out FileContent? content)
    {
        try
        {
            content = JsonSerializer.Deserialize<FileContent>(json, JsonOptions);
        }
        catch (JsonException)
        {
            content = null;
        }

        return content is not null;
    }

    private static AccessFileProblem? ProblemOfKeysAndSecret(FileContent content)
    {
        if (content.UnknownKeys is not null || (content.People ?? []).Any(person => person?.UnknownKeys is not null))
        {
            return AccessFileProblem.UnknownKey;
        }

        return content.DoorInSecret is { Length: >= MinSecretLength } ? null : AccessFileProblem.NoSecret;
    }

    private static AccessFileProblem? AddPeople(IEnumerable<PersonContent?> people, Dictionary<string, SignedInPerson> peopleByEmail)
    {
        foreach (var person in people)
        {
            if (string.IsNullOrWhiteSpace(person?.Email) || AccessRoleNames.RoleOf(person.Role) is not { } role)
            {
                return AccessFileProblem.InvalidPerson;
            }

            var email = person.Email.Trim();
            if (!peopleByEmail.TryAdd(email, new SignedInPerson(email, role)))
            {
                return AccessFileProblem.RepeatedEmail;
            }
        }

        return peopleByEmail.Values.Any(person => person.Role == AccessRole.Admin) ? null : AccessFileProblem.NoAdmin;
    }

    private sealed class FileContent
    {
        [JsonPropertyName("doorInSecret")]
        public string? DoorInSecret { get; init; }
        [JsonPropertyName("publicAddressReadOnly")]
        public bool PublicAddressReadOnly { get; init; }
        [JsonPropertyName("people")]
        public List<PersonContent?>? People { get; init; }
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? UnknownKeys { get; set; }
    }

    private sealed class PersonContent
    {
        [JsonPropertyName("email")]
        public string? Email { get; init; }
        [JsonPropertyName("role")]
        public string? Role { get; init; }
        [JsonExtensionData]
        public Dictionary<string, JsonElement>? UnknownKeys { get; set; }
    }
}
