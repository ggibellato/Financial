using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests;

internal static partial class EndpointRequests
{
    [GeneratedRegex(@"\{\*{0,2}(?<name>\w+)[^}]*\}")]
    private static partial Regex RouteParameter();

    public static IReadOnlyList<RouteEndpoint> EndpointsOf(IServiceProvider services) =>
        services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    public static string PatternOf(RouteEndpoint endpoint) => endpoint.RoutePattern.RawText!.TrimStart('/');

    public static IReadOnlyList<string> MethodsOf(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [HttpMethod.Get.Method];

    public static HttpRequestMessage RequestFor(RouteEndpoint endpoint)
    {
        var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
        var path = RouteParameter().Replace(PatternOf(endpoint), parameter => PlaceholderFor(parameter, action));
        return new HttpRequestMessage(new HttpMethod(MethodsOf(endpoint)[0]), "/" + path);
    }

    private static string PlaceholderFor(Match parameter, ControllerActionDescriptor? action)
    {
        var name = parameter.Groups["name"].Value;
        var type = action?.Parameters.FirstOrDefault(p => p.Name == name)?.ParameterType;
        return type == typeof(Guid) ? Guid.NewGuid().ToString()
            : type == typeof(int) || type == typeof(long) || name == "version" ? "1"
            : "x";
    }
}
