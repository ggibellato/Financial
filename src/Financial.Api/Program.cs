using Asp.Versioning;
using Financial.Api.Access;
using Financial.Api.Adapters;
using Financial.Api.Hosting;
using Financial.Api.Json;
using Financial.Api.Middleware;
using Financial.Api.Observability;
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
using Financial.Integrations.GoogleSignIn;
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

builder.Logging.ClearProviders();
builder.Host.UseSerilog((context, services, loggerConfiguration) =>
{
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .WriteTo.File(
            Path.Combine(AppContext.BaseDirectory, context.Configuration["LogFiles:Directory"] ?? "logs", "app-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14);
}, preserveStaticLogger: true, writeToProviders: true);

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

builder.Services
    .AddControllers(options => options.Filters.Add(new ProducesAttribute("application/json")))
    .AddJsonOptions(options => options.JsonSerializerOptions.AddRequestLimits());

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
builder.Services.AddOptions<AccessOptions>()
    .Bind(configuration.GetSection(AccessOptions.SectionName), binder => binder.ErrorOnUnknownConfiguration = true)
    .Validate(options => options.RequirePerson is not null, "Access:RequirePerson must be true or false.")
    .Validate(
        options => options.RequirePerson is not true || !string.IsNullOrWhiteSpace(options.FilePath),
        "Access:RequirePerson is on, so Access:FilePath must say where the access file is.")
    .Validate<IOptions<GoogleSignInOptions>>(
        (options, googleSignIn) => options.RequirePerson is not true || !string.IsNullOrWhiteSpace(googleSignIn.Value.ClientId),
        "Access:RequirePerson is on, so GoogleSignIn:ClientId must say which Google client the sign-in uses.")
    .ValidateOnStart();
builder.Services.Configure<GoogleSignInOptions>(configuration.GetSection(GoogleSignInOptions.SectionName));
builder.Services.AddGoogleProofChecker();
builder.Services.AddSingleton<AccessFileReader>();
builder.Services.AddSingleton<RequestSavePermission>();
builder.Services.AddSingleton<ISavePermission>(services => services.GetRequiredService<RequestSavePermission>());
builder.Services.AddObservability(configuration, serviceName: "Financial.Api", builder.Environment.EnvironmentName);
builder.Services.AddFinancialApplication();
builder.Services.AddGoogleDriveFileClient();
builder.Services.AddGoogleCalendarOAuthClient();
builder.Services.AddSingleton<IJsonStorageFactory, JsonStorageFactory>();
builder.Services.AddFinancialInfrastructure(configuration);
builder.Services.AddFinancialCashFlowApplication();
builder.Services.AddSingleton<IInvestmentIncomeReader, InvestmentIncomeReader>();
builder.Services.AddSingleton<IBrokerHoldingsReader, BrokerHoldingsReader>();
builder.Services.AddFinancialCashFlowInfrastructure(configuration);
builder.Services.AddFinancialFxRateInfrastructure(configuration);
builder.Services.AddHostedService<DataFileLoadingHostedService>();
builder.Services.AddHostedService<ShutdownFlushHostedService<ICashFlowRepository>>();
builder.Services.AddHostedService<ShutdownFlushHostedService<IInvestmentRepository>>();
builder.Services.AddHostedService<ShutdownFlushHostedService<IFxRateStore>>();
builder.Services.AddHostedService<UnsavedChangesMetricHostedService>();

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

const string NeverGuessTheContentType = "nosniff";
app.Use((context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.XContentTypeOptions = NeverGuessTheContentType;
        return Task.CompletedTask;
    });
    return next(context);
});

app.UseRouting();
app.UseMiddleware<AccessMiddleware>();

app.MapOpenApi().WithDocumentPerVersion();
app.MapSwaggerUI("swagger", options =>
    options.SwaggerEndpoint($"/openapi/{apiVersionGroupName}.json", $"Financial API {apiVersionGroupName}"));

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
app.MapFallbackToFile("index.html", spaFileOptions).AllowAnonymous();

app.Run();

public partial class Program
{
}
