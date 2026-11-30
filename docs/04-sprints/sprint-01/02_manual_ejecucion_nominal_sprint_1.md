# Manual de Ejecución Nominal — Sprint 1 (`AlrPokerPlatform`)

| Campo | Definición Oficial |
| :--- | :--- |
| **Duración Cerrada (Timebox)** | **5 días hábiles (40 h efectivas por especialista)** |
| **Inicio Oficial** | **Lunes 30 de noviembre de 2026 — 09:00 AST (UTC-4)** |
| **Compuerta Staging (Mitad de Sprint)** | **Miércoles 2 de diciembre de 2026 — 18:00 AST** |
| **Code Freeze de PRs** | **Viernes 4 de diciembre de 2026 — 14:00 AST** |
| **Demo Vertical End-to-End (Cierre)** | **Viernes 4 de diciembre de 2026 — 18:00 AST** *(ventana máxima de contingencia: Sábado 5 Dic 14:00 AST)* |
| **Commit Base de Arranque** | `b8a9be2` (Solución `.NET 9`, contratos V1 C#/Dart, SQL `001` y `120/120` tests en verde) |

---

## 1. Meta Vertical Obligatoria del Sprint 1

Al llegar el **Viernes 4 de diciembre a las 18:00 AST**, el sistema debe demostrar en vivo de extremo a extremo:
1. Un usuario $< 18$ años intenta registrarse desde Flutter $\rightarrow$ atraviesa Cloudflare hacia AWS Staging $\rightarrow$ recibe `400 UNDERAGE_NOT_ALLOWED` sin crear usuario ni billetera.
2. Un usuario $\ge 18$ años completa su registro desde Flutter $\rightarrow$ se persiste con `UUIDv7` $\rightarrow$ recibe automáticamente su billetera balanceada con `10,000 PLAY_CHIPS` ($\sum \text{Débitos} = \sum \text{Créditos}$) $\rightarrow$ inicia sesión con JWT ($\le 15\text{ min}$) y visualiza `10,000` en la cabecera de Flutter.
3. Un webhook firmado en Stripe Sandbox enviado $3$ veces con el mismo `Idempotency-Key` se procesa exactamente $1$ vez y responde `200 OK` en reintentos.
4. $20$ clientes concurrentes conectan en tiempo real contra `GameServer.Host` en Amazon GameLift sosteniendo latencia **$p95 < 100\text{ ms}$**.

---

## 2. Cronograma de Sincronización sin Bloqueos

```mermaid
flowchart LR
    Base["Base Lista (b8a9be2)\nContratos V1 + SQL 001 + Dominios"]

    subgraph D1_D3["Lun 30 Nov -> Mié 2 Dic (Construcción Paralela)"]
        A1["Angel\nTerraform AWS/CF + Auth JWT + GameLift Host"]
        C1["Cristian\nMigrador Npgsql + Semilla Países + Integración BD"]
        R1["Ray\nBilletera 10k PLAY_CHIPS + Endpoints Wallet + Stripe Webhook"]
        J1["Josué\nFlutter Base + Interceptor JWT + UI 18+ y Saldo (Mocks)"]
    end

    Gate2["COMPUERTA STAGING\nMiércoles 2 Dic · 18:00 AST"]

    subgraph D4_D5["Jue 3 Dic -> Vie 4 Dic (Integración Real + Medición)"]
        Int1["Josué conecta Flutter real contra AWS Staging"]
        Int2["Angel + Josué miden Spike 20 clientes (p95 < 100ms)"]
        Int3["Cristian + Ray validan Débitos = Créditos e idempotencia"]
    end

    Demo["CIERRE SPRINT 1\nViernes 4 Dic · 18:00 AST"]

    Base --> A1 & C1 & R1 & J1
    A1 & C1 & R1 & J1 --> Gate2
    Gate2 --> Int1 & Int2 & Int3
    Int1 & Int2 & Int3 --> Demo
```

---

## 3. Trabajo Exacto por Persona (Ramas, Entregables, Horas Límite y Fronteras)

### 3.1 ANGEL LUIS ROSARIO — Arquitectura, Seguridad, AWS/Cloudflare y GameLift
* **Base ya lista:** `AlrPokerPlatform.sln`, `Architecture.Tests`, `Identity.Kyc.Domain` (`98.30%` cobertura), `V1Contracts.cs`, `WebApi.Gateway` base y `GameServer.Host` base.
* **Ramas asignadas:**
  * `feat/s1-angel-infra-aws-cloudflare`
  * `feat/s1-angel-identity-jwt-api`
  * `feat/s1-angel-gamelift-spike`

| Corte Horario | Entregable Exacto | Archivos / Carpetas Permitidas |
| :--- | :--- | :--- |
| **Lun 30 – Mar 1 · 18:00** | Provisionar AWS Staging con Terraform (VPC, subredes privadas, RDS PostgreSQL 17 con PITR, ElastiCache Redis 7, ECS Fargate, S3 privado, KMS, Secrets Manager) + DNS/TLS y reglas iniciales de *geo-fencing* en Cloudflare. | `infra/terraform/**`, `.github/workflows/**` |
| **Mié 2 · 15:00** | Implementar `Identity.Kyc.Application` (hash `Argon2id`, emisión JWT `TTL <= 15 min`, rotación de `RefreshToken` revocando toda la `token_family_id` ante reuso, invocación atómica al puerto de billetera de Ray para usuarios $\ge 18$ y rechazo `400 UNDERAGE_NOT_ALLOWED` para $< 18$) + endpoints `POST /api/v1/auth/{register,login,refresh}`. | `src/Modules/Identity.Kyc/Identity.Kyc.Application/**`, `src/WebApi.Gateway/**` |
| **Mié 2 · 18:00** | Desplegar `WebApi.Gateway` y `GameServer.Host` (WebSocket TLS modo `"SPIKE_ECHO"` + `POST /api/v1/gamelift/sessions`) en AWS Staging / Amazon GameLift para habilitar conexión real de Josué. | `src/GameServer.Host/**` |
| **Vie 4 · 14:00** | Ejecutar carga del Spike ($20$ clientes concurrentes sobre contenedor `.NET 9` multi-mesa), verificar $p95 < 100\text{ ms}$ y publicar `docs/02-architecture/adrs/adr_007_spike_gamelift_densidad_y_transporte.md`. | `docs/02-architecture/adrs/**` |

* **No tocar (Frontera Anti-Colisión):** Queries/migraciones internas de Cristian, `Games.Poker.Domain` ni lógica contable/Stripe de Ray.

---

### 3.2 CRISTIAN — PostgreSQL, Redis, Repositorios y Dominio Puro de Póker
* **Base ya recibida:** `migrations/001_sprint1_identity_and_ledger.sql` y `Games.Poker.Domain` inicial (`Card`, `Deck`, `Suit`, `Rank`, `HandRank`) con `97.79%` de cobertura.
* **Ramas asignadas:**
  * `feat/s1-cristian-db-migrations-redis`
  * `feat/s1-cristian-poker-domain-tdd`

| Corte Horario | Entregable Exacto | Archivos / Carpetas Permitidas |
| :--- | :--- | :--- |
| **Lun 30 · 18:00** | Crear `migrations/002_sprint1_seed_countries.sql` poblando `country_feature_flags` (`real_money_enabled = FALSE` obligatorio) y configurar el runner automatizado de migraciones SQL sobre `Npgsql` para CI y Staging. | `migrations/002_sprint1_seed_countries.sql`, `src/BuildingBlocks/Core.Infrastructure/Persistence/**` |
| **Mié 2 · 14:00** | Implementar en `Identity.Kyc.Infrastructure` los repositorios parametrizados (`NpgsqlUserRepository`, `NpgsqlRefreshTokenRepository`, `NpgsqlCountryFeatureFlagRepository` — **prohibido `SELECT *`**) y los *health checks* reales de PostgreSQL + Redis en `/health/ready`. | `src/Modules/Identity.Kyc/Identity.Kyc.Infrastructure/**`, `src/BuildingBlocks/Core.Infrastructure/Redis/**` |
| **Jue 3 · 18:00** | Crear `tests/Infrastructure.Integration.Tests` contra PostgreSQL 17 real validando: (a) bloqueo de `UPDATE/DELETE` en `ledger_entries` y `ledger_transactions`, (b) rollback en `COMMIT` ante descuadre o mezcla de dominios monetarios, y (c) rechazo de menores de 18 años por `chk_user_minimum_age_18`. | `tests/Infrastructure.Integration.Tests/**` |
| **Vie 4 · 14:00** | Extender `Games.Poker.Domain` con colecciones inmutables de mano (`5` y `7` cartas, ordenamiento canónico y detección de cartas duplicadas) dejando lista la base del evaluador de Sprint 2 con cobertura TDD $\ge 95\%$ y complejidad ciclomática $\le 10$. | `src/Modules/Games.Poker/Games.Poker.Domain/**`, `tests/Games.Poker.Domain.Tests/**` |

* **No tocar (Frontera Anti-Colisión):** `lib/` (Flutter), contratos `V1Contracts.cs` sin autorización de Angel ni webhook Stripe de Ray.

---

### 3.3 RAY — Libro Mayor (`Finance.Ledger`), Billetera Inicial y Webhook Stripe Sandbox
* **Base ya recibida:** `Finance.Ledger.Domain` (`LedgerAccount`, `LedgerTransaction`, cortafuegos `REAL_TOKENS_DISABLED` y `P2P_TRANSFER_FORBIDDEN` al `96.19%` de cobertura) y puertos `FinancePorts.cs`.
* **Ramas asignadas:**
  * `feat/s1-ray-wallet-welcome-bonus`
  * `feat/s1-ray-stripe-webhook-sandbox`

| Corte Horario | Entregable Exacto | Archivos / Carpetas Permitidas |
| :--- | :--- | :--- |
| **Mar 1 · 18:00** | Implementar `NpgsqlLedgerRepository` en `Finance.Ledger.Infrastructure`: persistencia transaccional de `ledger_transactions` + `ledger_entries` y actualización de `cached_balance` bloqueando filas siempre en orden ascendente: `SELECT id, cached_balance, version FROM ledger_accounts WHERE id = ANY(@orderedIds) ORDER BY id ASC FOR UPDATE`. | `src/Modules/Finance.Ledger/Finance.Ledger.Infrastructure/**` |
| **Mié 2 · 14:00** | Implementar `ProvisionWelcomeWalletService` en `Finance.Ledger.Application` (crea cuentas de usuario y acredita `10,000 PLAY_CHIPS` contra `SYSTEM_CHIP_ISSUANCE` con `idempotency_key = "welcome-bonus:{userId}"`) + consultas `GET /api/v1/wallet/balances` y `GET /api/v1/wallet/transactions` (paginación por cursor, cero `SELECT *`). | `src/Modules/Finance.Ledger/Finance.Ledger.Application/**` |
| **Jue 3 · 18:00** | Implementar `POST /api/v1/webhooks/stripe` en Sandbox validando firma criptográfica `Stripe-Signature` (secreto desde variables de entorno / Secrets Manager) y guardando idempotencia en `processed_webhooks`. | `src/Modules/Finance.Ledger/**`, endpoint coordinado en `src/WebApi.Gateway/**` |
| **Vie 4 · 14:00** | Cerrar suite TDD de idempotencia y concurrencia (triple entrega del mismo webhook + lecturas/escrituras simultáneas con descuadre $= 0$ y cobertura $\ge 95\%$). | `tests/Finance.Ledger.Domain.Tests/**` |

* **No tocar (Frontera Anti-Colisión):** `Games.Poker.Domain`, Terraform/GameLift de Angel ni UI Flutter de Josué.

---

### 3.4 JOSUÉ — Cliente Flutter (iOS, Android, Web) Zero-Trust
* **Base ya recibida:** Contratos inmutables listos en `lib/core/contracts/v1_contracts.dart` y estructura *Feature-First* en `lib/` y `web_portal/prizes_portal/`.
* **Ramas asignadas:**
  * `feat/s1-josue-flutter-core-navigation`
  * `feat/s1-josue-auth-18plus-wallet-header`
  * `feat/s1-josue-gamelift-spike-screen`

| Corte Horario | Entregable Exacto | Archivos / Carpetas Permitidas |
| :--- | :--- | :--- |
| **Lun 30 · 18:00** | Inicializar proyecto Flutter (`iOS`, `Android`, `Web`) conservando `lib/core/contracts/v1_contracts.dart`, configurar linter estricto (`flutter analyze` = 0 advertencias), DI y navegación de las 4 pantallas (`01. Lobby`, `02. Arena`, `03. Perfil`, `04. Billetera`). | `pubspec.yaml`, `analysis_options.yaml`, `lib/core/**`, `lib/features/{lobby,arena,profile,wallet_store}/**` |
| **Mar 1 · 18:00** | Implementar cliente HTTP (`X-Correlation-Id` automático) + interceptor JWT con rotación transparente (`401` $\rightarrow$ `/api/v1/auth/refresh`) + vistas funcionales de **Login** y **Registro 18+** usando mocks locales de `v1_contracts.dart` (mostrando error claro ante `UNDERAGE_NOT_ALLOWED`). | `lib/core/network/**`, `lib/features/auth_onboarding/**` |
| **Mié 2 · 18:00** | Implementar cabecera global reactiva de saldo (`WalletBalancesResponse` mostrando `PLAY_CHIPS` y ocultando toda referencia a `REAL_TOKENS` mientras `realTokensEnabled == false`) + vista diagnóstica WebSocket para el Spike de GameLift (`SpikePingCommand` / `SpikePongEvent` mostrando RTT en `ms`). | `lib/shared/**`, `lib/features/lobby/**` |
| **Vie 4 · 14:00** | Conectar Flutter contra **AWS Staging real** (disponible desde el miércoles 18:00), agregar pruebas unitarias/widget en `test/` y ejecutar junto a Angel la validación en vivo del Spike GameLift. | `lib/**`, `test/**` |

* **No tocar (Frontera Anti-Colisión):** Ningún archivo `.cs`, `.csproj` ni `.sql`.

---

## 4. Reglas Operativas Anti-Preguntas Durante todo el Sprint

1. **Prohibido hacer commits o push directos a `main`:** Todo cambio entra por rama asignada (`feat/s1-<nombre>-...`) y Pull Request usando `.github/pull_request_template.md` con staging explícito (`git diff --cached --name-status`, cero `.env`).
2. **Contratos congelados:** Nadie renombra campos JSON por su cuenta. La única fuente de verdad es `src/BuildingBlocks/Core.Gaming.Contracts/V1/V1Contracts.cs` y `lib/core/contracts/v1_contracts.dart`.
3. **Arranque local autónomo en 60 segundos:** Copiar `.env.example` a `.env` y correr `docker compose -f docker-compose.dev.yml up -d` levanta PostgreSQL 17 (con `001_sprint1_identity_and_ledger.sql` ya aplicada) y Redis 7 sin pedirle nada a nadie.
4. **Reporte diario asíncrono (10:00 AM AST, máx. 3 líneas):**
   - *Ayer cerré:* (enlace a commit/PR)
   - *Hoy cierro antes de las 18:00:* (entregable de la tabla)
   - *Bloqueo actual:* (`Ninguno` o detalle concreto)

---

## 5. Compuerta de Cierre del Sprint 1 (Viernes 4 Dic — 18:00 AST)

El Sprint 1 solo se aprueba si los **5 checks** están en verde en Staging:
- [ ] Registro $< 18$ años rechazado con `400 UNDERAGE_NOT_ALLOWED` sin persistencia en PostgreSQL.
- [ ] Registro $\ge 18$ años crea usuario `UUIDv7` + billetera balanceada con `10,000 PLAY_CHIPS` visibles en vivo en Flutter.
- [ ] Webhook Stripe Sandbox idempotente verificado ante triple reintento (`processed_webhooks`).
- [ ] Spike GameLift validado con $20$ sesiones concurrentes a $p95 < 100\text{ ms}$ y `ADR-007` documentado.
- [ ] `dotnet format --verify-no-changes`, `dotnet build` (`0` warnings), `dotnet test` ($\ge 95\%$ dominios críticos) y `flutter analyze` (`0` warnings) en verde.
