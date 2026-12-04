using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Financial.Integrations.Observability;

internal sealed class RequestCaptureMiddleware
{
    private const string BodyTag = "http.request.body";
    private const string BodySizeTag = "http.request.body.size";
    private const string OmittedBodyFormat = "[omitted: larger than {0} bytes]";

    private readonly RequestDelegate _next;
    private readonly RequestCaptureOptions _options;
    private readonly SensitiveDataRedactor _redactor;
    private readonly ILogger<RequestCaptureMiddleware> _logger;

    public RequestCaptureMiddleware(
        RequestDelegate next, RequestCaptureOptions options, ILogger<RequestCaptureMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _redactor = new SensitiveDataRedactor(options.AdditionalRedactedFields);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (Activity.Current is { IsAllDataRequested: true } activity && IsJsonWithBody(context.Request))
        {
            await TryRecordBodyAsync(activity, context.Request);
        }

        await _next(context);
    }

    private async Task TryRecordBodyAsync(Activity activity, HttpRequest request)
    {
        try
        {
            activity.SetTag(BodyTag, await ReadRedactedBodyAsync(request));
            if (request.ContentLength is { } contentLength)
            {
                activity.SetTag(BodySizeTag, contentLength);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Request body capture skipped after {ErrorType}", ex.GetType().Name);
        }
    }

    private async Task<string> ReadRedactedBodyAsync(HttpRequest request)
    {
        var omitted = string.Format(OmittedBodyFormat, _options.MaxBodyBytes);
        if (request.ContentLength > _options.MaxBodyBytes)
        {
            return omitted;
        }

        request.EnableBuffering();
        ArraySegment<byte> body;
        try
        {
            body = await ReadUpToLimitAsync(request);
        }
        finally
        {
            request.Body.Position = 0;
        }

        return body.Count > _options.MaxBodyBytes ? omitted : _redactor.RedactJson(body.AsSpan());
    }

    private async Task<ArraySegment<byte>> ReadUpToLimitAsync(HttpRequest request)
    {
        var buffer = new byte[(int)(request.ContentLength ?? _options.MaxBodyBytes) + 1];
        var length = 0;
        int read;
        while (length < buffer.Length &&
               (read = await request.Body.ReadAsync(buffer.AsMemory(length), request.HttpContext.RequestAborted)) > 0)
        {
            length += read;
        }

        return new ArraySegment<byte>(buffer, 0, length);
    }

    private static bool IsJsonWithBody(HttpRequest request) =>
        request.ContentType is { } contentType
        && contentType.Contains("json", StringComparison.OrdinalIgnoreCase)
        && request.ContentLength is not 0;
}
