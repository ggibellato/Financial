using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Financial.Api.Tests.Access;

internal static class AccessRefusals
{
    public static async Task ShouldMeetEveryRequestAsync(
        AccessTestHost host, IEnumerable<HttpRequestMessage> requests, string[] emails, string? secret, HttpStatusCode status, string code)
    {
        var offenders = new List<string>();
        foreach (var request in requests)
        {
            var response = await host.SendAsync(request, emails, secret);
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
