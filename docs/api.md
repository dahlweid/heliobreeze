# HTTP API

The app talks to the server through this API only; it never uses Modbus. The server reads the unit in the background and
pushes every change through a SignalR hub, so the app rarely needs to poll.

- Base URL: the tunnel hostname, e.g. `https://heliobreeze.example.com`. The API listens on port 8080 inside Docker;
  only the Cloudflare tunnel reaches it.
- Version: all endpoints are under `/api/v1`. Breaking changes get a new version prefix.
- OpenAPI document: `GET /openapi/v1.json` (no token needed).
- JSON: camelCase properties, enums as strings (`"Automatic"`, `"Party"`), timestamps as ISO 8601 with offset.

## Authentication

Every endpoint except pairing needs a device token: `Authorization: Bearer <token>`.

1. In the web UI (home network only), open **Geräte koppeln**. It shows a QR code with
   `heliobreeze://pair?server=https%3A%2F%2Fheliobreeze.example.com&code=ABCD2345` and the code as text.
   Codes are valid for 10 minutes and work once.
2. The app sends the code:

   ```http
   POST /api/v1/pairing
   Content-Type: application/json

   {"code": "ABCD2345", "deviceName": "Example phone"}
   ```

   ```json
   {"deviceId": "6f1c…", "deviceName": "Example phone", "token": "<device-token>", "pairedAt": "2025-01-01T12:00:00+00:00"}
   ```

   The token is returned only once; the server stores only its SHA-256 hash. Store it in the platform's secure storage.
   `pairedAt` is the server-recorded creation time and may be absent on older servers.
3. The token is valid until the device is removed in the web UI or the app calls `DELETE /api/v1/pairing`.

`GET /api/v1/pairing` returns the calling device's pairing as stored on the server. The app reads it on start, so the
name and pairing time stay current for pairings made with an older server:

```json
{"deviceId": "6f1c…", "deviceName": "Example phone", "pairedAt": "2025-01-01T12:00:00+00:00"}
```

Pairing is limited to 10 attempts per minute and 10 paired devices. Codes are case-insensitive; spaces and dashes are
ignored.

## State

```http
GET /api/v1/state
```

Returns the last known state from memory, without contacting the unit:

```json
{
  "connection": "Online",
  "unit": {"host": "192.0.2.24", "article": "KWL EC 500W R", "softwareVersion": "2.27"},
  "status": {
    "readAt": "2025-01-01T12:00:00+00:00",
    "mode": "Automatic",
    "fanLevel": 2,
    "fanPercent": 58,
    "temperatures": {"outdoor": 4.6, "supply": 19.8, "extract": 21.9, "exhaust": 7.2},
    "heatRecoveryEfficiency": 88,
    "fans": {"supplyRpm": 1375, "extractRpm": 1402},
    "party": {"active": false, "remainingMinutes": null, "durationMinutes": 60, "fanLevel": 4},
    "quiet": {"active": false, "remainingMinutes": null, "durationMinutes": 60, "fanLevel": 1},
    "holiday": {"mode": "Off", "fanLevel": 1, "start": "01.01.2025", "end": "01.01.2025", "intervalHours": 3, "switchOnMinutes": 30},
    "filter": {"remainingDays": 99.0, "intervalMonths": 6, "changeDue": false},
    "bypass": {"roomTemperature": 23, "minOutdoorTemperature": 13, "isOpen": false},
    "sensors": [{"kind": "Humidity", "index": 1, "value": 48, "unit": "%"}],
    "alerts": []
  },
  "lastError": null,
  "pollIntervalSeconds": 60,
  "simulated": false,
  "unitConfigurable": true
}
```

| `connection` | Meaning |
|---|---|
| `NotConfigured` | No unit address yet: search with `POST /api/v1/unit/discover`, then `PUT /api/v1/unit` |
| `Connecting` | Address set, first read still running |
| `Online` | Last read succeeded |
| `Offline` | Last read failed; `lastError` says why, `status` still holds the last good status |

Treat a status as stale when `connection` is `Offline` or `readAt` is older than about twice `pollIntervalSeconds`.
`bypass.isOpen` is `true` for open, `false` for closed, and `null` when the unit does not report a known flap state.
`heatRecoveryEfficiency` is null while extract and outdoor air differ by less than 3 K. `sensors` only lists connected
sensors. `unitConfigurable` is false in simulator mode. Alert codes are listed in
[modbus.md](modbus.md#errors-warnings-and-infos). Field meanings and units are described in the OpenAPI document and in
`src/HelioBreeze.Contracts`.

## Weekly schedule

`GET /api/v1/schedule` returns the weekly program selected on the unit. It does not indicate whether the
unit is currently in automatic mode. It requires the same device token as `/state`.

```json
{
  "profile": 3,
  "readAt": "2025-01-01T12:00:00+00:00",
  "days": [{"weekday": 1, "intervals": [{"from": "06:00", "to": "08:00", "fanLevel": 2}]}]
}
```

The abbreviated example shows one day. The response contains all seven days in order (1 = Monday,
7 = Sunday); times are local to the unit. Profiles 0–2 are standard, 3–4 are custom and 5 is off
(`days` is empty). Level 0 with a configured interval means the fans are scheduled to be off.
Unused zero-valued slots with `00:00` at both ends are omitted.

The controller reads once on startup when a password is stored, and again only when requested after
the cache expires (15 minutes by default). Concurrent reads share the cached result of a successful
refresh. Errors do not return stale or partial data. The unit's web password is entered on the web UI's
**Gerät / Unit** page (see [deployment](deployment.md#configuration)); the API cannot set or read it.
Errors use Problem Details: `409 schedule_not_configured` (no password, no unit or simulator mode),
`502 schedule_login_failed` or `protocol`, `503 unreachable` or `schedule_retry_later`, and `504 timeout`.

## Live updates

SignalR hub at `/api/v1/hub`. Pass the token as bearer header, or as `access_token` query parameter for WebSockets. The
hub sends `state` with the `ControllerState` above right after connecting and after every change (poll, command,
address change). Commands go through HTTP, not the hub.

## Commands

All commands return `200` with a `CommandOutcome` once the unit acknowledged the write and was read back:

```json
{"verification": "NotApplied", "detail": "fan_level_not_accepted", "status": { … }}
```

| `verification` | Meaning |
|---|---|
| `Confirmed` | The unit shows the requested state; `detail` is null |
| `NotApplied` | The unit acknowledged but shows something else; `detail` explains, `status` shows what it does |
| `Unverified` | Write acknowledged, read-back failed (`detail` = `readback_failed`, `status` null); the next state push shows the result |

| Endpoint | Body | Effect |
|---|---|---|
| `POST /api/v1/commands/fan-level` | `{"level": 0-4}` | Manual mode at the level; 0 switches the fans off |
| `POST /api/v1/commands/automatic` | – | Back to the unit's weekly program |
| `POST /api/v1/commands/programs/{party\|quiet}/start` | `{"durationMinutes": 5-180}` | Starts the program; stops the other one |
| `POST /api/v1/commands/programs/{party\|quiet}/stop` | – | Stops the program |
| `POST /api/v1/commands/filter/confirm-change` | – | Confirms a filter change; restarts the interval |
| `POST /api/v1/commands/filter/interval` | `{"months": 1-12}` | Sets the filter change interval |

The user interfaces offer 15, 30, 60, 120 and 180 minutes for programs (default 180); the API accepts any value in range.
Detail codes and the Modbus writes behind each command are documented in [modbus.md](modbus.md#commands).

## Unit setup

| Endpoint | Body | Result |
|---|---|---|
| `POST /api/v1/unit/discover` | – | `[{"host", "article", "softwareVersion"}]`; takes up to about a minute |
| `PUT /api/v1/unit` | `{"host": "192.0.2.24"}` | Identifies the unit, then stores and uses the address; returns the identity |

The address never changes automatically. A saved address overrides the legacy `Controller__UnitHost` fallback.
In simulator mode discovery returns the simulated unit and `PUT /api/v1/unit` returns `409 configuration_locked`.

## Errors

Errors are [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem details with a stable `code` extension:

```json
{"type": "https://github.com/dahlweid/heliobreeze/blob/main/docs/api.md#unreachable", "title": "The ventilation unit is unreachable.",
 "status": 503, "detail": "Helios unit at 192.0.2.24 is unreachable (Connection refused).", "code": "unreachable"}
```

### invalid_command

`400`. A value is outside the limits above (or an unknown program). Nothing was sent to the unit.

### unreachable

`503`. The server could not connect to the unit. Nothing was sent.

### timeout

`504`. The unit stopped answering during a request.

### protocol

`502`. The unit answered unexpectedly or with a Modbus exception.

### write_unconfirmed

`502`. Writing failed after the first request was sent: the change may or may not be applied. The server never retries;
the next state push shows what the unit does. Do not repeat the command blindly.

### not_configured

`409`. No unit address is configured yet.

### configuration_locked

`409`. The unit address cannot be changed in simulator mode.

### invalid_subnets

`500`. `Controller__DiscoverySubnets` is invalid; fix the server configuration.

### invalid_code

`400`. The pairing code is unknown, already used or expired.

### too_many_devices

`409`. 10 devices are paired already; remove one in the web UI.

`401` without body means the token is missing, unknown or revoked; the app should ask to pair again. `429` means too many
pairing attempts.
