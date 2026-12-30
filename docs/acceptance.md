# Acceptance on the real unit

Checklist for testing a KWL EC 500W R. The automated tests run against the Modbus simulator; this list covers what
only the real unit can show.

**Before you start:** the controller must be the only Modbus client. Stop or disable the Helios provider of the home MCP
server (see [mcp-migration.md](mcp-migration.md)); two clients interleave their requests and read wrong values.

Write a date and ✅/❌ next to each step. Commands take 10–15 s on the real unit, because the controller reads each value
back.

## Read-only checks

With the server and unit on the same LAN, check the following without sending commands:

| Check | Expected |
|---|---|
| Connection | Web UI shows **Verbunden** |
| Identity | Unit page shows the model and software version |
| Temperatures | Four plausible air temperatures |
| Fans | Both speeds are shown |
| Fan level | Level and percent match the control panel |
| Party / quiet | Reported modes and presets match the unit's configuration |
| Filter | Days left and interval match the unit's web interface |
| Holiday, bypass | Reported modes, thresholds and flap state match the unit |
| Sensors, alerts | Connected sensors and active alerts match the unit |
| Recovery | Typically 70–100%; values slightly above 100% are possible (see [troubleshooting](deployment.md#troubleshooting)) |

On the deployment host:

- [ ] After a .NET upgrade, start the new image on the NAS in simulator mode and check `/healthz` and the LAN dashboard
      before deploying it with access to the real unit.
- [ ] Network search on the **Gerät** page finds the unit. Select it and confirm that the saved selection survives a restart.
- [ ] After 2 minutes the age next to the connection state stays below 2 minutes (polling runs).
- [ ] Switch the unit off or pull its network cable: the state turns **Offline** within a minute, the dashboard keeps
      the last values and marks them as stale; after reconnecting it returns to **Verbunden** by itself.

## Commands

Use the web UI first, then repeat a few steps in the app. Note the message shown after each command.

- [ ] Fan level 0, 1, 2, 3, 4: the control panel shows the same level; the dashboard reports **Erledigt**.
- [ ] Fan level 0: the fans stop. Check that the unit allows it (some firmware keeps level 1 as minimum; the controller
      then reports that the level was not accepted).
- [ ] **Automatik**: the mode chip turns to automatic; the level follows the weekly program.
- [ ] Party 15 min: starts, remaining minutes count down, the level is the party level. **Stop** ends it.
- [ ] Party while quiet is running: quiet stops.
- [ ] Quiet 15 min, then stop.
- [ ] Filter interval: change it (e.g. 6 → 5 months), check in the unit's web interface, change it back.
- [ ] **Filter gewechselt** only when the filter was actually changed: days left restart from the interval.

## Local web layout

- [ ] Party and Quiet appear in separate cards. Cards in the same row are equally tall; narrow screens stack them without extra vertical space.
- [ ] With a weekly program available, the ring shows today's switching times and the current time. In manual mode it is marked as automatic only.

## App

- [ ] On Android, install the new release APK over the previous release and check that pairing is retained.
- [ ] Pair with the in-app QR scanner (needs `PUBLIC_URL`), via the system camera link with the app closed and already open, and by hand.
- [ ] The phone appears under **Apps** in the web UI; removing it there sends the app back to pairing.
- [ ] Fan level, party and filter commands from the app, over mobile data (through the tunnel).
- [ ] Live updates: change the level in the web UI; the app follows within a second.
- [ ] Airplane mode on and off: the pill shows the interruption; the app reconnects by itself.
- [ ] Widget: −, + and Party; the widget shows the new state after 10–15 s, also when the app was closed.
- [ ] Dark mode and English phone language.
- [ ] With the unit's web password configured, compare today's plotted switching times and fan levels with the unit's
      selected program in both the web UI and app.

## Security

- [ ] Your tunnel URL returns `404` at `/` and `401` at `/api/v1/state` without a token.
- [ ] The web UI is not reachable through the tunnel.
- [ ] Ports 502 and 80 of the unit are not forwarded on the router.
