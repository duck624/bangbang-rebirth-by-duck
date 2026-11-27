# syntax=docker/dockerfile:1.7
ARG DOTNET_SDK_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0.402
ARG DOTNET_ASPNET_IMAGE=mcr.microsoft.com/dotnet/aspnet:10.0

FROM ${DOTNET_SDK_IMAGE} AS build
WORKDIR /src

# Copy solution, SDK pin, build props, project files and lockfiles first for reproducible cached restore.
COPY global.json Directory.Build.props BangBang.sln ./
COPY src/BangBang.Domain/BangBang.Domain.csproj src/BangBang.Domain/packages.lock.json src/BangBang.Domain/
COPY src/BangBang.Contracts/BangBang.Contracts.csproj src/BangBang.Contracts/packages.lock.json src/BangBang.Contracts/
COPY src/BangBang.Application/BangBang.Application.csproj src/BangBang.Application/packages.lock.json src/BangBang.Application/
COPY src/BangBang.Infrastructure/BangBang.Infrastructure.csproj src/BangBang.Infrastructure/packages.lock.json src/BangBang.Infrastructure/
COPY src/BangBang.Server/BangBang.Server.csproj src/BangBang.Server/packages.lock.json src/BangBang.Server/
COPY tools/BangBang.Migration/BangBang.Migration.csproj tools/BangBang.Migration/packages.lock.json tools/BangBang.Migration/
COPY tests/BangBang.Checks/BangBang.Checks.csproj tests/BangBang.Checks/packages.lock.json tests/BangBang.Checks/

RUN dotnet restore BangBang.sln --locked-mode

COPY src/ src/
RUN dotnet publish src/BangBang.Server/BangBang.Server.csproj \
    -c Release \
    --no-restore \
    -o /app/server

FROM ${DOTNET_ASPNET_IMAGE} AS runtime
ARG GIT_SHA=unknown
ARG BUILD_DATE=unknown

LABEL org.opencontainers.image.title="Bang Bang Rebirth Server" \
      org.opencontainers.image.revision="${GIT_SHA}" \
      org.opencontainers.image.created="${BUILD_DATE}"

# Prepare immutable release mount points and persistent writable directory owned by non-root app user (UID 1654).
RUN mkdir -p /app/server \
             /srv/bangbang/release/client/www \
             /srv/bangbang/release/client/reference \
             /srv/bangbang/release/content \
             /srv/bangbang/persistent/keys \
    && chown -R ${APP_UID}:${APP_UID} /app /srv/bangbang \
    && chmod 700 /srv/bangbang/persistent/keys

COPY --from=build --chown=${APP_UID}:${APP_UID} /app/server /app/server
# Commit-locked runtime reference data (battle-maps-source.json, normal-shop-source.json).
COPY --chown=${APP_UID}:${APP_UID} client/reference /srv/bangbang/release/client/reference

ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    BangBang__ProjectRoot=/srv/bangbang/release \
    BangBang__ContentRoot=/srv/bangbang/release/content \
    BangBang__DataRoot=/srv/bangbang/persistent \
    urls=http://0.0.0.0:5091

WORKDIR /app/server
USER ${APP_UID}
EXPOSE 5091

# Liveness probe ONLY (never /health/ready) so transient DB outages do not cause container restart loops.
HEALTHCHECK --interval=15s --timeout=3s --start-period=20s --retries=3 \
    CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/5091 && printf 'GET /health/live HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\n\\r\\n' >&3 && grep -q '200 OK' <&3"]

ENTRYPOINT ["dotnet", "BangBang.Server.dll"]
