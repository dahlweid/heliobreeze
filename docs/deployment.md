# Deployment

The server runs as a Docker container on the NAS (Synology DS423+, x64), optionally next to a `cloudflared` container.
The app reaches the API through the Cloudflare tunnel; other services on the NAS (e.g. the home MCP server) reach it on
the internal Docker network `heliobreeze-api`. The web UI is only reachable in the home network.

The .NET 11 controller image requires an x86-64-v2 or newer CPU. Check the image on the target NAS before upgrading
the running controller; see the [real-device checklist](acceptance.md).

```text
Phone ──https──▶ Cloudflare ──tunnel──▶ cloudflared ──http──▶ controller:8080 (API, hub)
home-mcp ───────────── heliobreeze-api network ──────────http──▶ heliobreeze-controller:8080 (API)
Browser (LAN) ─────────────────────────http──────────────────▶ NAS-IP:8081 (web UI, no login)
                                                               controller ──Modbus TCP 502──▶ KWL
```

**Run exactly one controller.** It is the only Modbus client of the unit; a second instance would interleave requests
with the first. The compose file uses fixed container names (`heliobreeze-controller`, `heliobreeze-cloudflared`) to
prevent a second HelioBreeze instance.

## Before the first start

1. **Switch off other Modbus clients of the unit**, e.g. the Helios provider of the home MCP server. Two clients
   interleave requests and cause timeouts. See [mcp-migration.md](mcp-migration.md).
2. Make sure Modbus TCP is enabled in the easyControls configuration and the NAS can reach the unit on port 502.

## Cloudflare tunnel

1. Cloudflare Zero Trust → **Networks → Tunnels → Create a tunnel** → type *Cloudflared*, name e.g. `heliobreeze`.
2. Copy the token from the shown Docker command (the long string after `--token`).
3. **Public hostname**: choose your own hostname (e.g. `heliobreeze.example.com`) → service `HTTP` → `controller:8080`.
   Set `PUBLIC_URL` to that HTTPS URL. Never add a hostname for port 8081 or for the unit itself.

The server authenticates every API request with a device token. Cloudflare Access is not used, because it would get in
the way of the app.

## Compose file

Every GitHub release has the asset `docker-compose.yml`. Its `CONTROLLER_IMAGE` defaults to the image of the same
release, so file and image always match. `deploy/docker-compose.yml` in the repository defaults to `:latest`.

The file declares:

- service `controller` (container `heliobreeze-controller`) on the project's default network and on `heliobreeze-api`
  with the alias `heliobreeze-controller`;
- service `cloudflared` (container `heliobreeze-cloudflared`) in the profile `app-tunnel`, so it only starts
  with `COMPOSE_PROFILES=app-tunnel` and a tunnel token;
- network `heliobreeze-api` (`name: heliobreeze-api`, `internal: true`, no internet access). Other services only reference it;
  they must not declare it again;
- volume `controller-data` with the fixed name `heliobreeze_controller-data`.

It has no bind mounts and no `env_file`; all settings are variables (see [Configuration](#configuration)).

### Including in an existing Compose project

If you include the release file in an existing Compose project, run the controller **only** from that project.
Copy `deploy/.env.example` to the path used by `env_file` and set `LAN_BIND` to the NAS's LAN IP.
For example, the variables can live in `/opt/heliobreeze/.env`:

```yaml
# /opt/home-automation/docker-compose.yml
include:
  - path: /opt/heliobreeze/docker-compose.yml
    project_directory: /opt/heliobreeze
    env_file: /opt/heliobreeze/.env

services:
  home-mcp:
    networks: [default, heliobreeze-api]   # reference only, do not declare heliobreeze-api here
```

Never run `docker compose up` in `/opt/heliobreeze` itself: that would be a second project with the same
containers. To update, replace `/opt/heliobreeze/docker-compose.yml` with the asset of the new release
and run `sudo docker compose pull && sudo docker compose up -d` from the parent project directory.

Download the asset with `gh release download <version> -R dahlweid/heliobreeze -p docker-compose.yml --clobber`.
While the repository is private, the client needs authenticated access.

### Standalone

Elsewhere the file also runs on its own, in a folder such as `/volume1/docker/heliobreeze`:

```sh
gh release download <version> -R dahlweid/heliobreeze -p docker-compose.yml
gh api -H 'Accept: application/vnd.github.raw+json' \
  'repos/dahlweid/heliobreeze/contents/deploy/.env.example?ref=<version>' > .env
# Edit .env: set LAN_BIND to the NAS's LAN IP. For a tunnel, also set PUBLIC_URL,
# COMPOSE_PROFILES=app-tunnel, and CLOUDFLARE_TUNNEL_TOKEN.
sudo docker compose up -d
```

With Synology Container Manager: **Project → Create**, choose the folder, use the existing `docker-compose.yml`.

If the GHCR package is private, log in with `docker login ghcr.io` using a GitHub token with `read:packages`.
Package visibility is separate from repository visibility.

## Web UI

Open `http://<NAS-IP>:8081` in the home network. It follows the system's light or dark mode and the browser language
(German, otherwise English).

- **Übersicht / Overview** – air flow with the four temperatures, fan speeds and heat recovery; fan level 0–4 and
  automatic mode; party and quiet program (15 min to 3 h, preset 3 h); filter: days left, confirm a change, interval
  1–12 months; today's weekly program as a 24-hour bar with color-coded planned fan levels, a legend and a current-time
  marker (only once the unit's web password is stored); holiday, bypass state and thresholds, and sensors as read-only
  values; alerts of the unit. A command keeps the controls disabled until the changed values were read back (about
  one to two seconds on the real unit) and then reports whether the unit took the change; temperatures and fan speeds
  follow with the next full read a few seconds later.
- **Gerät / Unit** – set up or change the unit directly in the web UI. Search the home network and select the unit, or
  enter its IP address or hostname. The controller verifies and saves the selection. The demo uses a simulated unit.
  Below, enter the unit's web password to enable the [weekly schedule](api.md#weekly-schedule). The controller
  checks it by reading the schedule, stores it only if that works, and never shows it again.
- **Apps** – create a pairing code (QR code and typeable code, valid once for 10 minutes), list paired phones and remove
  them. Without `PUBLIC_URL` there is no QR code. Installing and pairing the app: [app.md](app.md).
- **Protokoll / Log** – the last 1000 log entries of the server, newest first and updated live: commands with their
  duration and outcome, read failures, pairings. Filter by area, level and text, or pause the view. Debug entries
  include how long each full status read took. The log is kept in memory only and starts over after a restart;
  `docker logs heliobreeze-controller` shows the console log (information and above).

The dashboard title shows the unit model and software version. The bypass card highlights the upper route in blue
when the unit reports the flap open, and the route through the heat exchanger when it reports it closed. If no state
is available, both routes stay neutral. The card also shows the temperature thresholds. The sensor card uses a 0–100 %
scale for humidity. The unit address remains on the **Gerät / Unit** page.

## Configuration

Set in `.env`; the compose file maps them to `Controller__…` environment variables.

| `.env` | Server setting | Default | Meaning |
|---|---|---|---|
| `LAN_BIND` | `Controller__HostAddress` | – (required) | NAS LAN IP: web UI binding and subnet for the network search |
| `COMPOSE_PROFILES` | – | – | `app-tunnel` starts `cloudflared` |
| `CLOUDFLARE_TUNNEL_TOKEN` | – | – | Tunnel token for `cloudflared`; required with `app-tunnel` |
| `CONTROLLER_IMAGE` | – | image of the release | Override the controller image |
| `PUBLIC_URL` | `Controller__PublicUrl` | empty | Your tunnel URL; encoded in the pairing QR code. Set it explicitly for existing deployments that relied on the old Compose default. |
| `UI_PORT` | – | `8081` | Published port of the web UI |
| `DISCOVERY_SUBNETS` | `Controller__DiscoverySubnets` | /24 of `LAN_BIND` | Subnets to search, e.g. an IoT VLAN |
| `POLL_INTERVAL` | `Controller__PollInterval` | `00:01:00` | How often the unit is read |
| `HELIOBREEZE_SCHEDULE_MAX_AGE` | `Controller__ScheduleMaxAge` | `00:15:00` | How long the weekly schedule is cached; must be positive |
| `SIMULATOR` | `Controller__Simulator` | `false` | Simulated unit instead of the real one |

The weekly schedule is opt-in: enter the unit's web password on the **Gerät / Unit** page. The controller stores it
in `schedule.json` in the data volume (readable by the container user only) and sends it after the selected unit's
web server reports the expected easyControls identifier. That identifier does not authenticate the device, and plain
HTTP does not encrypt the password. Use a trusted local address and network; do not forward or tunnel the unit's web port.
Leave the schedule feature unconfigured if the path to the unit is not trusted. The password is not part of the image
and is never returned by the web UI or API. After a rejected login the controller stops trying until the password is
entered again.

Further settings (normally unchanged): `Controller__ModbusPort` (502), `Controller__RequestTimeout` (`00:00:05`),
`Controller__PairingCodeLifetime` (`00:10:00`), `Controller__MaxPairedDevices` (10), `Controller__ApiPort` (8080),
`Controller__UiPort` (8081).

No unit address is required in `.env`. On an existing deployment, `HELIOBREEZE_HOST` (`Controller__UnitHost`) is only a
fallback until an address is saved in **Gerät / Unit**. The saved address then takes priority, including after a restart.

## Data

The volume `heliobreeze_controller-data` (`/app/data`) holds:

- `unit.json` – the unit address chosen in the web UI or app.
- `devices.json` – paired devices with the SHA-256 hash of their token (no usable credentials).
- `schedule.json` – the unit's web password, if configured.

Back it up with the NAS's usual backup if you want to keep pairings across a reinstall.

## Updates

Download the `docker-compose.yml` asset of the new release (see [Compose file](#compose-file)), then in the project
folder (or the parent Compose project directory if included):

```sh
sudo docker compose pull && sudo docker compose up -d
```

After merging all release changes, fetch `origin/main` and tag that commit, not a feature branch.
`.github/workflows/release.yml` rejects tags outside `main`'s history before building the image
`ghcr.io/dahlweid/heliobreeze:<version>`, the APK and the pinned `docker-compose.yml`.

```sh
git fetch origin main
git tag -a <version> origin/main -m "Release <version>"
git push origin refs/tags/<version>
```

## Security

- Port 8080 is not published; only `cloudflared` and services on the internal network `heliobreeze-api` reach it, and on that
  port the server only serves `/api`, `/openapi` and `/healthz`. Every API request needs a device token.
- Port 8081 has no login. It is bound to the NAS's LAN address, and the server additionally refuses requests from
  non-private addresses. Do not forward it in the router or through the tunnel.
- Port 502 of the unit must never be reachable from the internet: Modbus has no authentication.

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| State `NotConfigured` | No address yet: search or enter it in the web UI or app. |
| State `Offline`, `unreachable` | Wrong address, unit off, or firewall. From the NAS: `nc -vz <unit-ip> 502`. |
| State `Offline`, `timeout` | Modbus TCP disabled, or another Modbus client keeps the unit busy. |
| Search finds nothing | Unit in another subnet: set `DISCOVERY_SUBNETS`. |
| App: `401` | Device was removed in the web UI; pair again. |
| Tunnel shows `502 Bad Gateway` | Public hostname does not point to `controller:8080`, or the controller is not running. |
| Values jump or a read fails now and then | Another Modbus client is active (e.g. the home MCP server); switch it off. |
| Recovery shows slightly above 100 % | Expected: fan heat and sensor tolerances warm the supply air. It is hidden when extract and outdoor air are too close. |
| Command reports "not accepted" | The unit read back a different value, e.g. because a minimum fan level is set on the unit. |
| Command takes more than a few seconds | Normal only for the very first command after a start (full read-back). Otherwise check the log page for timeouts. |
| `container name "/heliobreeze-controller" is already in use` | A controller is already running, e.g. from another compose project. Stop that one; never run two. |
| App: "disconnected – reconnecting …" | Live connection lost (network change, tunnel restart). The app retries by itself and shows the last state with its age. |
| App cannot reach `http://…` | Release builds need HTTPS; use the tunnel address. |
| APK update fails with a signature conflict | The new APK was signed with another key; uninstall, install, pair again. See [app.md](app.md#signing). |
| Widget does not update | Android updates widgets at most every 30 min; tap a button or open the app. Battery saver may delay it further. |
| Widget shows "Pair with the server" | The app is not paired or the token was revoked; open the app. |
