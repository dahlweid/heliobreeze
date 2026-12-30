# HelioBreeze

HelioBreeze is an independent controller for compatible Helios KWL ventilation units. Monitor and control a unit from
a browser or an Android app. A self-hosted controller runs on your home network and provides a web dashboard and an
HTTP API. The Android app connects to the controller,
not directly to the ventilation unit.

This is an independent project. It is not affiliated with or endorsed by Helios Ventilatoren.

[Releases](https://github.com/dahlweid/heliobreeze/releases) · [Deployment guide](docs/deployment.md) ·
[Android setup](docs/app.md) · [Try without hardware](#try-without-hardware)

## App preview

The Android app after pairing: live airflow and temperatures, today's ventilation program, and fan controls.
Select a screenshot to view it full size.

<p>
  <a href="docs/images/app-overview.png"><img src="docs/images/app-overview.png" width="240" alt="Android overview with the airflow diagram, four air temperatures, fan speeds and heat recovery" /></a>
  <a href="docs/images/app-schedule.png"><img src="docs/images/app-schedule.png" width="240" alt="Today's ventilation program as a 24-hour ring with switching times and a fan-level legend" /></a>
  <a href="docs/images/app-controls.png"><img src="docs/images/app-controls.png" width="240" alt="Android controls for fan levels, automatic mode, party mode and quiet mode" /></a>
</p>

*Overview · Today's program (scrolled overview) · Controls*

The screenshots were captured in the Android emulator with simulated readings and a fixed example schedule from a
separate demo server.
The normal [simulator](#try-without-hardware) does not supply a weekly schedule; on a real unit, configure its web
password on the controller to show the program. See [the app guide](docs/app.md#screenshots) for unit details.

## What you can do

- **Monitor the unit:** See live temperatures, fan speeds, heat recovery, filter status, sensors and alerts. The
  app keeps the last readings visible if it loses its connection.
- **Control ventilation:** Set the fan level, switch to automatic mode, start party or quiet mode, and manage the
  filter reminder. The controller reads the affected values back from the unit to verify the change.
- **See today's schedule:** View the planned switching times in the browser or Android app after configuring the
  unit's web password on the controller. Edit the weekly program, holiday settings and bypass settings on the unit.
- **Use the Android widget:** Adjust the fan level or start party mode without opening the app. Both interfaces
  support English and German, with light and dark themes.

## Compatibility

| Component | Requirements |
|---|---|
| Ventilation unit | Helios KWL with easyControls 2.x and Modbus TCP enabled. Tested on **KWL EC 500W R**, firmware **2.27**. Other models and firmware are not verified; this is not an easyControls 3.0 Modbus RTU client. |
| Controller | A host with LAN access to the unit on TCP port `502`. The release container targets `linux/amd64`. Run only one Modbus client against the unit at a time. |
| Android app | Android 8.0 or newer; install the APK from GitHub Releases. Release builds require HTTPS to reach the controller's API. There is no supported iOS release. |

## Install

1. **Start the controller.** Follow the [deployment guide](docs/deployment.md) to use the `docker-compose.yml`
   from the release. Set `LAN_BIND` to the host's LAN IP. Leave `PUBLIC_URL` empty for a web-only setup without a tunnel.
2. **Connect the ventilation unit.** Open `http://<host-lan-ip>:8081` from your home network. On **Unit**, search
   for the unit or enter its address. Confirm that live readings appear before using the controls.
3. **Pair Android (optional).** Set up an [HTTPS endpoint for the API](docs/deployment.md#cloudflare-tunnel),
   download the matching APK from [Releases](https://github.com/dahlweid/heliobreeze/releases), and
   create a pairing code under **Apps** in the web dashboard. See [Android setup](docs/app.md#pair).

> **Keep the web dashboard on a trusted LAN.** It has no login. Never expose the dashboard or the ventilation unit
> to the internet. If you use a tunnel, point it only at the API on port `8080`, not the dashboard on port `8081`.

## Try without hardware

Run the controller against its built-in simulator to try the dashboard without connecting a ventilation unit.
From the repository root, with the .NET 11 SDK version pinned in [global.json](global.json) installed:

```sh
Controller__Simulator=true ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/HelioBreeze.Server
```

On PowerShell:

```powershell
$env:Controller__Simulator = 'true'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/HelioBreeze.Server
```

Open [localhost:8081](http://localhost:8081). The demo simulates live readings and commands, not the weekly schedule.

## Documentation and development

- [Deployment and troubleshooting](docs/deployment.md) · [Android app and builds](docs/app.md) ·
  [Real-device checklist](docs/acceptance.md)
- [HTTP API](docs/api.md) · [Modbus implementation](docs/modbus.md) ·
  [Weekly schedule investigation](docs/modbus-schedule.md) · [Migrating a home MCP integration](docs/mcp-migration.md)

Run `dotnet test HelioBreeze.slnx` to test the controller, API and shared UI without hardware. The MAUI app
is built separately; see the [Android build instructions](docs/app.md#build).
When updating `global.json`, keep the SDK image tag in the [Dockerfile](Dockerfile) in sync with the SDK version.

Manage NuGet versions in [Directory.Packages.props](Directory.Packages.props) and keep package references
in the projects that use them. Dependabot scans both `src` and `tests`, including the MAUI app outside the solution.

When opening an [issue](https://github.com/dahlweid/heliobreeze/issues), include the project version, unit
model, firmware version and steps to reproduce. Remove passwords, tokens and real hostnames from logs before posting.
Follow the [security policy](SECURITY.md) for security reports instead of opening a public issue.

## License

HelioBreeze is licensed under the [MIT License](LICENSE). Dependencies retain their own licenses.
See [third-party notices](THIRD-PARTY-NOTICES.md) for package attribution and build instructions.
