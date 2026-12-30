# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build
# Set by the release workflow from the git tag; empty means the VersionPrefix from Directory.Build.props.
ARG VERSION=
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props HelioBreeze.slnx ./
COPY src/HelioBreeze.Contracts/ src/HelioBreeze.Contracts/
COPY src/HelioBreeze.Device/ src/HelioBreeze.Device/
COPY src/HelioBreeze.UI/ src/HelioBreeze.UI/
COPY src/HelioBreeze.Server/ src/HelioBreeze.Server/
RUN dotnet publish src/HelioBreeze.Server -c Release ${VERSION:+-p:Version=$VERSION} -o /app

COPY tools/notices/ tools/notices/
RUN dotnet run --file tools/notices/Generate.cs -- src/HelioBreeze.Server/obj/project.assets.json /app/THIRD-PARTY-NOTICES.txt

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
# Unit address and paired devices (token hashes only) live here; mounted as a volume so they survive updates.
RUN mkdir -p /app/data && chown app:app /app/data
USER app
# The server opens its ports itself (Controller__ApiPort / Controller__UiPort).
ENV ASPNETCORE_HTTP_PORTS= \
    Controller__DataDirectory=/app/data
# 8080: API and SignalR hub, the only port the Cloudflare tunnel reaches. 8081: web UI for the home network.
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "HelioBreeze.Server.dll"]
