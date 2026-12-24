# Plan de Ejecución en Solitario — 4 Fases (Stack Gratuito)

> **Objetivo:** MVP jugable y desplegable con coste `$0`, alineado con `ADR-008`.
> **Alcance:** registro 18+ → billetera `10,000 PLAY_CHIPS` → mesa de Texas Hold'em en tiempo real → cliente Flutter web → cierre operable con premios sandbox.
> **Fuera del MVP:** dinero real (`REAL_TOKENS`), IAP, KYC/payouts productivos, AWS/GameLift/Terraform, torneos completos, antifraude avanzado y 3,000 bots.

---

## Stack Vigente (`$0`)

| Capa | Herramienta | Notas |
| :--- | :--- | :--- |
| Frontend Flutter Web + portal | **Vercel** (Hobby) | Deploy estático/Next.js; no ejecuta `.NET` |
| `WebApi.Gateway` (`.NET 9`) | **Render** Web Service (Docker) | HTTPS; arranque en frío en plan free |
| `GameServer.Host` (WebSocket) | **Render** Web Service (Docker) | WebSockets nativos; una sola instancia en MVP |
| PostgreSQL 17 | **Neon** | Usar endpoint *pooled*; migraciones `001` y `002` |
| Redis | **No usado en el MVP** | Presencia/lobby en memoria; evaluar Upstash después |
| Avatares | **Supabase Storage** | Bucket privado + URL firmada |
| Secretos | Env vars Render/Vercel + GitHub Secrets | Sin Secrets Manager/KMS |
| CI/CD | **GitHub Actions** + auto-deploy | `build`, `test`, `format`, `flutter analyze` |
| Pagos sandbox | **Stripe Sandbox** | Webhook idempotente |

---

## Línea Base (ya completada)

- `main` sincronizado con `origin/main` (`18f96d6`).
- `dotnet test`: 146/146 en verde (dominio, aplicación, gateway, GameServer spike y arquitectura).
- Existen: contratos C#/Dart, migración `001`, auth JWT en memoria, billetera en memoria, Spike WS de eco y Terraform legado.
- Faltan: persistencia real, motor de póker, GameServer autoritativo, app Flutter y portal.
- Máquina local: `.NET SDK 10.0.301` (compila `net9.0`), Node 24; **faltan Docker Desktop y Flutter SDK**.

---

## Fase 1 — Cimientos persistentes (Neon + local)

**Objetivo:** auth y billetera reales contra PostgreSQL, sin memoria volátil.

- Instalar Docker Desktop y Flutter SDK; validar `docker compose -f docker-compose.dev.yml up -d` o crear rama de desarrollo en Neon.
- Crear `migrations/002_sprint1_seed_countries.sql` y runner de migraciones SQL.
- Implementar `NpgsqlUserRepository`, `NpgsqlRefreshTokenRepository`, `NpgsqlCountryFeatureFlagRepository` y health checks reales.
- Implementar `NpgsqlLedgerRepository` y `ProvisionWelcomeWalletService` (`welcome-bonus:{userId}`, `10,000 PLAY_CHIPS`).
- Endpoints `GET /api/v1/wallet/balances` y `/wallet/transactions`; composition root con `Identity:Persistence=Postgres`.
- Tests de integración: inmutabilidad del ledger, descuadre rechazado, <18 rechazado, idempotencia.
- Ajustar `[appsettings]`: cadena `ConnectionStrings:Postgres` desde variable de entorno de Neon.

**Criterio de salida:** register → login → refresh → wallet persisten tras reiniciar el Gateway; `dotnet test` verde; `/health/ready` comprueba Neon.

---

## Fase 2 — Motor de póker y GameServer autoritativo

**Objetivo:** una mano completa de Texas Hold'em resuelta por el servidor.

- `Games.Poker.Domain`: evaluador de 7 cartas, ranking y tiebreakers, `PotManager` con side-pots, blinds/all-in/split pots, máquina de estados `Waiting → PreFlop → Flop → Turn → River → Showdown`, timers y RNG por puerto auditable.
- Protocolo WS v1: comandos de apuesta, `TableStateSnapshotEvent` al reconectar, filtrado estricto de cartas privadas.
- Buy-in/cash-out atómicos contra `Finance.Ledger` (`InPlayEscrow`), liquidación de mano y recuperación de escrow.
- `GameServer.Host`: salas reales multimesa en proceso, tickets de un solo uso, manejo de desconexión/reconexión.
- Dockerfile de `GameServer.Host` y `WebApi.Gateway` listo para Render; una sola instancia free.
- Tests: ≥95% en dominio crítico, 20 clientes concurrentes p95 < 100 ms, privacidad y reconexión.

**Criterio de salida:** partida simulada de 2–9 jugadores con bote/side-pots exactos, saldos liquidados en Neon y deploy de prueba en Render conectando por WebSocket.

---

## Fase 3 — Cliente Flutter jugable (Vercel)

**Objetivo:** jugar una mano desde la UI contra el backend real.

- Inicializar proyecto Flutter conservando `lib/core/contracts/v1_contracts.dart`; `pubspec.yaml` y linter estricto.
- Cliente HTTP con `X-Correlation-Id`, interceptor JWT + refresh transparente.
- Pantallas: registro/login 18+, cabecera de saldo, lobby, mesa 2–9 asientos, acciones de apuesta, temporizador y reconexión.
- Cliente WebSocket con ticket de `POST /api/v1/gamelift/sessions` (endpoint conserva el nombre para no romper contratos).
- Tests unitarios/widget; build web desplegado en Vercel apuntando a Render.

**Criterio de salida:** usuario se registra, ve `10,000 PLAY_CHIPS`, entra a una mesa y completa una mano desde el navegador.

---

## Fase 4 — Cierre operable gratis

**Objetivo:** sistema auditable, desplegado y demostrable sin coste.

- Webhook Stripe Sandbox idempotente (triple reintento = un solo crédito).
- Flujo mínimo de *freeroll*/premio en `PROMO_PRIZE_USD` con máquina de estados y portal `web_portal/prizes_portal` en Vercel.
- Avatares en Supabase Storage (bucket privado, validación de MIME/tamaño, URL firmada).
- CI/CD en GitHub Actions (`build`, `test`, `format`) + auto-deploy Render/Vercel; secretos en GitHub Secrets.
- Observabilidad básica: logs JSON con `CorrelationId`, `/health/live`, `/health/ready`, alertas mínimas.
- Documentar demo E2E, variables de entorno y runbook de reinicio; `infra/terraform` queda como legado opcional.

**Criterio de salida:** demo reproducible en Render + Neon + Vercel con CI verde, cortafuegos legal de dominios activo y coste `$0`.

---

## Riesgos y Mitigaciones

| Riesgo | Mitigación |
| :--- | :--- |
| Arranque en frío de Render | Aceptar en demo; mantener activo o migrar el WS a un host sin suspensión cuando haya jugadores reales |
| Límite de conexiones de Neon | Endpoint *pooled*, pooling en `Npgsql`, consultas acotadas y sin `SELECT *` |
| Sin Redis (una sola instancia) | Estado en memoria + una instancia; Upstash gratis solo si se necesita escalar |
| Límites de Vercel/Supabase | Validar tamaño/MIME en backend; comprimir assets |
| Secretos sin KMS | Env vars de plataforma + GitHub Secrets; rotación ante exposición y cero `.env` en Git |
| Dependencia de planes gratuitos | Backend en Docker y PostgreSQL estándar: migración de proveedor sin cambiar dominio |
