using System.Threading.RateLimiting;
using HelioBreeze.Contracts;
using HelioBreeze.Server.Api;
using HelioBreeze.Server.Components;
using HelioBreeze.Server.Hosting;
using HelioBreeze.Server.Pairing;
using HelioBreeze.Server.Unit;
using HelioBreeze.UI;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
var options = builder.Configuration.GetSection(ControllerOptions.SectionName).Get<ControllerOptions>() ?? new ControllerOptions();

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.ListenAnyIP(options.ApiPort);
    kestrel.ListenAnyIP(options.UiPort);
});

builder.Services.Configure<ControllerOptions>(builder.Configuration.GetSection(ControllerOptions.SectionName));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LogBuffer>();
builder.Services.AddSingleton<ILoggerProvider, LogBufferProvider>();
// The log page offers debug entries of this app (e.g. read durations) without making the console noisy.
builder.Logging.AddFilter<LogBufferProvider>("HelioBreeze", LogLevel.Debug);
builder.Services.AddSingleton<VentilationController>();
builder.Services.AddSingleton<WeeklyScheduleCache>();
builder.Services.AddSingleton<PairingService>();
builder.Services.AddSingleton<IVentilationClient, LocalVentilationClient>();
builder.Services.AddHostedService<PollingWorker>();
builder.Services.AddHostedService<ScheduleWarmupWorker>();
builder.Services.AddHostedService<StateBroadcaster>();

builder.Services.AddAuthentication(DeviceTokenHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, DeviceTokenHandler>(DeviceTokenHandler.SchemeName, null);
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(limiter =>
{
    limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limiter.AddFixedWindowLimiter(ApiEndpoints.PairingRateLimit, window =>
    {
        window.PermitLimit = 10;
        window.Window = TimeSpan.FromMinutes(1);
        window.QueueLimit = 0;
    });
});

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(json => ContractJson.Configure(json.SerializerOptions));
builder.Services.AddSignalR().AddJsonProtocol(json => ContractJson.Configure(json.PayloadSerializerOptions));
builder.Services.AddOpenApi(openApi =>
{
    // Keep serving OpenAPI 3.1 to existing consumers.
    openApi.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
    openApi.AddDocumentTransformer((document, _, _) =>
    {
        document.Info = new OpenApiInfo
        {
            Title = "HelioBreeze controller API",
            Version = "v1",
            Description = "Controls a Helios KWL through the controller server. Authenticate with the bearer token from POST /api/v1/pairing.",
        };
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            Description = "Device token from POST /api/v1/pairing.",
        };
        document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("bearer", document)] = [] }];
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UsePortPolicy(options);
app.UseExceptionHandler();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.Use(async (context, next) =>
{
    // API clients get problem details instead of the web UI's not-found page.
    if (!IsApiPath(context.Request.Path))
    {
        await next(context);
        return;
    }

    if (context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
        statusCodePages.Enabled = false;
    await next(context);
    if (context.Response is { StatusCode: >= 400, HasStarted: false, ContentLength: null } && string.IsNullOrEmpty(context.Response.ContentType))
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext { HttpContext = context });
});
app.UseRequestLocalization(localization => localization
    .SetDefaultCulture("de")
    .AddSupportedCultures("de", "en")
    .AddSupportedUICultures("de", "en"));
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();

app.MapGet("/healthz", () => "ok").AllowAnonymous().ExcludeFromDescription();
app.MapOpenApi().AllowAnonymous();
app.MapApi();
app.MapHub<StateHub>(DeviceTokenHandler.HubPath);
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

// API paths answer with problem details; all other paths belong to the web UI.
static bool IsApiPath(PathString path) => path.StartsWithSegments("/api") || path.StartsWithSegments("/openapi");

/// <summary>Entry point; public for WebApplicationFactory in tests.</summary>
public partial class Program;
