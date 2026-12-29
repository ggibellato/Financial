using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class EmptyBodyEndpointsTests : ApiEndpointTests
{
    private static readonly HashSet<string> BodyMethods = ["POST", "PUT", "PATCH", "DELETE"];

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task EveryEndpointWithARequestBody_EmptyOrNullBody_ReturnsBadRequest(string body)
    {
        var endpoints = EndpointRequests.EndpointsOf(Services).Where(HasRequestBody).ToList();
        endpoints.Should().NotBeEmpty();

        var offenders = new List<string>();
        foreach (var endpoint in endpoints)
        {
            using var request = EndpointRequests.RequestFor(endpoint);
            request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");

            var response = await Client.SendAsync(request);

            if (response.StatusCode != HttpStatusCode.BadRequest || !await IsRejectedBeforeAnyServiceAsync(response, endpoint))
            {
                offenders.Add($"{request.Method} {request.RequestUri} -> {(int)response.StatusCode}");
            }
        }

        offenders.Should().BeEmpty("an empty or null body must be rejected with 400 rather than reach a service");
    }

    private static async Task<bool> IsRejectedBeforeAnyServiceAsync(HttpResponseMessage response, RouteEndpoint endpoint)
    {
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        var routeParameters = endpoint.RoutePattern.Parameters.Select(p => p.Name);
        return problem!.Detail is null
            && !problem.Errors.Keys.Any(key => routeParameters.Contains(key, StringComparer.OrdinalIgnoreCase));
    }

    private static bool HasRequestBody(RouteEndpoint endpoint)
    {
        var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
        var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
        return action is not null
            && methods is not null
            && methods.Any(BodyMethods.Contains)
            && action.Parameters.Any(p => p.BindingInfo?.BindingSource == BindingSource.Body);
    }
}
