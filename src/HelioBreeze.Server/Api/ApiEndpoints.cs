using HelioBreeze.Contracts;
using HelioBreeze.Server.Pairing;
using HelioBreeze.Server.Unit;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HelioBreeze.Server.Api;

/// <summary>The HTTP API under <c>/api/v1</c>, used by the app. See docs/api.md.</summary>
internal static class ApiEndpoints
{
    /// <summary>Rate limiter policy for the anonymous pairing endpoint.</summary>
    public const string PairingRateLimit = "pairing";

    /// <summary>Registers all API endpoints.</summary>
    /// <param name="app">The application.</param>
    public static void MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/v1").WithTags("API");

        api.MapPost("/pairing", Pair)
            .AllowAnonymous()
            .RequireRateLimiting(PairingRateLimit)
            .WithName("Pair")
            .WithSummary("Pairs a device with a code shown in the web UI")
            .WithDescription("Exchanges a one-time pairing code for a bearer token. The token is returned only once.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        var secured = api.MapGroup(string.Empty).RequireAuthorization();

        secured.MapGet("/pairing", GetPairing)
            .WithName("GetPairing")
            .WithSummary("Returns the calling device's pairing: id, name and pairing time");

        secured.MapDelete("/pairing", Unpair)
            .WithName("Unpair")
            .WithSummary("Removes the calling device; its token stops working");

        secured.MapGet("/state", (VentilationController controller) => TypedResults.Ok(controller.State))
            .WithName("GetState")
            .WithSummary("Returns the last known state of the unit")
            .WithDescription("Served from memory; the server reads the unit in the background. Subscribe to the hub for live updates.");

        secured.MapGet("/schedule", async (WeeklyScheduleCache schedule, HttpContext context, CancellationToken ct) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return TypedResults.Ok(await schedule.GetAsync(ct));
            })
            .WithName("GetWeeklySchedule")
            .WithSummary("Returns the configured ventilation week")
            .WithDescription("Reads the unit's web interface only when the cached schedule is missing or expired.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        var commands = secured.MapGroup("/commands")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status502BadGateway)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        commands.MapPost("/fan-level", (FanLevelRequest request, VentilationController c, CancellationToken ct) =>
                Execute(c, new SetFanLevel(request.Level), ct))
            .WithName("SetFanLevel")
            .WithSummary("Switches to manual mode at a fan level (0-4; 0 = fans off)");

        commands.MapPost("/automatic", (VentilationController c, CancellationToken ct) => Execute(c, new SetAutomaticMode(), ct))
            .WithName("SetAutomaticMode")
            .WithSummary("Returns control to the unit's weekly program");

        commands.MapPost("/programs/{program}/start", (string program, ProgramStartRequest request, VentilationController c, CancellationToken ct) =>
                ParseProgram(program) is { } kind ? Execute(c, new StartProgram(kind, request.DurationMinutes), ct) : UnknownProgram())
            .WithName("StartProgram")
            .WithSummary("Starts the party or quiet program (program: party or quiet; 5-180 minutes)");

        commands.MapPost("/programs/{program}/stop", (string program, VentilationController c, CancellationToken ct) =>
                ParseProgram(program) is { } kind ? Execute(c, new StopProgram(kind), ct) : UnknownProgram())
            .WithName("StopProgram")
            .WithSummary("Stops the party or quiet program");

        commands.MapPost("/filter/confirm-change", (VentilationController c, CancellationToken ct) => Execute(c, new ConfirmFilterChange(), ct))
            .WithName("ConfirmFilterChange")
            .WithSummary("Confirms a filter change; the unit restarts its change interval");

        commands.MapPost("/filter/interval", (FilterIntervalRequest request, VentilationController c, CancellationToken ct) =>
                Execute(c, new SetFilterInterval(request.Months), ct))
            .WithName("SetFilterInterval")
            .WithSummary("Sets the filter change interval (1-12 months)");

        var unit = secured.MapGroup("/unit");

        unit.MapPost("/discover", async (VentilationController c, CancellationToken ct) => TypedResults.Ok(await c.DiscoverAsync(ct)))
            .WithName("DiscoverUnits")
            .WithSummary("Searches the home network for Helios units")
            .WithDescription("Takes up to about a minute. Only addresses whose web server identifies as easyControls receive Modbus requests.");

        unit.MapPut("/", async (ConfigureUnitRequest request, VentilationController c, CancellationToken ct) =>
                TypedResults.Ok(await c.ConfigureAsync(request.Host, ct)))
            .WithName("ConfigureUnit")
            .WithSummary("Checks that a Helios unit answers at the address, then stores and uses it")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    /// <summary>Executes a command and returns its outcome; failures are turned into problem details by <see cref="ApiExceptionHandler"/>.</summary>
    private static async Task<Results<Ok<CommandOutcome>, ProblemHttpResult>> Execute(
        VentilationController controller, VentilationCommand command, CancellationToken cancellationToken) =>
        TypedResults.Ok(await controller.ExecuteAsync(command, cancellationToken));

    /// <summary>Parses the program route value.</summary>
    private static ProgramKind? ParseProgram(string program) =>
        Enum.TryParse<ProgramKind>(program, ignoreCase: true, out var kind) && Enum.IsDefined(kind) && !int.TryParse(program, out _) ? kind : null;

    /// <summary>Problem for an unknown program name.</summary>
    private static Task<Results<Ok<CommandOutcome>, ProblemHttpResult>> UnknownProgram() =>
        Task.FromResult<Results<Ok<CommandOutcome>, ProblemHttpResult>>(TypedResults.Problem(
            "Program must be 'party' or 'quiet'.", statusCode: StatusCodes.Status400BadRequest, title: "Unknown program.",
            type: ApiExceptionHandler.TypeBase + "invalid_command", extensions: new Dictionary<string, object?> { ["code"] = "invalid_command" }));

    /// <summary>Pairs a device.</summary>
    private static Ok<PairingResponse> Pair(PairingRequest request, PairingService pairing) =>
        TypedResults.Ok(pairing.Pair(request.Code, request.DeviceName));

    /// <summary>The calling device's pairing; 401 when it was revoked in the meantime.</summary>
    private static Results<Ok<PairingInfo>, UnauthorizedHttpResult> GetPairing(HttpContext context, PairingService pairing) =>
        Guid.TryParse(context.User.FindFirst(DeviceTokenHandler.DeviceIdClaim)?.Value, out var id) && pairing.Find(id) is { } device
            ? TypedResults.Ok(new PairingInfo(device.Id, device.Name, device.PairedAt))
            : TypedResults.Unauthorized();

    /// <summary>Revokes the calling device.</summary>
    private static NoContent Unpair(HttpContext context, PairingService pairing)
    {
        if (Guid.TryParse(context.User.FindFirst(DeviceTokenHandler.DeviceIdClaim)?.Value, out var id))
            pairing.Revoke(id);
        return TypedResults.NoContent();
    }
}
