namespace Financial.Api.Tests.Access;

internal sealed class TemporaryAccessFile : IDisposable
{
    public const string Secret = "a-made-up-secret-of-door-in-0123456789";
    public const string AdminEmail = "admin@example.com";
    public const string ViewerEmail = "viewer@example.com";
    public const string StrangerEmail = "stranger@example.com";

    public const string AdminAndViewer = $$"""
        {
          "doorInSecret": "{{Secret}}",
          "people": [
            { "email": "{{AdminEmail}}", "role": "admin" },
            { "email": "{{ViewerEmail}}", "role": "viewer" }
          ]
        }
        """;

    public const string PublicAddressReadOnly = $$"""
        {
          "doorInSecret": "{{Secret}}",
          "publicAddressReadOnly": true,
          "people": [
            { "email": "{{AdminEmail}}", "role": "admin" },
            { "email": "{{ViewerEmail}}", "role": "viewer" }
          ]
        }
        """;

    public const string PublicAddressNotReadOnly = $$"""
        {
          "doorInSecret": "{{Secret}}",
          "publicAddressReadOnly": false,
          "people": [
            { "email": "{{AdminEmail}}", "role": "admin" },
            { "email": "{{ViewerEmail}}", "role": "viewer" }
          ]
        }
        """;

    public const string TwoAdmins = $$"""
        {
          "doorInSecret": "{{Secret}}",
          "people": [
            { "email": "{{AdminEmail}}", "role": "admin" },
            { "email": "{{ViewerEmail}}", "role": "admin" }
          ]
        }
        """;

    public const string AdminOnly = $$"""
        { "doorInSecret": "{{Secret}}", "people": [ { "email": "{{AdminEmail}}", "role": "admin" } ] }
        """;

    public const string NoAdmin = $$"""
        { "doorInSecret": "{{Secret}}", "people": [ { "email": "{{ViewerEmail}}", "role": "viewer" } ] }
        """;

    public const string NoSecret = $$"""
        { "people": [ { "email": "{{AdminEmail}}", "role": "admin" } ] }
        """;

    public TemporaryAccessFile(string? content = AdminAndViewer)
    {
        if (content is not null)
        {
            Write(content);
        }
    }

    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"financial-api-access-{Guid.NewGuid():N}.json");

    public void Write(string content) => File.WriteAllText(Path, content);

    public void Dispose() => File.Delete(Path);
}
