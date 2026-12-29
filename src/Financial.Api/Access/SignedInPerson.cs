using Microsoft.AspNetCore.Http.Features;

namespace Financial.Api.Access;

internal enum AccessRole
{
    Viewer,
    Admin
}

internal static class AccessRoleNames
{
    private const string Admin = "admin";
    private const string Viewer = "viewer";

    public static string NameOf(AccessRole role) => role is AccessRole.Admin ? Admin : Viewer;

    public static AccessRole? RoleOf(string? name) => name?.ToLowerInvariant() switch
    {
        Admin => AccessRole.Admin,
        Viewer => AccessRole.Viewer,
        _ => null
    };
}

internal sealed record SignedInPerson(string? Email, AccessRole Role)
{
    private const string ReadOnlyAccessReason = "readOnlyAccess";

    public static readonly SignedInPerson AnyoneWhileTheCheckIsOff = new(null, AccessRole.Admin);

    public string? ReadOnlyReason => Role is AccessRole.Admin ? null : ReadOnlyAccessReason;
    public bool CanSave => ReadOnlyReason is null;

    public static SignedInPerson Of(HttpContext context) => context.Features.GetRequiredFeature<SignedInPerson>();

    public void KeepOn(HttpContext context) => context.Features.Set(this);
}
