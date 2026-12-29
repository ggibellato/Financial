using Microsoft.AspNetCore.Http.Features;

namespace Financial.Api.Access;

internal enum AccessRole
{
    Viewer,
    Admin
}

internal sealed record SignedInPerson(string? Email, AccessRole Role)
{
    public static readonly SignedInPerson AnyoneWhileTheCheckIsOff = new(null, AccessRole.Admin);

    public static SignedInPerson Of(HttpContext context) => context.Features.GetRequiredFeature<SignedInPerson>();

    public void KeepOn(HttpContext context) => context.Features.Set(this);
}
