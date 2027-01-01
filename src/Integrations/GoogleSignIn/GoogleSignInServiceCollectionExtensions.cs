using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Financial.Integrations.GoogleSignIn;

public static class GoogleSignInServiceCollectionExtensions
{
    public const string KeysHttpClientName = "GoogleSigningKeys";

    private static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(5);

    public static IServiceCollection AddGoogleProofChecker(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpClient(KeysHttpClientName, client => client.Timeout = FetchTimeout);
        services.AddSingleton<GoogleSigningKeys>();
        services.AddSingleton<IGoogleProofChecker, GoogleProofChecker>();
        return services;
    }
}
