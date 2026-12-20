# syntax=docker/dockerfile:1
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
ARG TARGETARCH
WORKDIR /src
COPY src/ShorteNet/ShorteNet.csproj src/ShorteNet/
RUN dotnet restore src/ShorteNet/ShorteNet.csproj -a $TARGETARCH
COPY src/ShorteNet/ src/ShorteNet/
RUN dotnet publish src/ShorteNet/ShorteNet.csproj -a $TARGETARCH -c Release --no-restore -o /app \
 && mkdir /data

# Chiseled: no shell, no package manager, non-root (APP_UID 1654) by default.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled@sha256:b0d2fb5222beaf8dd6501192a8cafbef42a04fcfcc72602ecd4c4e756aacc2fb
WORKDIR /app
COPY --from=build /app .
COPY --from=build --chown=$APP_UID:$APP_UID /data /data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ShorteNet.dll"]
