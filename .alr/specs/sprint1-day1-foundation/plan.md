# Contrato de Ejecución ALPHA — Fundación Día 1 / Sprint 1 (`AlrPokerPlatform`)

| Campo | Valor |
| :--- | :--- |
| **ID Especificación** | `sprint1-day1-foundation` |
| **Rama Git** | `feat/sprint1-day1-alpha-foundation` (cero commits directos a `main`) |
| **Líder / Arquitecto** | Angel Luis Rosario (ALR COMPANY) |
| **Protocolos Activos** | `ALPHA` · `BETA` · `GAMMA` · `DELTA` · `EPSILON` · `ZETA` · `QA & TDD` |

---

## 1. Capas y Archivos Afectados

### 1.1 Gobernanza, Git, CI/CD y Entorno Local
- `.gitignore`, `.gitattributes`, `.editorconfig`, `Directory.Build.props`, `AlrPokerPlatform.sln`
- `.github/workflows/ci.yml` (`lint -> test -> build`)
- `.github/pull_request_template.md` (formato `EPSILON` + checklist `ZETA`)
- `docker-compose.dev.yml` + `.env.example` (PostgreSQL 17 + Redis 7 sin secretos hardcodeados)
- `README.md` (Runbook de arranque local en <= 5 pasos)

### 1.2 Capa `Domain` (Cero Dependencias Externas — `BETA`)
- `src/BuildingBlocks/Core.Domain/`:
  - `Error`, `Result`, `Result<T>`, `IDomainEvent`, `Entity<TId>`, `AggregateRoot<TId>`, `ValueObject`, `EntityId` (`Guid.CreateVersion7()`)
- `src/Modules/Identity.Kyc/Identity.Kyc.Domain/`:
  - `KycStatus`, `CountryFeatureFlags`, `User`, `RefreshToken`
  - Reglas: Edad >= 18 años en UTC (`UNDERAGE_NOT_ALLOWED`), `CountryCode` ISO-3166 alpha-2 mayúsculas, `RealMoneyEnabled = false` por defecto en Fase 1, `RefreshToken` con hash SHA-256 hex de 64 caracteres (jamás texto plano) y rotación por familia.
- `src/Modules/Finance.Ledger/Finance.Ledger.Domain/`:
  - `CurrencyDomain` (`PlayChips`, `PromoPrizeUsd`, `RealTokens`), `LedgerAccountType`, `EntryDirection`, `LedgerTransactionType`, `LedgerAccount`, `JournalEntry`, `LedgerTransaction`
  - Reglas: Montos `long` (`BIGINT` > 0), invariante $\sum \text{Débitos} = \sum \text{Créditos}$, cortafuegos de dominio único por transacción (prohibido mezclar `PlayChips`, `PromoPrizeUsd`, `RealTokens`), bloqueo de `RealTokens` cuando `realMoneyEnabled == false`, prohibición de transferencias P2P entre jugadores en `PlayChips`, validación de `ownerUserId` según tipo de cuenta (sistema vs usuario).
- `src/Modules/Games.Poker/Games.Poker.Domain/`:
  - `Suit`, `Rank`, `Card`, `HandRank`, `Deck`
  - Reglas (Sprint 1 Cristian): Baraja inmutable/determinista de 52 cartas únicas, representación canónica (`2c`..`As`), barajado Fisher-Yates vía delegado de índice aleatorio inyectado (`Func<int, int>`), extracción segura sin duplicados ni sobre-reparto.

### 1.3 Contratos y Capa `Application` (`BETA`)
- `src/BuildingBlocks/Core.Gaming.Contracts/`:
  - `Core.Contracts.V1` (DTOs congelados de Auth, Billetera y GameLift + `ContractConstants` + `ApiErrorResponse`)
  - Puertos multi-juego: `ISecureRng`, `IGameEngine`, `IGameSession`, `PlayerAction`, `MatchResult`
- `src/Modules/Identity.Kyc/Identity.Kyc.Application/`:
  - Puertos: `IUserRepository`, `ICountryFeatureFlagRepository`, `IRefreshTokenRepository`, `IKycProvider`, `IPasswordHasher`, `ITokenProvider`
- `src/Modules/Finance.Ledger/Finance.Ledger.Application/`:
  - Puertos: `ILedgerRepository`, `IPaymentGateway`, `IPayoutProvider`, `IWebhookIdempotencyStore`
- `src/Modules/Games.Poker/Games.Poker.Application/`:
  - Puertos de sesión/mesa de póker consumiendo `Core.Gaming.Contracts` y `Games.Poker.Domain`

### 1.4 Capa `Infrastructure` y `Delivery` (`BETA` + `DELTA`)
- `src/BuildingBlocks/Core.Infrastructure/`: `CryptographicSecureRng` (`RandomNumberGenerator.GetInt32`), constantes de observabilidad (`X-Correlation-Id`).
- `src/Modules/Identity.Kyc/Identity.Kyc.Infrastructure/`
- `src/Modules/Finance.Ledger/Finance.Ledger.Infrastructure/`
- `src/GameServer.Host/`: Host `.NET 9` autoritativo base con logs estructurados y manejo de ping/pong del Spike GameLift.
- `src/WebApi.Gateway/`: API `.NET 9` sin lógica de negocio ni referencias directas a `Npgsql` o `StackExchange.Redis`, JSON `camelCase`, propagación de `X-Correlation-Id`, `/health/live` y `/health/ready`.

### 1.5 Persistencia PostgreSQL y Cliente Flutter/Dart
- `migrations/001_sprint1_identity_and_ledger.sql` (Esquema v1 inmutable con triggers `trg_ledger_entries_immutable`, `trg_ledger_transactions_immutable` y `trg_validate_double_entry_at_commit`).
- `lib/core/contracts/v1_contracts.dart` + estructura base `lib/` y `web_portal/prizes_portal/` para Josué.

### 1.6 Suite de Pruebas Automatizadas (`QA & TDD`)
- `tests/Architecture.Tests/`: `LayerDependencyTests` (`NetArchTest.Rules`) validando fronteras `BETA` en todos los proyectos `Domain`, `Application` y `WebApi.Gateway`.
- `tests/Finance.Ledger.Domain.Tests/`: `LedgerBalanceInvariantTests` + suite TDD exhaustiva (>= 95% cobertura en `Finance.Ledger.Domain`).
- `tests/Games.Poker.Domain.Tests/`: Suite TDD exhaustiva de `Card`, `Deck`, `HandRank` (>= 95% cobertura en `Games.Poker.Domain`).
- `tests/Identity.Kyc.Domain.Tests/`: Suite TDD para mayoría de edad 18+, `CountryFeatureFlags`, `User` UUIDv7 y `RefreshToken`.

---

## 2. Criterios de Aceptación (`GIVEN / WHEN / THEN`)

1. **Frontera Arquitectónica (`BETA`):**
   - **GIVEN** cualquier ensamblado `*.Domain` o `WebApi.Gateway`
   - **WHEN** se ejecuta `dotnet test` sobre `Architecture.Tests`
   - **THEN** se verifica que ningún `Domain` depende de `Microsoft.EntityFrameworkCore`, `Npgsql`, `StackExchange.Redis`, `Amazon.GameLift`, `WebApi.Gateway`, `GameServer.Host` ni `Core.Infrastructure`, y que `WebApi.Gateway` jamás depende directo de `Npgsql`, `StackExchange.Redis` ni `*.Infrastructure`.

2. **Invariante de Doble Partida y Cortafuegos Legal (`Finance.Ledger.Domain` + SQL):**
   - **GIVEN** un intento de crear una `LedgerTransaction` donde $\sum \text{Débitos} \neq \sum \text{Créditos}$, monto $\le 0$, mezcla de `CurrencyDomain`, transferencia P2P entre dos usuarios en `PlayChips`, o uso de `RealTokens` con `realMoneyEnabled == false`
   - **WHEN** el dominio valida la transacción (o PostgreSQL ejecuta `COMMIT`)
   - **THEN** la operación es rechazada con código de error tipado sin mutar estado.

3. **Control Estricto de Mayoría de Edad 18+ e Identidad (`Identity.Kyc.Domain`):**
   - **GIVEN** un candidato con edad `< 18` años en la fecha UTC de registro
   - **WHEN** intenta instanciar `User.Register(...)`
   - **THEN** falla con código `UNDERAGE_NOT_ALLOWED`; si tiene `>= 18` años, genera `Id` UUIDv7 (`Version == 7`) y estado `KycStatus.NotStarted`.

4. **Integridad Determinista de Baraja (`Games.Poker.Domain`):**
   - **GIVEN** una instancia nueva de `Deck.CreateStandard()`
   - **WHEN** se baraja con un generador determinista y se reparten las 52 cartas
   - **THEN** contiene exactamente 52 combinaciones únicas (`Suit` x `Rank`), mantiene permutación reproducible bajo semilla controlada y rechaza extraer la carta 53 con error `DECK_EMPTY`.

5. **Contratos Congelados C# / Dart (`DX`):**
   - **GIVEN** los contratos `Core.Contracts.V1` y `lib/core/contracts/v1_contracts.dart`
   - **WHEN** se serializan en `camelCase` ISO-8601 UTC con montos enteros
   - **THEN** los nombres de campos y tipos coinciden 1:1 entre Backend y Flutter.

---

## 3. Riesgos y Guardarraíles

- **Migración BD:** `migrations/001_sprint1_identity_and_ledger.sql` es migración fundacional `v1` (creación inicial, cero `DROP`/`ALTER` destructivos).
- **Prevención de Deadlocks:** Toda futura actualización de `ledger_accounts.cached_balance` en infraestructura debe bloquear filas con `SELECT id, cached_balance, version FROM ledger_accounts WHERE id = @accountId FOR UPDATE` ordenando `account_id` ascendentemente.
- **Datos Semilla de Países:** Antes de abrir registro en cualquier entorno, `country_feature_flags` debe tener poblados los códigos ISO permitidos con `real_money_enabled = FALSE`.
- **Precisión Numérica:** Prohibido `float`, `double` o `decimal` para saldos/fichas; uso exclusivo de `long` (`BIGINT`) en unidades mínimas.
