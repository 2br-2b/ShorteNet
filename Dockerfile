# syntax=docker/dockerfile:1
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
ARG TARGETARCH
WORKDIR /src
COPY src/ShorteNet/ShorteNet.csproj src/ShorteNet/
RUN dotnet restore src/ShorteNet/ShorteNet.csproj -a $TARGETARCH
COPY src/ShorteNet/ src/ShorteNet/
RUN dotnet publish src/ShorteNet/ShorteNet.csproj -a $TARGETARCH -c Release --no-restore -o /app \
 && mkdir /data

# Chiseled: no shell, no package manager, non-root (APP_UID 1654) by default.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled@sha256:2721816bf06e13da5a162a9e3ee759ae475697f75730e25cca647976034896e0
WORKDIR /app
COPY --from=build /app .
COPY --from=build --chown=$APP_UID:$APP_UID /data /data
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ShorteNet.dll"]
