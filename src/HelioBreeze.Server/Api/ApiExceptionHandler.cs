using HelioBreeze.Device;
using HelioBreeze.Server.Pairing;
using HelioBreeze.Server.Unit;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HelioBreeze.Server.Api;

/// <summary>Turns the server's domain exceptions into RFC 9457 problem details with a stable <c>code</c> extension.</summary>
/// <param name="problems">Writes the problem details.</param>
internal sealed class ApiExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    /// <summary>Base URI of the problem types documented in docs/api.md.</summary>
    public const string TypeBase = "https://github.com/dahlweid/heliobreeze/blob/main/docs/api.md#";

    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (Map(exception) is not var (status, code, title))
            return false;

        httpContext.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = title, Detail = exception.Message, Type = TypeBase + code };
        problem.Extensions["code"] = code;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem, Exception = exception });
    }

    /// <summary>Status code, stable code and title per exception.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The mapping, or null for unexpected exceptions.</returns>
    public static (int Status, string Code, string Title)? Map(Exception exception) => exception switch
    {
        HeliosException { Kind: HeliosErrorKind.InvalidCommand } => (400, "invalid_command", "The request is outside the unit's limits."),
        HeliosException { Kind: HeliosErrorKind.Unreachable } => (503, "unreachable", "The ventilation unit is unreachable."),
        HeliosException { Kind: HeliosErrorKind.Timeout } => (504, "timeout", "The ventilation unit did not answer in time."),
        HeliosException { Kind: HeliosErrorKind.Protocol } => (502, "protocol", "The ventilation unit answered unexpectedly."),
        HeliosException { Kind: HeliosErrorKind.WriteUnconfirmed } => (502, "write_unconfirmed", "The change may or may not have been applied."),
        ControllerException { Code: ControllerException.InvalidSubnets } e => (500, e.Code, "The server's search configuration is invalid."),
        ControllerException { Code: ControllerException.ScheduleLoginFailed } e => (502, e.Code, "The ventilation unit rejected the schedule login."),
        ControllerException { Code: ControllerException.ScheduleRetryLater } e => (503, e.Code, "The weekly schedule is temporarily unavailable."),
        ControllerException e => (409, e.Code, "The server is not set up for this request."),
        PairingException { Code: PairingException.TooManyDevices } e => (409, e.Code, "Too many devices are paired."),
        PairingException e => (400, e.Code, "Pairing failed."),
        _ => null,
    };
}
