# Contrato de Ejecución ALPHA — Sprint 1 / PR 3: GameLift WebSocket Spike & Tickets

| Campo | Valor |
| :--- | :--- |
| **ID Especificación** | `s1-angel-gamelift-spike` |
| **Serie de Ramas (Stacked PRs `<= 1,000` lín.)** | `feat/s1-angel-gamelift-ticket-api` → `feat/s1-angel-gameserver-ws-adr007` |
| **Líder / Propietario** | Angel Luis Rosario (ALR COMPANY) |
| **Protocolos Activos** | `ALPHA` · `BETA` · `DELTA` · `EPSILON` · `ZETA` · `QA & TDD` |

---

## 1. Capas y Archivos Afectados

> Frontera anti-colisión: solo `src/BuildingBlocks/Core.Gaming.Contracts/GameSessionPorts.cs` (sin alterar `V1Contracts.cs`), `src/WebApi.Gateway/**`, `src/GameServer.Host/**`, `tests/WebApi.Gateway.Tests/**`, `tests/GameServer.Host.Tests/**` y `docs/02-architecture/adrs/**`.

- **PR 1 (`feat/s1-angel-gamelift-ticket-api`):**
  - `GameSessionPorts.cs`: `GameSessionModes`, `GameSessionErrorCodes`, `GameSessionTicketClaims`, `IGameSessionTicketIssuer`, `IGameSessionTicketVerifier`.
  - `WebApi.Gateway`: autenticación JWT Bearer (`ValidateIssuer`, `ValidateAudience`, `ValidateLifetime`, `ValidateIssuerSigningKey`), `HmacGameSessionTicketService` (HMAC-SHA256 en tiempo constante) y endpoint protegido `POST /api/v1/gamelift/sessions`.
  - `tests/WebApi.Gateway.Tests`: pruebas unitarias y HTTP de emisión/validación de tickets.
- **PR 2 (`feat/s1-angel-gameserver-ws-adr007`):**
  - `GameServer.Host`: Kestrel WebSocket `/ws/game` (`SPIKE_ECHO`), `/health/live`, `/health/ready`, `SpikeTableRegistry` (protección anti-replay + conteo de mesas activas) delegando en `GameServerWorker.HandleSpikePing`.
  - `tests/GameServer.Host.Tests`: pruebas WebSocket E2E + benchmark de **20 clientes concurrentes** (`p95 < 100 ms`).
  - `src/WebApi.Gateway/Dockerfile` y `src/GameServer.Host/Dockerfile` (multi-stage `.NET 9` non-root).
  - `docs/02-architecture/adrs/adr_007_spike_gamelift_densidad_y_transporte.md`.

---

## 2. Criterios de Aceptación (`GIVEN / WHEN / THEN`)

1. **GIVEN** una solicitud sin JWT válido a `POST /api/v1/gamelift/sessions` **WHEN** llega al Gateway **THEN** responde `401 Unauthorized` con `ApiErrorResponse` y `X-Correlation-Id`.
2. **GIVEN** un JWT válido pero `TableId == Guid.Empty` o `GameMode` fuera de `{"SPIKE_ECHO", "SOCIAL_CASH", "FREEROLL_SNG"}` **WHEN** se invoca `POST /api/v1/gamelift/sessions` **THEN** responde `400` con `INVALID_TABLE_ID` o `INVALID_GAME_MODE`.
3. **GIVEN** un JWT válido y `CreateGameSessionTicketRequest` con `GameMode = "SPIKE_ECHO"` **WHEN** se invoca `POST /api/v1/gamelift/sessions` **THEN** responde `200` con `GameLiftConnectionResponse` (`ProtocolVersion = "1.0"`, `PlayerSessionId` firmado HMAC-SHA256 y `TicketExpiresAtUtc > now`).
4. **GIVEN** un cliente WebSocket conectando a `/ws/game` con `playerSessionId` ausente, adulterado, expirado o ya utilizado (replay) **WHEN** intenta abrir sesión en `GameServer.Host` **THEN** el servidor rechaza la conexión con `401 Unauthorized`.
5. **GIVEN** `20` clientes WebSocket concurrentes autenticados enviando ráfagas `SpikePingCommand` contra `GameServer.Host` **WHEN** finaliza el benchmark **THEN** el 100% recibe `SpikePongEvent` correlacionado con `ActiveTablesInProcess >= 1` y latencia **`p95 < 100 ms`**.

---

## 3. Riesgos y Guardarraíles (`DELTA`)

- **Cero secretos en Git:** clave de firma de tickets leída de `GameLift:TicketSigningKey` (con fallback controlado en memoria solo para tests, jamás en archivos commiteados); nunca registrar `playerSessionId` en logs.
- **Protección DoS en WebSocket:** límite duro de trama entrante `<= 4096` bytes; cierre inmediato (`MessageTooBig`) ante payloads mayores.
