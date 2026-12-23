# Modbus interface of the Helios KWL (easyControls)

This document describes how the controller talks to the ventilation unit, which variables it uses and how commands are
verified. Only the server does this; the web UI uses the server internally and the app uses the [HTTP API](api.md).

This page describes the project's implementation, not a device register reference. See the
[Helios download catalogue](https://www.easycontrols.net/de/component/jdownloads/category/4-software?rCH=-2)
for document **82269**, "Modbus Gateway TCP/IP – easyControls" (September 2016, chapter 4).
Behaviour marked *verified* was observed on a KWL EC 500W R with software 2.27.

## Requirements

- easyControls software **2.01 or newer**.
- Modbus TCP enabled in the easyControls web interface.
- The server can reach the unit on TCP port **502**. Keep this port out of router port forwards and never route it
  through the Cloudflare tunnel: Modbus has no authentication.
- **Only one Modbus client at a time.** The controller keeps each request pair together on one connection.
  It cannot coordinate with other clients. To avoid timeouts or inconsistent readings, disable other Modbus
  integrations for this unit before starting the controller.

## Protocol

easyControls uses standard Modbus TCP frames, but transports variables as ASCII text instead of numeric registers.

| | |
|---|---|
| Port | 502 |
| Unit id | 180 (always) |
| Register type | Holding registers only; others answer `ILLEGAL_DATA_ADDRESS` |
| Start register | 1 (protocol address 0) for every request |
| Text encoding | Printable ASCII, NUL-terminated, padded to whole 16-bit registers (high byte first) |

### Reading a variable

Reading is a pair of requests on the same connection:

1. **Write multiple registers** (function 16) with the variable name, e.g. `v00104\0` (4 registers).
2. **Read holding registers** (function 3). The unit answers `v00104=10.0`, padded with NUL bytes.

The controller always reads 20 registers (40 bytes) to accommodate the variables it queries, including the
terminator and padding. Requesting fewer than 4 registers makes the unit answer `ILLEGAL_DATA_ADDRESS`.

Example, reading the outdoor temperature (transaction ids 1 and 2):

```text
→ 00 01 00 00 00 0F B4 | 10 00 00 00 04 08 76 30 30 31 30 34 00 00     write "v00104\0"
← 00 01 00 00 00 06 B4 | 10 00 00 00 04                                acknowledged
→ 00 02 00 00 00 06 B4 | 03 00 00 00 14                                read 20 registers
← 00 02 00 00 00 2B B4 | 03 28 76 30 30 31 30 34 3D 31 30 2E 30 00 …   "v00104=10.0"
```

### Writing a variable

One write-multiple-registers request with the assignment, e.g. `v00102=3\0`. The acknowledgement only means that the
unit received the text; whether it applied the value shows when reading it back.

### Sessions in the controller

- Each read or write call opens one TCP connection, runs all its requests and closes it.
- Calls are serialized per unit: a read pair is never interleaved with another request.
- Each connect and each request has a timeout (5 s by default).
- A complete status read is about 60 variables, i.e. 120 requests, and takes roughly 10–15 seconds on a real unit.
  The server therefore polls in the background and serves the last status from memory.

## Variables used by the controller

The [variable definitions](../src/HelioBreeze.Device/HeliosVariables.cs) list the identifiers queried by the
controller. The [status mapper](../src/HelioBreeze.Device/HeliosStatusMapper.cs) converts these values to
[API state](api.md#state), omitting missing temperature and sensor values.
Holiday settings and bypass thresholds are read-only. The [weekly schedule](api.md#weekly-schedule) is read separately
from the unit's web interface, not over Modbus.

### Filter

The controller resets the filter timer by writing `v01034=1` over Modbus. This was *verified* on firmware 2.27.
The filter change setting `v01031` in chapter 4 is separate from the reset command.
The [Helios IP-Symcon reset function](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L3105-L3116)
sends `v01034` together with `v01033` over HTTP. The controller only writes `v01034` for a reset.

The controller displays the remaining time in days and accepts intervals of 1–12 months to keep reminders enabled.

### Bypass (read only in the controller)

The controller reads the bypass flap state from `v02119`. The [Helios IP-Symcon bypass function](https://github.com/helios-ventilatoren/symcon-kwl-easycontrols/blob/0e78ebcd1da000215fccb884f607b3135e3a5abc/Helios/module.php#L2793-L2802)
reads it as a Boolean. The [ioBroker easyControls adapter](https://github.com/iobroker-community-adapters/ioBroker.helios/blob/3c2bc3919ec619cb23f90cadaba320790533762e/datapoints.js#L2023-L2030)
identifies it as read-only. On firmware 2.27, `0` matched the closed state shown by the unit’s web UI.
An unsupported or unrecognized value leaves the state unknown, not closed.

### Errors, warnings and infos

The [status mapper](../src/HelioBreeze.Device/HeliosStatusMapper.cs) converts device flags to stable API alert
codes. For example, `filter_change_due` is also used to verify a filter timer reset. Check the unit's log when the
controller reports a generic `error_n` code.

## Derived values

**Heat recovery efficiency** is the supply-side temperature efficiency:
(supply − outdoor) ÷ (extract − outdoor) × 100, rounded to whole percent. It is omitted while extract and outdoor air differ
by less than 3 K. Values close to or above 100 % are possible: fan heat and sensor tolerances also warm the supply air.

## Commands

Every command is validated first; values outside the ranges below are rejected without contacting the unit. The writes
of a command go out in one session in the order shown. Afterwards the controller reads back only the variables the
command affects (mode, fan level and program state, or the filter values) and compares them with the request. That takes
about one second instead of the 10–15 seconds of a full status. Values it did not read (temperatures, fan speeds) come
from the previous status until the full read that the controller starts right after the command. Only when no status
has been read yet does it read the full status.

| Command | Writes | Confirmed when |
|---|---|---|
| Fan level *n* (0–4) | `v00101=1`, `v00102=n` | manual mode and fan level *n*; while a program runs, manual mode suffices |
| Automatic mode | `v00101=0` | automatic mode |
| Start party for *m* min (5–180) | `v00099=0`, `v00091=m`, `v00094=1` | party active |
| Start quiet for *m* min (5–180) | `v00094=0`, `v00096=m`, `v00099=1` | quiet active |
| Stop party / quiet | `v00094=0` / `v00099=0` | program not active |
| Confirm filter change | `v01034=1` | no `filter_change_due` and remaining life > 0 |
| Filter interval *n* (1–12) | `v01032=n` | interval reads *n* |

Outcomes:

- **Confirmed** – the unit shows the requested state.
- **Not applied** – the unit acknowledged but shows something else, with a code: `fan_level_not_accepted` (e.g. the unit
  enforces a minimum fan level), `mode_not_accepted`, `program_not_started`, `program_still_running`,
  `filter_change_still_due`, `filter_interval_not_accepted`.
- **Unverified** (`readback_failed`) – the write was acknowledged, but reading back failed.

Errors:

| Kind | Meaning | Was anything written? |
|---|---|---|
| `InvalidCommand` | Outside the limits above | No |
| `Unreachable` | No TCP connection | No |
| `WriteUnconfirmed` | Connection lost, timeout or Modbus exception after the first write request | Possibly |
| `Timeout` / `Protocol` | Reading failed | – |

Writes are never retried automatically, because the unit may already have applied them. Commands are serialized, so
the read-back of one command never shows the effect of another one.

## Finding the unit

The search probes every address of the given subnets (at most /22 each) for an open port 502. Because reading over
the easyControls dialect starts with a register write, the controller only sends Modbus requests to addresses whose
web server answers with an HTTP `Server` header containing `easyControls`; inverters, heat pumps and other Modbus devices
never receive a request. Each candidate is identified by reading `v00000` and `v01101`.

In Docker, the container only sees its bridge network. The server therefore derives the home subnet from the host's LAN
address or uses configured subnets (see [deployment](deployment.md#configuration)).

## Simulator

`SimulatedEasyControls` is an in-memory unit with the values of a KWL EC 500W R. It reacts to writes like the real unit
(fan percentage and speeds follow the level, starting one program stops the other, programs count down, the filter reset
restarts the interval) and rejects out-of-range values with Modbus exception 3. Tests run the real Modbus client against
it through a TCP fake; the server can use it as a demo mode without any unit.
