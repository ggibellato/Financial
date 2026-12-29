using Microsoft.AspNetCore.Http.Features;

namespace Financial.Api.Access;

internal enum AccessRole
{
    Viewer,
    Admin
}

internal static class AccessRoleNames
{
    public const string Admin = "admin";
    public const string Viewer = "viewer";

    public static string NameOf(AccessRole role) => role is AccessRole.Admin ? Admin : Viewer;
}

internal sealed record SignedInPerson(string? Email, AccessRole Role)
{
    public const string ReadOnlyAccessReason = "readOnlyAccess";

    public static readonly SignedInPerson AnyoneWhileTheCheckIsOff = new(null, AccessRole.Admin);

    public string? ReadOnlyReason => Role is AccessRole.Admin ? null : ReadOnlyAccessReason;
    public bool CanSave => ReadOnlyReason is null;

    public static SignedInPerson Of(HttpContext context) => context.Features.GetRequiredFeature<SignedInPerson>();

    public void KeepOn(HttpContext context) => context.Features.Set(this);
}
