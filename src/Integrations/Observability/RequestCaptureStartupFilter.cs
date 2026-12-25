using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Financial.Integrations.Observability;

internal sealed class RequestCaptureStartupFilter : IStartupFilter
{
    private readonly RequestCaptureOptions _options;

    public RequestCaptureStartupFilter(RequestCaptureOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseMiddleware<RequestCaptureMiddleware>(_options);
        next(app);
    };
}
