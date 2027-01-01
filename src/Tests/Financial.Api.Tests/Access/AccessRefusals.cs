using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;

namespace Financial.Api.Tests.Access;

internal static class AccessRefusals
{
    private static readonly string[] SwaggerAddresses =
        ["/swagger", "/swagger/", "/swagger/index.html", "/swagger/index.js", "/swagger/swagger-ui.css", "/openapi/v1.json"];

    public static async Task ShouldRefuseEveryAddressAsync(
        AccessTestHost host, string[] proofs, HttpStatusCode status, string code, string? secret = TemporaryAccessFile.Secret)
    {
        var requests = EndpointRequests.EndpointsOf(host.Services)
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(EndpointRequests.RequestFor)
            .Concat(SwaggerAddresses.Select(address => new HttpRequestMessage(HttpMethod.Get, address)))
            .ToList();
        requests.Should().HaveCountGreaterThan(100);

        await ShouldMeetEveryRequestAsync(requests, request => host.SendProofsAsync(request, proofs, secret), status, code);
    }

    public static async Task ShouldMeetEveryRequestAsync(
        IEnumerable<HttpRequestMessage> requests, Func<HttpRequestMessage, Task<HttpResponseMessage>> send, HttpStatusCode status, string code)
    {
        var offenders = new List<string>();
        foreach (var request in requests)
        {
            var response = await send(request);
            if (response.StatusCode != status || (await ReadJsonAsync(response)).GetProperty("code").GetString() != code)
            {
                offenders.Add($"{request.Method} {request.RequestUri} -> {(int)response.StatusCode}");
            }
        }

        offenders.Should().BeEmpty();
    }

    public static Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>();

    public static IEnumerable<string> LoggedReasons(AccessTestHost host) =>
        host.Logs.Entries.Where(entry => entry.Message.Contains(" refused with ")).Select(entry => entry.Message.Split(' ')[^1].Trim('"'));
}
