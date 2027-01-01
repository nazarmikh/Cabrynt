FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Packages.props ./
COPY src/backend/Cabrynt.Backend.csproj ./src/backend/
RUN dotnet restore ./src/backend/Cabrynt.Backend.csproj

COPY src/backend ./src/backend
RUN dotnet publish ./src/backend/Cabrynt.Backend.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

LABEL org.opencontainers.image.source="https://github.com/nazarmikh/Cabrynt"

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/App_Data/models /app/App_Data/data-protection-keys

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish ./
RUN chown -R $APP_UID:$APP_UID /app

USER $APP_UID

ENTRYPOINT ["dotnet", "Cabrynt.Backend.dll"]
