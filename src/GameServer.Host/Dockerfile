FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/BuildingBlocks/Core.Domain/Core.Domain.csproj src/BuildingBlocks/Core.Domain/
COPY src/BuildingBlocks/Core.Gaming.Contracts/Core.Gaming.Contracts.csproj src/BuildingBlocks/Core.Gaming.Contracts/
COPY src/Modules/Games.Poker/Games.Poker.Domain/Games.Poker.Domain.csproj src/Modules/Games.Poker/Games.Poker.Domain/
COPY src/Modules/Games.Poker/Games.Poker.Application/Games.Poker.Application.csproj src/Modules/Games.Poker/Games.Poker.Application/
COPY src/GameServer.Host/GameServer.Host.csproj src/GameServer.Host/
RUN dotnet restore src/GameServer.Host/GameServer.Host.csproj

COPY src/ src/
RUN dotnet publish src/GameServer.Host/GameServer.Host.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:7777 \
    DOTNET_EnableDiagnostics=0
EXPOSE 7777
COPY --from=build /app/publish ./
USER $APP_UID
ENTRYPOINT ["dotnet", "GameServer.Host.dll"]
