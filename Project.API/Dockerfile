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

COPY ["Project.API/Project.API.csproj", "Project.API/"]
COPY ["Common.Middleware/Common.Middleware.csproj", "Common.Middleware/"]

RUN dotnet restore "./Project.API/Project.API.csproj"

COPY ["Common.Middleware/", "Common.Middleware/"]
COPY ["Project.API/", "Project.API/"]

WORKDIR "/src/Project.API"
RUN dotnet build "./Project.API.csproj" -c $BUILD_CONFIGURATION --no-restore

# Publish stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Project.API.csproj" -c $BUILD_CONFIGURATION --no-build -o /app/publish /p:UseAppHost=false

# Final stage
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Project.API.dll"]
