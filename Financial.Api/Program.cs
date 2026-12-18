using Asp.Versioning;
using Financial.Api.Adapters;
using Financial.Api.Middleware;
using Financial.CashFlow.Application.Configuration;
using Financial.CashFlow.Application.DependencyInjection;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Infrastructure.DependencyInjection;
using Financial.Integrations.Observability;
using Financial.Investment.Application.Configuration;
using Financial.Investment.Application.DependencyInjection;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Infrastructure.DependencyInjection;
using Financial.Integrations.GoogleCalendar;
using Financial.Integrations.GoogleDrive;
using Financial.Shared.Abstractions.Currencies.FxRates;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Infrastructure.DependencyInjection;
using Financial.Shared.Infrastructure.Hosting;
using Financial.Shared.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Serilog;
using System.IO.Compression;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

builder.Host.UseSerilog((context, services, loggerConfiguration) =>
{
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .WriteTo.File(
            Path.Combine(AppContext.BaseDirectory, "logs", "app-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14);
});

var defaultApiVersion = new ApiVersion(1, 0);
const string ApiRouteSegment = "financial";
var apiVersionGroupName = $"v{defaultApiVersion.MajorVersion}";
var apiRoutePrefix = $"/api/{apiVersionGroupName}/{ApiRouteSegment}";

builder.Services.AddProblemDetails();

builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = defaultApiVersion;
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
        options.ApiVersionReader = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(options =>
     {
         options.GroupNameFormat = "'v'VVV";
         options.SubstituteApiVersionInUrl = true;
     })
    .AddOpenApi(options =>
    {
        options.Document.AddDocumentTransformer((document, _, _) =>
        {
            document.Servers = [new OpenApiServer { Url = apiRoutePrefix }];
            return Task.CompletedTask;
        });

        options.Document.AddSchemaTransformer((schema, _, _) =>
        {
            if (schema.Type is { } type && type.HasFlag(JsonSchemaType.String) &&
                (type.HasFlag(JsonSchemaType.Number) || type.HasFlag(JsonSchemaType.Integer)))
            {
                schema.Type = type & ~JsonSchemaType.String;
                schema.Pattern = null;
            }

            return Task.CompletedTask;
        });
    });

builder.Services.AddControllers(options => options.Filters.Add(new ProducesAttribute("application/json")));

const string CorsOriginsConfigurationKey = "Cors:AllowedOrigins";

var allowedOrigins = configuration.GetSection(CorsOriginsConfigurationKey).Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            policy.SetIsOriginAllowed(_ => false);
        }
    });
});

builder.Services.Configure<DividendOptions>(configuration.GetSection(DividendOptions.SectionName));
builder.Services.Configure<WatchlistOptions>(configuration.GetSection(WatchlistOptions.SectionName));
builder.Services.Configure<AssetPriceFetchOptions>(configuration.GetSection(AssetPriceFetchOptions.SectionName));
builder.Services.AddObservability(configuration, serviceName: "Financial.Api");
builder.Services.AddFinancialApplication();
builder.Services.AddGoogleDriveFileClient();
builder.Services.AddGoogleCalendarOAuthClient();
builder.Services.AddSingleton<IJsonStorageFactory, JsonStorageFactory>();
builder.Services.AddFinancialInfrastructure(configuration);
builder.Services.AddFinancialCashFlowApplication();
builder.Services.AddOptions<TitheOptions>()
    .Bind(configuration.GetSection(TitheOptions.SectionName))
    .Validate(options => options.IsValid, TitheOptions.InvalidInvestmentIncomeFromMessage)
    .ValidateOnStart();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<TitheOptions>>().Value);
builder.Services.AddSingleton<IInvestmentIncomeReader, InvestmentIncomeReader>();
builder.Services.AddFinancialCashFlowInfrastructure(configuration);
builder.Services.AddFinancialFxRateInfrastructure(configuration);
builder.Services.AddHostedService<ShutdownFlushHostedService<ICashFlowRepository>>();
builder.Services.AddHostedService<ShutdownFlushHostedService<IInvestmentRepository>>();
builder.Services.AddHostedService<ShutdownFlushHostedService<IFxRateStore>>();

const string HashedAssetsPath = "/assets";
const string HashedAssetCacheControl = "public, max-age=31536000, immutable";
const string RevalidateCacheControl = "no-cache";

var spaFileOptions = new StaticFileOptions
{
    OnPrepareResponse = file =>
        file.Context.Response.Headers.CacheControl = file.Context.Request.Path.StartsWithSegments(HashedAssetsPath)
            ? HashedAssetCacheControl
            : RevalidateCacheControl
};

builder.Services.AddResponseCompression(options => options.MimeTypes = ["text/javascript", "text/css"]);
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);

var app = builder.Build();

app.MapOpenApi().WithDocumentPerVersion();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint($"/openapi/{apiVersionGroupName}.json", $"Financial API {apiVersionGroupName}");
    options.RoutePrefix = "swagger";
});

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler();
}

app.UseMiddleware<DomainExceptionMappingMiddleware>();

app.UseCors();
app.UseResponseCompression();
app.UseStaticFiles(spaFileOptions);

var api = app.MapGroup($"/api/v{{version:apiVersion}}/{ApiRouteSegment}");
api.MapControllers();

app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html", spaFileOptions);

app.Run();

public partial class Program
{
}
