# App

The HelioBreeze Android app has a mobile dashboard and a home-screen widget. It talks only to the server's HTTP
API (see [api.md](api.md)) and never to the unit itself.

- **Platforms**: Android 8.0 (API 26) or newer. The iOS code is part of the project but is only built on macOS and has
  not been tested on a device.
- **Languages**: German or English, following the phone's language. Light and dark follow the system setting.
- **Project**: `src/HelioBreeze.App` (.NET MAUI Blazor Hybrid). It reuses the Razor components of
  `src/HelioBreeze.UI` and talks to the server through `src/HelioBreeze.Client`.

## Install

GitHub releases include an APK named `heliobreeze-<version>.apk`. Every CI run also uploads one as the
`android-apk` artifact.

1. Copy the APK to the phone and open it.
2. Allow the file manager or browser to install apps when Android asks.
3. Release APKs signed with the same key can update an existing HelioBreeze installation. A debug-signed APK must be
   uninstalled before installing a release signed with a different key.

## Pair

The app needs a paired server before it shows anything.

1. Open the web UI in the home network (`http://<nas>:8081`) and go to **Apps**.
2. Select **Create pairing code**.
3. Pair the app in one of these ways:
   - **Scan QR code** in the app. This needs `PUBLIC_URL` on the server (see [deployment.md](deployment.md)); the QR
     code contains the server URL and the code.
   - Scan the QR code with the phone's camera app. The link `heliobreeze://pair?…` opens the pairing screen.
   - **Enter it by hand**: your server address (e.g. `https://heliobreeze.example.com`) and the pairing code.

Confirm the server after scanning and optionally give the installation a name before pairing. The code is valid once
for 10 minutes. The installation name appears in the title bar and can be changed in Settings without pairing again.
It is stored only on the phone and does not change the phone name on the server. An unnamed connection shows
**HelioBreeze**. The app manages one active connection.

The app keeps the device token in the Android Keystore (iOS Keychain). If the device is removed in the web UI, the next
request returns `401` and the app asks to pair again. **Settings → Unpair** removes the device from the server and
forgets the token. To remove a specific pairing on the server, match the name on the server and the short device ID in
**Settings → Pairing** to the entry under **Apps**; the web UI can also expand the full ID. The app reads its pairing
from the server on start, so the pairing date also appears for pairings made with an older server once the server is
updated.

### HTTPS only

Release builds only connect over HTTPS, as Android blocks plain HTTP by default. Use the Cloudflare tunnel address, also
at home. Debug builds also allow `http://`, e.g. `http://10.0.2.2:8080` for a server on the development PC as seen from
the Android emulator.

## Use

### Screenshots

These are real Android-emulator captures of the app after pairing, in English with the light theme. Readings are
simulated, and a separate demo server supplies a fixed example weekly program for the ring. The normal simulator
does not supply a weekly schedule; with a real unit, save its web password on the controller's **Unit** page first.
Select an image to view it full size.

<p>
  <a href="images/app-overview.png"><img src="images/app-overview.png" width="240" alt="Overview: airflow diagram, air temperatures, fan speeds and heat recovery" /></a>
  <a href="images/app-schedule.png"><img src="images/app-schedule.png" width="240" alt="Scrolled overview: today's program ring with switching times and fan levels" /></a>
</p>

*Overview · Today's program (further down the same tab)*

<p>
  <a href="images/app-controls.png"><img src="images/app-controls.png" width="240" alt="Controls: fan levels, automatic mode, party mode and quiet mode" /></a>
  <a href="images/app-unit.png"><img src="images/app-unit.png" width="240" alt="Unit: model, firmware, alerts and reported operating settings" /></a>
</p>

*Controls · Unit details*

### Navigation and live data

Swipe left or right between the three tabs or tap a tab in the bottom bar. Only the content moves;
each tab keeps its own vertical scroll position. The gear in the title bar opens **Settings**.

| Page | Content |
|---|---|
| **Overview** | Four air temperatures, both fan speeds, heat recovery and humidity; today's weekly program as a 24-hour ring with the switching times, arc width and shade per fan level and a level legend (once the unit's web password is saved on the server's **Unit** page). A due filter change links to **Controls**. |
| **Controls** | Fan levels 0–4, automatic mode, party and quiet mode. Expand **Filter** to change the interval or confirm a filter replacement. |
| **Unit** | Model, software version, address, alerts, bypass, holiday mode and other reported sensors |
| **Settings** (gear) | Installation name, server, live connection, pairing identity, app version and unpairing |

Live updates arrive over SignalR while the app is open. While the connection is interrupted the app retries: the airflow
diagram shows **Connection lost**, keeps the last readings visible in gray, stops its motion, and ventilation commands
are disabled until current data is available again. When the app returns to the foreground it reads the state once.

A command takes about one to two seconds on the real unit, because the server reads the changed values back to confirm
it. Temperatures and fan speeds follow a few seconds later. The app shows whether the unit confirmed the command.

## Widget

Add the **HelioBreeze** widget from the home screen's widget list (4 × 2 cells, resizable).

It shows the fan level and mode, or the running party/quiet mode with its remaining minutes, the outdoor and supply air
temperature, and the age of the data. Buttons:

| Button | Command |
|---|---|
| **−** | One fan level down (disabled at level 0) |
| **+** | One fan level up (disabled at level 4) |
| **Party** | Party mode for 180 minutes |

Tapping the rest of the widget opens the app. While a command runs, the age is replaced by "…"; afterwards the widget
shows the confirmed state or the error.

The widget works without the app running: it uses the stored pairing and calls the HTTP API directly (no live
connection). It refreshes every 30 minutes (the shortest interval Android allows), after every button press and
whenever the open app receives a new state.

## Build

Requirements:

- .NET 11 SDK pinned in [global.json](../global.json), with the MAUI Android workload:
  `dotnet workload install maui-android --version 11.0.101.2`
- JDK 21, as used in CI
- Android SDK targeting API 37; the build can install the required packages. The APK still supports Android API 26 and later.

```powershell
dotnet build src/HelioBreeze.App -f net11.0-android -t:InstallAndroidDependencies `
  -p:AcceptAndroidSDKLicenses=True -p:AndroidSdkDirectory=<sdk> -p:JavaSdkDirectory=<jdk>
```

Build the APK:

```powershell
dotnet publish src/HelioBreeze.App -f net11.0-android -c Release -o apk
```

`apk/de.dahlweid.heliobreeze-Signed.apk` is the installable file.

The app is not part of `HelioBreeze.slnx`, so building and testing the server does not need the MAUI workload.
CI builds it in a separate job.

### Signing

Local builds and APKs from the regular CI workflow use the build machine's debug key. Use the APK attached to the GitHub
Release for in-place updates. The release workflow requires the permanent key and verifies the APK's signer before
publishing. Keep using the existing release keystore and alias; changing the app ID does not require a new key.

Only for a new signing setup, create a keystore outside the checkout and export its public certificate in DER format:

```powershell
keytool -genkeypair -keystore heliobreeze-release.p12 -storetype PKCS12 -alias heliobreeze -keyalg RSA -keysize 4096 -validity 10000
keytool -exportcert -keystore heliobreeze-release.p12 -alias heliobreeze -file heliobreeze-release.cer
(Get-FileHash heliobreeze-release.cer -Algorithm SHA256).Hash.ToLowerInvariant()
```

Store the signing credentials as GitHub Actions repository secrets:

| Secret | Value |
|---|---|
| `ANDROID_KEYSTORE` | The `.p12` file, Base64-encoded |
| `ANDROID_KEYSTORE_PASSWORD` | Keystore and key password |
| `ANDROID_KEY_ALIAS` | Existing key alias, or `heliobreeze` for the new setup above |

Set the repository Actions variable `ANDROID_SIGNER_SHA256` to the lowercase SHA-256 hash printed above. The hash is
public; the keystore and its password are not. Keep a secure backup of both outside GitHub. Restore the same key when
recovering the signing configuration: a newly generated key cannot update existing installations.

The release workflow also sets the version name to the git tag and the version code to the workflow run number plus
100, so each release counts as an update. The offset keeps new releases above the version codes of earlier builds.

### iOS

On macOS with Xcode 27.3 selected, install the MAUI iOS workload (`dotnet workload install maui-ios --version 11.0.101.2`)
in addition to the Android workload. Build with `dotnet build src/HelioBreeze.App -f net11.0-ios`.
The scene delegate handles `heliobreeze` pairing links both on launch and while the app is running.
There is no iOS widget.
