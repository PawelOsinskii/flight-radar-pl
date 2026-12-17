# Flight Radar in one container: the API (ASP.NET Core) serving the built page from wwwroot – for Google Cloud Run.
# Secrets (ConnectionStrings__Db, Travelpayouts__Token, Partners__Booking) come only as environment variables at run time.

FROM node:22-bookworm-slim AS web
WORKDIR /build/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
# vite writes to ../src/Api/wwwroot
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /build
COPY src/Domain/Domain.csproj src/Domain/
COPY src/Api/Api.csproj src/Api/
RUN dotnet restore src/Api/Api.csproj -r linux-x64 -p:PublishReadyToRun=true
COPY src/ src/
COPY samples/ samples/
# ReadyToRun: compiled ahead of time, so a waking instance answers sooner
RUN dotnet publish src/Api/Api.csproj -c Release -r linux-x64 --self-contained false -p:PublishReadyToRun=true -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# Npgsql looks for Kerberos at start – without it the log shows a (harmless) error
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /build/src/Api/wwwroot ./wwwroot
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Api.dll"]
