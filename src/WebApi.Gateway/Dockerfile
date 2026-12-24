FROM mcr.microsoft.com/dotnet/sdk:9.0-alpine AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/BuildingBlocks/Core.Domain/Core.Domain.csproj src/BuildingBlocks/Core.Domain/
COPY src/BuildingBlocks/Core.Gaming.Contracts/Core.Gaming.Contracts.csproj src/BuildingBlocks/Core.Gaming.Contracts/
COPY src/BuildingBlocks/Core.Infrastructure/Core.Infrastructure.csproj src/BuildingBlocks/Core.Infrastructure/
COPY src/Modules/Identity.Kyc/Identity.Kyc.Domain/Identity.Kyc.Domain.csproj src/Modules/Identity.Kyc/Identity.Kyc.Domain/
COPY src/Modules/Identity.Kyc/Identity.Kyc.Application/Identity.Kyc.Application.csproj src/Modules/Identity.Kyc/Identity.Kyc.Application/
COPY src/Modules/Identity.Kyc/Identity.Kyc.Infrastructure/Identity.Kyc.Infrastructure.csproj src/Modules/Identity.Kyc/Identity.Kyc.Infrastructure/
COPY src/Modules/Finance.Ledger/Finance.Ledger.Domain/Finance.Ledger.Domain.csproj src/Modules/Finance.Ledger/Finance.Ledger.Domain/
COPY src/Modules/Finance.Ledger/Finance.Ledger.Application/Finance.Ledger.Application.csproj src/Modules/Finance.Ledger/Finance.Ledger.Application/
COPY src/Modules/Finance.Ledger/Finance.Ledger.Infrastructure/Finance.Ledger.Infrastructure.csproj src/Modules/Finance.Ledger/Finance.Ledger.Infrastructure/
COPY src/Modules/Games.Poker/Games.Poker.Domain/Games.Poker.Domain.csproj src/Modules/Games.Poker/Games.Poker.Domain/
COPY src/Modules/Games.Poker/Games.Poker.Application/Games.Poker.Application.csproj src/Modules/Games.Poker/Games.Poker.Application/
COPY src/Composition/Platform.Composition.Postgres/Platform.Composition.Postgres.csproj src/Composition/Platform.Composition.Postgres/
COPY src/WebApi.Gateway/WebApi.Gateway.csproj src/WebApi.Gateway/
RUN dotnet restore src/WebApi.Gateway/WebApi.Gateway.csproj

COPY src/ src/
COPY migrations/ migrations/
RUN dotnet publish src/WebApi.Gateway/WebApi.Gateway.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0-alpine AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
COPY --from=build /app/publish ./
USER $APP_UID
ENTRYPOINT ["dotnet", "WebApi.Gateway.dll"]
