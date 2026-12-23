# Moving the home MCP server to the controller

An existing home MCP server may talk to the unit directly over Modbus. The unit handles only one Modbus client
reliably: a read is a pair of requests (write the variable
name, then read the value), and a second client in between gets the other client's answer. The controller is now that
one client, so the MCP server must stop using Modbus.

This project-specific example describes a separate MCP integration. HelioBreeze does not depend on it.

## Until the change

Disable the Helios provider in the MCP server with `Helios__Enabled=false` (configuration `Helios:Enabled`).
The controller's web UI and the app replace it in the meantime.

## Target

The Helios provider keeps its interface in the MCP server (`IHomeProvider` + `IVentilationControl`) but calls the
controller's HTTP API instead of Modbus:

```mermaid
flowchart LR
    MCP[Home MCP server] -- HTTP API + token --> C[Controller]
    App -- HTTP API + token --> C
    Web[Web UI] --> C
    C -- Modbus TCP --> KWL[KWL EC 500W R]
```

- **Address**: the compose file does not publish the API port. Attach the MCP container to the internal Docker network
  `heliobreeze-api` (declared by the controller's compose file; only reference it) and use `http://heliobreeze-controller:8080`.
- **Authentication**: pair the MCP server like a phone. Create a code in the web UI under **Apps** and exchange it once
  (`POST /api/v1/pairing`, see [api.md](api.md#authentication)); store the returned token as a secret of the MCP server
  and send it as `Authorization: Bearer <token>`. It counts as one of the 10 devices and can be revoked in the web UI.
- **Client**: either reference `HelioBreeze.Client` (`ApiVentilationClient` with a `ServerConnection` built from
  the URL and token; skip `StartAsync` if live updates are not needed) or call the few endpoints with `HttpClient`.
  The JSON follows [api.md](api.md); `HelioBreeze.Contracts` has the records.

## Mapping

### Reading

`GetSnapshotAsync` reads `GET /api/v1/state` and maps `status`:

| MCP `VentilationState` | Controller `status` |
|---|---|
| `Mode` | `mode` (`Automatic`, `Manual`) |
| `FanLevel` | `fanLevel` |
| `MaxFanLevel` | 4 (`VentilationLimits.MaxFanLevel`) |
| `FanPercent` | `fanPercent` |
| `ActiveProgram` | `Party` if `party.active`, `Quiet` if `quiet.active`, `Holiday` if `holiday.mode` is not `Off` |
| `ProgramRemainingMinutes` | `party.remainingMinutes` or `quiet.remainingMinutes` |

Temperatures, fan speeds, filter, sensors and alerts are in the same response. `connection` tells whether the values
are current (`Online`) or the last known ones (`Offline`, with `status.readAt`).

The controller already polls every minute, so the MCP server does not need its own refresh loop; reading the state is
cheap and never touches the unit.

### Commands

`SetVentilationAsync` maps one `VentilationChange` to one call:

| `VentilationChange` | Controller call |
|---|---|
| `FanLevel = n` | `POST /api/v1/commands/fan-level` `{"level": n}` |
| `Mode = Automatic` | `POST /api/v1/commands/automatic` |
| `Mode = Manual` (without level) | `POST /api/v1/commands/fan-level` with the current level |
| `Program = Party/Quiet` | `POST /api/v1/commands/programs/{party\|quiet}/start` `{"durationMinutes": m}`, `m` = `ProgramMinutes` or 180 |
| `Program = Holiday` | Not supported: the controller shows the holiday program read-only. Return a failed `CommandResult`. |
| `StopProgram` | `POST /api/v1/commands/programs/{party\|quiet}/stop` for the running program |
| `ResetFilterReminder` | `POST /api/v1/commands/filter/confirm-change` |

Differences to the old provider:

- Program durations are 5–180 minutes, as before in the provider (the core allows up to 24 h).
- The response is `{"verification", "detail", "status"}`. `Confirmed` means the unit took the value; `NotApplied` and
  `Unverified` carry a `detail` code such as `fan_level_not_accepted` (texts in [api.md](api.md#commands)). Map
  `Confirmed` to success and the others to a failed `CommandResult` with a readable message.
- Errors come as problem details with a `code` (`unreachable`, `timeout`, `not_configured`, …;
  see [api.md](api.md#errors)). `401` means the token was revoked.
- A command takes 10–15 s on the real unit; give the HTTP client a timeout of at least 60 s.

### Setup

The MCP server's own Helios setup page (`HeliosSetup.razor`) and discovery are no longer needed: the unit address is set
in the controller. Remove them together with `HeliosModbusClient`, `HeliosProtocol` and `HeliosDiscovery`.

## Steps

1. Pair the MCP server with the controller and store the token.
2. Replace the Modbus calls in `HeliosProvider` with the API calls above; remove the Modbus classes and setup page.
3. Replace the provider's Modbus tests with tests against a fake HTTP handler, or against the controller started with
   `Controller__Simulator=true`.
4. Deploy the MCP server and check with a "what's the ventilation doing?" question and one fan level change.
