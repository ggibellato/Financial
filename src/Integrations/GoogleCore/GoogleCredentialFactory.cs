#nullable enable
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;

namespace Financial.Integrations.GoogleCore;

public sealed class GoogleCredentialFactory
{
    private const string GoogleApplicationName = "Financial";

    private readonly string _credentialsFilePath;
    private GoogleCredential? _unscopedCredential;

    public GoogleCredentialFactory(string credentialsFilePath)
    {
        _credentialsFilePath = credentialsFilePath;
    }

    public GoogleCredential Create(string[] scopes) =>
        GetUnscopedCredential().CreateScoped(scopes);

    private GoogleCredential GetUnscopedCredential()
    {
        if (_unscopedCredential is not null)
        {
            return _unscopedCredential;
        }

        _unscopedCredential = CredentialFactory
            .FromFile<ServiceAccountCredential>(_credentialsFilePath)
            .ToGoogleCredential();
        return _unscopedCredential;
    }

    public static BaseClientService.Initializer CreateInitializer(GoogleCredential credential)
    {
        return new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = GoogleApplicationName,
        };
    }
}
