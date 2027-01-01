namespace Financial.Integrations.GoogleSignIn;

public sealed class GoogleSignInOptions
{
    public const string SectionName = "GoogleSignIn";

    public string ClientId { get; set; } = string.Empty;
    public Uri KeysUrl { get; set; } = new("https://www.googleapis.com/oauth2/v3/certs");
}
