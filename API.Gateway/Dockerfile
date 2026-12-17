# Base stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
RUN mkdir -p /app/Logs && chown -R $APP_UID:$APP_UID /app/Logs
USER $APP_UID
EXPOSE 8080
EXPOSE 8081

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["API.Gateway/API.Gateway.csproj", "API.Gateway/"]
COPY ["Common.Middleware/Common.Middleware.csproj", "Common.Middleware/"]

RUN dotnet restore "./API.Gateway/API.Gateway.csproj"

COPY ["Common.Middleware/", "Common.Middleware/"]
COPY ["API.Gateway/", "API.Gateway/"]

WORKDIR "/src/API.Gateway"
RUN dotnet build "./API.Gateway.csproj" -c $BUILD_CONFIGURATION --no-restore

# Publish stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./API.Gateway.csproj" -c $BUILD_CONFIGURATION --no-build -o /app/publish /p:UseAppHost=false

# Final stage
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "API.Gateway.dll"]
