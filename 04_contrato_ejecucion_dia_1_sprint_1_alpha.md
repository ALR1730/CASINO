# Contrato de Ejecución — Día 1 / Sprint 1 (Protocolo ALPHA)

* **Capas y archivos afectados:**
  * **Solución `.NET 9` (Angel):** `Directory.Build.props`, `AlrPokerPlatform.sln`, `BuildingBlocks/*`, `Modules/*`, `GameServer.Host`, `WebApi.Gateway` y `tests/Architecture.Tests`.
  * **Base de Datos PostgreSQL (Cristian + Ray):** `migrations/001_sprint1_identity_and_ledger.sql` (Identidad, *Feature Flags* por país, Libro Mayor de Doble Partida inmutable y Webhooks idempotentes).
  * **Contratos Públicos (Angel + Ray → Josué):** `Core.Contracts` (DTOs HTTP de Auth/Billetera, sobres de error y protocolo de tiempo real GameLift) y modelos espejo inmutables en `Flutter/Dart`.
* **Criterios de aceptación:**
  * **GIVEN** un cambio en cualquier capa `Domain` que intente referenciar `Infrastructure`, `Npgsql` o `WebApi` **WHEN** corre `dotnet test` **THEN** `Architecture.Tests` falla el build automáticamente.
  * **GIVEN** un intento de registrar un asiento desbalanceado ($\sum \text{Débitos} \neq \sum \text{Créditos}$) o mezclar `PLAY_CHIPS` con `PROMO_PRIZE_USD` en una misma transacción **WHEN** PostgreSQL ejecuta `COMMIT` **THEN** el motor rechaza la transacción y revierte todo el bloque.
  * **GIVEN** los DTOs congelados de Auth, Billetera y GameLift **WHEN** Josué construye las vistas de Sprint 1 con mocks **THEN** la integración con Staging a mitad de sprint ocurre sin cambios de contrato.
* **Riesgos y guardarraíles:**
  * Es migración inicial (`v1`, no destructiva). `REAL_TOKENS` nace bloqueado por defecto (`real_money_enabled = FALSE`).
  * Todos los montos operan en enteros `BIGINT` (`long` en C# / `int` en Dart) representando unidades mínimas; prohibido `FLOAT`/`DOUBLE` en dinero o fichas.

---

## 1. Arquitectura de Solución .NET 9 (Propiedad: Angel / Backend)

### 1.1 Árbol de Proyectos y Fronteras de Dependencia (`BETA`)

```plaintext
AlrPokerPlatform/
├── Directory.Build.props
├── AlrPokerPlatform.sln
├── src/
│   ├── BuildingBlocks/
│   │   ├── Core.Domain/                    # Sin dependencias externas (Entity, Result<T>, UUIDv7)
│   │   ├── Core.Gaming.Contracts/          # IGameEngine, ISecureRng, DTOs GameLift (solo Core.Domain)
│   │   └── Core.Infrastructure/            # Npgsql, Redis, Outbox, OpenTelemetry
│   ├── Modules/
│   │   ├── Identity.Kyc/
│   │   │   ├── Identity.Kyc.Domain/
│   │   │   ├── Identity.Kyc.Application/
│   │   │   └── Identity.Kyc.Infrastructure/
│   │   ├── Finance.Ledger/
│   │   │   ├── Finance.Ledger.Domain/      # Ray
│   │   │   ├── Finance.Ledger.Application/ # Ray
│   │   │   └── Finance.Ledger.Infrastructure/
│   │   ├── Games.Poker/
│   │   │   ├── Games.Poker.Domain/         # Cristian (100% puro, cero red/BD)
│   │   │   └── Games.Poker.Application/    # Cristian + Angel
│   │   ├── Competition.Arena/              # Sprint 4 (Angel + Cristian)
│   │   ├── Social.Profile/                 # Sprint 5 (Cristian + Angel)
│   │   └── Security.AntiFraud/             # Sprint 5 (Angel)
│   ├── GameServer.Host/                    # Host GameLift .NET 9 (Angel)
│   └── WebApi.Gateway/                     # Delivery HTTP/SignalR sin lógica de negocio (Angel)
└── tests/
    ├── Architecture.Tests/                 # NetArchTest (bloquea violaciones a BETA)
    ├── Games.Poker.Domain.Tests/           # TDD Cristian (>= 95%)
    └── Finance.Ledger.Domain.Tests/        # TDD Ray (>= 95%)
```

### 1.2 `Directory.Build.props` (Calidad Cero Deuda — `GAMMA`)

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <AnalysisLevel>latest-recommended</AnalysisLevel>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
</Project>
```

### 1.3 Gate Automático de Arquitectura (`tests/Architecture.Tests/LayerDependencyTests.cs`)

```csharp
using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Architecture.Tests;

public sealed class LayerDependencyTests
{
    private static readonly string[] ForbiddenDomainDependencies =
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "StackExchange.Redis",
        "Amazon.GameLift",
        "WebApi.Gateway",
        "GameServer.Host",
        "Core.Infrastructure"
    ];

    [Theory]
    [InlineData("Core.Domain")]
    [InlineData("Identity.Kyc.Domain")]
    [InlineData("Finance.Ledger.Domain")]
    [InlineData("Games.Poker.Domain")]
    public void DomainLayer_ShouldNeverDependOnInfrastructureOrDelivery(string assemblyName)
    {
        Assembly assembly = Assembly.Load(assemblyName);

        TestResult result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(ForbiddenDomainDependencies)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"Violación BETA detectada en {assemblyName}: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void WebApiGateway_ShouldNotDependDirectlyOnNpgsqlOrRedis()
    {
        Assembly webApiAssembly = Assembly.Load("WebApi.Gateway");

        TestResult result = Types.InAssembly(webApiAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Npgsql", "StackExchange.Redis")
            .GetResult();

        Assert.True(result.IsSuccessful, "WebApi.Gateway no puede saltar la capa Application.");
    }
}
```

### 1.4 Bootstrap de Solución (Ejecutar una vez en raíz del repo)

```bash
dotnet new sln -n AlrPokerPlatform

dotnet new classlib -o src/BuildingBlocks/Core.Domain
dotnet new classlib -o src/BuildingBlocks/Core.Gaming.Contracts
dotnet new classlib -o src/BuildingBlocks/Core.Infrastructure
dotnet new classlib -o src/Modules/Identity.Kyc/Identity.Kyc.Domain
dotnet new classlib -o src/Modules/Identity.Kyc/Identity.Kyc.Application
dotnet new classlib -o src/Modules/Identity.Kyc/Identity.Kyc.Infrastructure
dotnet new classlib -o src/Modules/Finance.Ledger/Finance.Ledger.Domain
dotnet new classlib -o src/Modules/Finance.Ledger/Finance.Ledger.Application
dotnet new classlib -o src/Modules/Finance.Ledger/Finance.Ledger.Infrastructure
dotnet new classlib -o src/Modules/Games.Poker/Games.Poker.Domain
dotnet new classlib -o src/Modules/Games.Poker/Games.Poker.Application
dotnet new worker   -o src/GameServer.Host
dotnet new webapi   -o src/WebApi.Gateway
dotnet new xunit    -o tests/Architecture.Tests
dotnet new xunit    -o tests/Games.Poker.Domain.Tests
dotnet new xunit    -o tests/Finance.Ledger.Domain.Tests

dotnet sln add src/**/*.csproj tests/**/*.csproj
```

---

## 2. Esquema Base de PostgreSQL v1 (Propiedad: Cristian + Ray)

Archivo: `migrations/001_sprint1_identity_and_ledger.sql`

Reglas activas: identificadores `UUIDv7` generados por aplicación (`Guid.CreateVersion7()`), montos en `BIGINT`, inmutabilidad forzada por trigger, cuadre obligatorio $\sum \text{Débitos} = \sum \text{Créditos}$ y aislamiento duro entre `PLAY_CHIPS`, `PROMO_PRIZE_USD` y `REAL_TOKENS`.

*(Implementado íntegramente en `migrations/001_sprint1_identity_and_ledger.sql`)*

---

## 3. Contratos DTOs Congelados: Auth, Billetera y GameLift (Propiedad: Angel + Ray → Josué)

Convención obligatoria de serialización: `JSON camelCase`, fechas en `ISO-8601 UTC`, montos enteros (`amountMinorUnits`), encabezados obligatorios `X-Correlation-Id` y `Idempotency-Key` en operaciones mutables de billetera.

- Contratos C# (.NET 9): `src/BuildingBlocks/Core.Gaming.Contracts/V1/V1Contracts.cs` (`namespace Core.Contracts.V1`)
- Modelos espejo Dart (Flutter): `lib/core/contracts/v1_contracts.dart`
- Prueba unitaria base de invariante contable: `tests/Finance.Ledger.Domain.Tests/LedgerBalanceInvariantTests.cs`

---

## Explicación Técnica (Protocolo EPSILON)

1. **Qué hace:** Entrega el paquete congelado del Día 1 del Sprint 1 en el orden exacto de dependencia: topología modular `.NET 9` con compuerta automática `NetArchTest`, migración SQL v1 de Identidad y Libro Mayor de Doble Partida inmutable en PostgreSQL, y los contratos DTO espejo (`C#` + `Dart`) para Auth, Billetera y el Spike de Amazon GameLift.
2. **Por qué se diseñó así:** Bloquear violaciones arquitectónicas en `dotnet test` y aplicar el cortafuegos financiero (`PLAY_CHIPS` vs. `PROMO_PRIZE_USD` vs. `REAL_TOKENS`) mediante `CONSTRAINT TRIGGER DEFERRABLE` en PostgreSQL impide errores silenciosos de dominio o cumplimiento legal desde la línea 1; además, congelar hoy los contratos C#/Dart permite que Cristian, Ray, Josué y Angel trabajen en paralelo sin bloqueos hasta la integración en Staging.
3. **Qué riesgos o detalles cuidar:** Al actualizar `ledger_accounts.cached_balance` en el Sprint 1/2, Ray y Cristian deben ejecutar `SELECT id, cached_balance, version FROM ledger_accounts WHERE id = @accountId FOR UPDATE` ordenando los `account_id` ascendentemente para prevenir *deadlocks* bajo concurrencia; asimismo, los valores de `country_feature_flags` deben poblarse antes de abrir registros en Staging para que la clave foránea de `users.country_code` no rechace altas válidas.
