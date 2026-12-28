# Chirp API - multi-stage build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first (layer-cached unless project files change)
COPY src/Chirp.Core/Chirp.Core.csproj src/Chirp.Core/
COPY src/Chirp.Infrastructure/Chirp.Infrastructure.csproj src/Chirp.Infrastructure/
COPY src/Chirp.Api/Chirp.Api.csproj src/Chirp.Api/
RUN dotnet restore src/Chirp.Api/Chirp.Api.csproj

# Build and publish
COPY src/ src/
RUN dotnet publish src/Chirp.Api/Chirp.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Hosts such as Render inject PORT/ASPNETCORE_HTTP_PORTS; default to 10000.
ENV ASPNETCORE_HTTP_PORTS=10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "Chirp.Api.dll"]
