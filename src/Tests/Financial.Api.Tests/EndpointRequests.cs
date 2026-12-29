using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests;

internal static partial class EndpointRequests
{
    [GeneratedRegex(@"\{\*{0,2}(?<name>\w+)[^}]*\}")]
    private static partial Regex RouteParameter();

    public const string ApiPatternStart = "api/v{version:apiVersion}/financial/";
    public const string SearchPattern = ApiPatternStart + "accounts/{id:guid}/transactions/search";
    public const string ConnectPattern = ApiPatternStart + "integrations/calendar/connect";
    public const string CallbackPattern = ApiPatternStart + "integrations/calendar/callback";

    public static IReadOnlyList<RouteEndpoint> EndpointsOf(IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    public static string PatternOf(RouteEndpoint endpoint) => endpoint.RoutePattern.RawText!.TrimStart('/');

    public static IReadOnlyList<string> MethodsOf(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [HttpMethod.Get.Method];

    public static bool IsNotAPlainRead(RouteEndpoint endpoint) => PatternOf(endpoint) switch
    {
        SearchPattern => false,
        ConnectPattern or CallbackPattern => true,
        _ => MethodsOf(endpoint).Any(method => method != HttpMethod.Get.Method && method != HttpMethod.Head.Method)
    };

    public static HttpRequestMessage RequestFor(RouteEndpoint endpoint) => RequestFor(endpoint, new Dictionary<string, string>());

    public static HttpRequestMessage RequestFor(RouteEndpoint endpoint, IReadOnlyDictionary<string, string> values)
    {
        var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
        var path = RouteParameter().Replace(PatternOf(endpoint), parameter => ValueOf(parameter, action, values));
        return new HttpRequestMessage(new HttpMethod(MethodsOf(endpoint)[0]), "/" + path);
    }

    private static string ValueOf(Match parameter, ControllerActionDescriptor? action, IReadOnlyDictionary<string, string> values)
    {
        var name = parameter.Groups["name"].Value;
        if (values.TryGetValue(name, out var value))
        {
            return value;
        }

        var type = action?.Parameters.FirstOrDefault(p => p.Name == name)?.ParameterType;
        return type == typeof(Guid) ? Guid.NewGuid().ToString()
            : type == typeof(int) || type == typeof(long) || name == "version" ? "1"
            : "x";
    }
}
