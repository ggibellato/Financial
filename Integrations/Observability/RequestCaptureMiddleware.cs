using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Financial.Integrations.Observability;

internal sealed class RequestCaptureMiddleware
{
    internal const string BodyTag = "http.request.body";
    internal const string BodySizeTag = "http.request.body.size";
    internal const string HeaderTagPrefix = "http.request.header.";

    private static readonly string[] RecordedHeaders = ["Content-Type", "Accept", "User-Agent"];

    private readonly RequestDelegate _next;
    private readonly RequestCaptureOptions _options;
    private readonly SensitiveDataRedactor _redactor;

    public RequestCaptureMiddleware(RequestDelegate next, RequestCaptureOptions options)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _redactor = new SensitiveDataRedactor(options.AdditionalRedactedFields);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var activity = Activity.Current;
        if (activity is { IsAllDataRequested: true })
        {
            RecordHeaders(activity, context.Request);
            await RecordBodyAsync(activity, context.Request);
        }

        await _next(context);
    }

    private static void RecordHeaders(Activity activity, HttpRequest request)
    {
        foreach (var header in RecordedHeaders)
        {
            if (request.Headers.TryGetValue(header, out var value))
            {
                activity.SetTag(HeaderTagPrefix + header.ToLowerInvariant().Replace('-', '_'), value.ToString());
            }
        }
    }

    private async Task RecordBodyAsync(Activity activity, HttpRequest request)
    {
        if (!IsJson(request))
        {
            return;
        }

        request.EnableBuffering();
        var (bytes, length) = await ReadUpToLimitAsync(request);
        request.Body.Position = 0;

        if (request.ContentLength is { } contentLength)
        {
            activity.SetTag(BodySizeTag, contentLength);
        }

        activity.SetTag(BodyTag, length > _options.MaxBodyBytes
            ? $"[omitted: larger than {_options.MaxBodyBytes} bytes]"
            : _redactor.RedactJson(Encoding.UTF8.GetString(bytes, 0, length)));
    }

    private async Task<(byte[] Bytes, int Length)> ReadUpToLimitAsync(HttpRequest request)
    {
        var buffer = new byte[_options.MaxBodyBytes + 1];
        var length = 0;
        int read;
        while (length < buffer.Length &&
               (read = await request.Body.ReadAsync(buffer.AsMemory(length), request.HttpContext.RequestAborted)) > 0)
        {
            length += read;
        }

        return (buffer, length);
    }

    private static bool IsJson(HttpRequest request) =>
        request.ContentType is { } contentType
        && contentType.Contains("json", StringComparison.OrdinalIgnoreCase)
        && request.ContentLength is not 0;
}
