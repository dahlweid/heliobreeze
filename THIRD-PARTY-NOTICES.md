# Third-party notices

HelioBreeze's MIT license covers the project code. It grants no rights to third-party trademarks.
The release builds collect dependency notices from the NuGet packages restored for each target.

| Distribution | Notice file |
| --- | --- |
| Android APK | `assets/THIRD-PARTY-NOTICES.txt` inside the ZIP archive |
| Controller image | `/app/THIRD-PARTY-NOTICES.txt` |

## Direct dependencies

| NuGet package | Version reviewed | Package license | Attribution |
| --- | --- | --- | --- |
| [Microsoft.AspNetCore.Components.WebView.Maui](https://www.nuget.org/packages/Microsoft.AspNetCore.Components.WebView.Maui/11.0.20) | 11.0.20 | MIT | Microsoft Corporation |
| [Microsoft.Maui.Controls](https://www.nuget.org/packages/Microsoft.Maui.Controls/11.0.20) | 11.0.20 | MIT | Microsoft Corporation |
| [ZXing.Net.Maui.Controls](https://www.nuget.org/packages/ZXing.Net.Maui.Controls/0.10.4) | 0.10.4 | MIT | Redth |
| [Microsoft.AspNetCore.SignalR.Client](https://www.nuget.org/packages/Microsoft.AspNetCore.SignalR.Client/11.0.1) | 11.0.1 | MIT | Microsoft Corporation |
| [Microsoft.AspNetCore.OpenApi](https://www.nuget.org/packages/Microsoft.AspNetCore.OpenApi/11.0.1) | 11.0.1 | MIT | Microsoft Corporation |
| [Net.Codecrete.QrCodeGenerator](https://www.nuget.org/packages/Net.Codecrete.QrCodeGenerator/3.2.1) | 3.2.1 | MIT | Manuel Bleichenbacher |
| [Microsoft.AspNetCore.Components.Web](https://www.nuget.org/packages/Microsoft.AspNetCore.Components.Web/11.0.1) | 11.0.1 | MIT | Microsoft Corporation |

The generated reports include indirect and build-time packages. For example, ZXing.Net.Maui.Controls
pulls in ZXing.Net (Apache-2.0). The Android bindings include MIT and Apache-2.0 terms, with additional
BSD terms for Glide and Camera.Core. The generator preserves package-supplied notice files and groups
identical texts. It stops on unrecognized license expressions so a maintainer can review them.

## Reproducing the reports

Run from the repository root with the .NET 11 SDK pinned in `global.json`. The Dockerfile generates the controller
report during the image build. For a local Android distribution, install the MAUI Android workload and Android SDK, then run:

```sh
dotnet restore src/HelioBreeze.App -p:Configuration=Release
dotnet run --file tools/notices/Generate.cs -- src/HelioBreeze.App/obj/project.assets.json src/HelioBreeze.App/obj/THIRD-PARTY-NOTICES.txt
dotnet publish src/HelioBreeze.App -f net11.0-android -c Release -o apk
```

Regenerate after each restore that changes packages. The Android CI and release jobs compare the embedded
file with the generated report. An IDE build can omit the file if the generator has not run.
For a standalone controller publish, run the following after publishing to an existing directory named `out`:

```sh
dotnet run --file tools/notices/Generate.cs -- src/HelioBreeze.Server/obj/project.assets.json out/THIRD-PARTY-NOTICES.txt
```

## Source texts and review scope

The generator uses the [.NET MIT license](tools/notices/MIT.txt) from SDK 10.0.405 and
[Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0.txt).
Supplemental upstream texts come from [QR Code Generator](https://github.com/manuelbl/QrCodeGenerator/blob/6d9546ee4c8fd514e9aa4a5a65ea7133ab9c19e4/LICENSE),
[Glide 4.16.0](https://github.com/bumptech/glide/blob/v4.16.0/LICENSE) and
[libyuv](https://chromium.googlesource.com/libyuv/libyuv/+/refs/heads/main/LICENSE).

When updating packages, review the resolved versions, upstream attributions and any embedded native
components. The inventory covers the application NuGet graphs and root-level package notices.
Review runtime packs, nested archives, base image OS packages and separately distributed software
such as cloudflared independently. Preserve their existing notices. Test-only projects are outside these builds.
