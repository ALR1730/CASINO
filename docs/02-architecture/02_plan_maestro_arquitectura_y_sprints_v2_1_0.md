# Plan Maestro de Arquitectura y Ejecución por Sprints
## Plataforma Competitiva Multi-Juego — Módulo 1: Póker (Texas Hold'em No-Limit)

| Campo | Especificación Cerrada |
| :--- | :--- |
| **Versión** | `2.1.0` (Estructura nominal de 4 especialistas con entregables verticales por sprint) |
| **Documentos vinculados** | `01_gobernanza_ingenieria_alr_poker.md` · `03_marco_legal_costos_operacion_fases_v3.md` |
| **Horizonte de entrega** | **11 semanas** — 6 Sprints (Sprint 1 de 1 semana; Sprints 2 al 6 de 2 semanas) |
| **Objetivo al cierre (Semana 11)** | $\ge 90\%$ funcional, endurecido y listo para lanzamiento comercial en **Fase 1** |
| **Equipo de ejecución** | **Angel** (Arquitectura/Seguridad/Protocolos/GameServer) · **Cristian** (BD/Lógica de Juego) · **Ray** (Pagos/Ledger/Premios/KYC) · **Josué** (Frontend Completo) |
| **Stack cerrado** | Backend & Game Servers: **C# / .NET 9** · Cliente: **Flutter** (iOS, Android, Web) · Portal de Premios: **Web segura** |
| **Infraestructura vigente** | **Stack gratuito (`$0`, `ADR-008`)**: **Vercel** (Flutter Web y portal) + **Render** (`WebApi.Gateway` y `GameServer.Host` en Docker/WebSocket) + **Neon** (PostgreSQL 17) + **Supabase Storage** (avatares). Sin Redis, AWS, GameLift ni Terraform en el MVP. |
| **Plan activo** | [`04-sprints/plan_solo_4_fases_stack_gratuito.md`](../04-sprints/plan_solo_4_fases_stack_gratuito.md) — ejecución en solitario en 4 fases |

> **Nota de actualización (2026-12-22):** este documento conserva el diseño original de 4 especialistas y la topología AWS/GameLift/Cloudflare como referencia histórica. La decisión vigente es [`ADR-008`](./adrs/adr_008_stack_gratuito_vercel_render_neon_supabase.md): mismo `.NET 9`, Flutter y PostgreSQL, pero desplegado en servicios gratuitos (Vercel + Render + Neon + Supabase Storage). `ADR-001` queda superseded y `ADR-007` mantiene el protocolo WebSocket con hosting en Render.

---

## 1. Alcance Definido y Separación por Fases

La plataforma opera sobre **una única arquitectura técnica** construida en 11 semanas, diseñada para lanzar en **Fase 1 (sin licencia de casino)** y habilitar **Fase 2 (dinero real licenciado)** país por país mediante *Feature Flags*, sin reescribir el motor de póker ni el libro mayor contable.

### 1.1 Alcance Obligatorio del Lanzamiento — Fase 1 (Sprints 1 a 6)
* **Acceso, Seguridad e Identidad (`Identity.Kyc`):** Registro, login, JWT (TTL $\le 15$ min) + *Refresh Rotation*, control de mayoría de edad (18+), verificación telefónica **SMS/OTP obligatoria** para *freerolls* y *Feature Flags* por país.
* **Motor Autoritativo de Póker (`Games.Poker` + `GameServer.Host`):** Texas Hold'em No-Limit (2 a 9 jugadores), `ISecureRng` (CSPRNG auditable), evaluador determinista de 7 cartas, `PotManager` con múltiples *side-pots*, temporizadores autoritativos y resincronización tras desconexión.
* **Modalidades Competitivas (`Competition.Arena`):** Mesas sociales rápidas, 1 vs. 1 (*Heads-Up*), Torneos Sit & Go (6 y 9 jugadores), Salas Privadas con código/enlace y **Torneos Gratuitos (*Freerolls*) con premios en efectivo/tarjetas regalo**.
* **Economía de Dos Carriles Incomunicados (`Finance.Ledger`):**
  * **Carril A (Social y VIP — `PLAY_CHIPS`):** Compra de fichas virtuales sin valor monetario (intransferibles y no retirables), cosméticos y suscripción VIP vía Apple IAP, Google Play Billing y Stripe (Web).
  * **Carril B (Premios Promocionales — `PROMO_PRIZE_USD`):** Premios de *freerolls* financiados desde `MarketingPrizePool`, reclamo vía portal web (`prizes.tudominio.com`), verificación KYC (`IKycProvider`), ventana antifraude obligatoria de **24–48 horas** y dispersión vía `IPayoutProvider`.
* **Núcleo Fase 2 Preparado pero Apagado (`REAL_TOKENS`):** Subcuentas `AvailableTokens`, `InPlayEscrow`, `WithdrawableTokens`, `BonusTokens`, cálculo de *rake*/*entry fee* y puerto `IPaymentGateway` implementados y probados en staging, bloqueados en producción tras `FeatureFlag:RealMoneyEnabled = false`.
* **Frontend Completo (Flutter + Portal Web):** `01. Inicio - Lobby`, `02. Arena - Competencias`, `03. Perfil - Comunidad`, `04. Billetera y Tienda Digital`, Mesa de Póker a $60\text{ fps}$ e interfaz de `prizes.tudominio.com`.
* **Antifraude y Observabilidad (`Security.AntiFraud`):** Correlación de IP y *device fingerprint*, bloqueo de cuentas duplicadas en la misma mesa/torneo, persistencia mano a mano (`hand_histories`), alertas heurísticas de *chip-dumping*, logs JSON con `CorrelationId` y backups PITR verificados.

### 1.2 Fuera del Alcance de las 11 Semanas (Post-Lanzamiento / Fase 2)
* Activación comercial de `REAL_TOKENS` (sujeta a los 3 gatillos, licencia y certificación RNG del Documento 03).
* Integración productiva con PSP *High-Risk* (MCC 7995) sobre `IPaymentGateway`.
* Nuevos juegos (Ajedrez, Billar, Dominó) sobre `Core.Gaming.Contracts`.
* Torneos Multi-Mesa masivos (MTT con balanceo dinámico de decenas/cientos de mesas).
* Motor antifraude predictivo basado en Machine Learning.

---

## 2. Registro de Decisiones Arquitectónicas Cerradas (ADRs)

### ADR-001: AWS + Amazon GameLift como Infraestructura Única (PlayFab Descartado) — *Superseded por ADR-008*
* **Decisión (histórica):** Todo el ecosistema corre sobre **AWS** usando **Amazon GameLift** (*Managed Containers* con procesos `.NET 9`) para servidores autoritativos de juego.
* **Estado:** reemplazada por **ADR-008** (stack gratuito `$0`: Vercel + Render + Neon + Supabase Storage). La regla de empaquetar múltiples mesas por contenedor `.NET 9` se conserva como criterio de eficiencia.

### ADR-002: Monolito Modular en .NET 9 con Puertos Multi-Juego
* **Decisión:** El backend central se construye como Monolito Modular bajo Clean/Onion Architecture (Protocolo `BETA`), desacoplado de `GameServer.Host`. Todo futuro juego implementa exclusivamente `Core.Gaming.Contracts`.

### ADR-003: Libro Mayor de Doble Partida con 3 Dominios Contables Aislados
* **Decisión:** Todo saldo deriva de asientos inmutables en PostgreSQL bajo la invariante estricta:
  $$\sum \text{Débitos} = \sum \text{Créditos}$$
* **Separación dura en dominio y BD:** Las cuentas de `PLAY_CHIPS`, `PROMO_PRIZE_USD` y `REAL_TOKENS` tienen dominio independiente. Se prohíbe cualquier asiento cruzado entre `PLAY_CHIPS` y premios/dinero real o transferencias P2P entre jugadores en Fase 1.

### ADR-004: Cliente Flutter Zero-Trust
* **Decisión:** El cliente Flutter solo renderiza estado y envía *intenciones*. El servidor autoritativo valida turnos, fondos, baraja (`ISecureRng`), evaluador de manos y botes, filtrando cartas privadas por conexión.

### ADR-005: Cortafuegos Legal de Fase 1 en Código
* **Decisión:** El dominio impide estructuralmente: (a) exigir compras o suscripción VIP para entrar a un *freeroll* con premio, (b) habilitar *rebuys* o *add-ons* pagados en *freerolls* con premio, y (c) transferir `PLAY_CHIPS` entre jugadores.

### ADR-006: Máquina de Estados de Premios y Portal Web Desacoplado
* **Decisión:** Ningún premio se liquida al instante. Todo pago recorre la máquina de estados:
  $$\text{Won} \rightarrow \text{PendingKyc} \rightarrow \text{AntiFraudAudit (24--48h)} \rightarrow \text{Approved} \rightarrow \text{PayoutQueued} \rightarrow \text{Disbursed} \rightarrow \text{Reconciled}$$
  La verificación KYC y la selección de cobro se ejecutan exclusivamente en `prizes.tudominio.com` para garantizar cumplimiento con Apple App Store y Google Play.

---

## 3. Arquitectura de Referencia

### 3.1 Topología Vigente (Stack Gratuito — `ADR-008`)

```text
[ Flutter Web: Vercel ]                [ Portal Web: prizes.tudominio.com (Vercel) ]
            |                                          |
            +--------------------+---------------------+
                                 v
              [ Render: WebApi.Gateway (.NET 9 Docker, HTTPS) ]
                                 |
                                 +--> [ Render: GameServer.Host (WebSocket TLS) ]
                                 |          (reemplaza a Amazon GameLift)
                                 v
              [ Neon: PostgreSQL 17 (endpoint pooled, migraciones 001/002) ]
                                 |
                                 +--> [ Supabase Storage: avatares (URL firmada) ]
                                 +--> [ Stripe Sandbox: Carril A, webhook idempotente ]
                                 +--> [ Env vars Render/Vercel + GitHub Secrets ]
                                 +--> [ GitHub Actions: build / test / format / deploy ]
```

> La topología AWS + Cloudflare que sigue se conserva como referencia histórica del diseño original (ver `ADR-001` superseded).

### 3.1.1 Topología Histórica (AWS + Cloudflare — referencia)

```text
[ Flutter: iOS / Android / Web ]          [ Portal Web: prizes.tudominio.com ]
                |                                          |
                +--------------------+---------------------+
                                     v
      [ Cloudflare: DNS, WAF, DDoS, Rate Limiting, Geo-Fencing, CDN ]
                                     |
          +--------------------------+----------------------------+
          | (HTTPS REST / SignalR)                                | (WebSocket TLS — Tiempo Real)
          v                                                       v
[ AWS ALB + ECS Fargate (.NET 9 API) ]              [ Amazon GameLift (.NET 9 Multi-Mesa) ]
          |                 |                                     |
          |                 +------------------+------------------+
          v                                    v
[ Amazon RDS PostgreSQL ]            [ Amazon ElastiCache Redis ]
 (Multi-AZ + PITR)                    (Lobby, Presencia, Rankings, Locks)
          |
          +---> [ Carril A: Apple IAP / Google Play Billing / Stripe ]
          +---> [ Carril B: IKycProvider (Sumsub/Veriff) + IPayoutProvider (Tremendous/Wise/Payoneer) ]
          +---> [ Fase 2 (Apagado): IPaymentGateway (High-Risk PSP) ]
          +---> [ AWS S3 (Presigned URLs) + KMS + Secrets Manager + CloudWatch/OTel ]
```

### 3.2 Estructura de la Solución Backend (.NET 9) y Propiedad por Módulo

```text
src/
|-- BuildingBlocks/
|   |-- Core.Domain/              # [Angel] Entity, ValueObject, UUIDv7, Result<T>, IDomainEvent
|   |-- Core.Infrastructure/      # [Angel] Persistence base (Npgsql), Outbox, Telemetry, FeatureFlags
|   `-- Core.Gaming.Contracts/    # [Angel] IGameEngine, IGameSession, ISecureRng, PlayerAction, MatchResult
|-- Modules/
|   |-- Identity.Kyc/             # [Angel] Auth JWT (<=15m), Refresh Rotation, 18+, SMS/OTP
|   |                             # [Ray]   Adaptador IKycProvider (Sumsub/Veriff)
|   |-- Finance.Ledger/           # [Ray]   Doble Partida (PLAY_CHIPS | PROMO_PRIZE_USD | REAL_TOKENS),
|   |                             #         IAP/Stripe Validator, PrizePayoutStateMachine, IPayoutProvider,
|   |                             #         IPaymentGateway (puerto Fase 2)
|   |-- Competition.Arena/        # [Angel] Coordinación de sesiones en GameServer.Host, control salas privadas
|   |                             # [Cristian] Motor Sit & Go / Freerolls, Lobby Redis, persistencia torneos
|   |-- Social.Profile/           # [Cristian] Esquemas/queries de perfil, XP, stats, historial, amigos, rankings Redis
|   |                             # [Angel]   Supabase Storage URLs firmadas (MIME real), moderación y rate-limit de chat
|   |-- Security.AntiFraud/       # [Angel]   Device fingerprint, IP velocity, bloqueo duplicados, reglas 24-48h
|   |                             # [Cristian] Tablas y consultas de auditoría antifraude
|   `-- Games.Poker/              # [Cristian] Domain puro: Deck, HandEvaluator (7 cartas), PotManager (Side-Pots), reglas
|                                 # [Angel]    Application en vivo: turnos autoritativos, timers, reconexión, ISecureRng
|-- GameServer.Host/              # [Angel] Host autoritativo .NET 9 + WebSocket nativo (Render en stack gratuito)
`-- WebApi.Gateway/               # [Angel] Endpoints API, validación de entrada, cero lógica de negocio
```

### 3.3 Estructura del Cliente (Flutter + Portal Web — Propiedad: Josué)

```text
lib/
|-- core/                         # HTTP/WS Client, Auth Interceptor (Refresh), Feature Flags, Theme, DI
|-- shared/                       # Widgets base, formateadores, avatares, badges legales
`-- features/
    |-- auth_onboarding/          # Registro 18+, Login, Verificación SMS/OTP
    |-- lobby/                    # Pantalla 01: Inicio - Lobby
    |-- arena/                    # Pantalla 02: Arena (Cash Social, 1v1, Sit & Go, Freerolls, Privadas)
    |-- profile/                  # Pantalla 03: Perfil, Estadísticas, Historial, Amigos, Rankings, Chat
    |-- wallet_store/             # Pantalla 04: Saldo PLAY_CHIPS, Tienda IAP/VIP, Estado de Premios
    `-- games/
        `-- poker/                # Mesa 60fps aislada (BLoC, animaciones, timers, reconexión)

web_portal/
`-- prizes_portal/                # UI Portal Web seguro (prizes.tudominio.com): KYC + cobro + estado 24-48h
```

---

## 4. Matriz de Propiedad Técnica y Fronteras Anti-Bloqueo

| Especialista | Rol y Propiedad Exclusiva | Módulos / Capas a Cargo | Frontera Anti-Bloqueo |
| :--- | :--- | :--- | :--- |
| **Angel** | **Arquitectura General, Seguridad, Protocolos, Monitoreo y Motor en Tiempo Real** | Terraform AWS + Cloudflare WAF, CI/CD, Observabilidad, `Identity.Kyc` (Auth/JWT/18+/OTP), `Security.AntiFraud`, `Core.Gaming.Contracts`, `ISecureRng`, `GameServer.Host` (GameLift, timers, reconexión, protocolo WS/SignalR) y orquestación de `Competition.Arena`. | Congela contratos OpenAPI/WS el Día 1 de cada sprint; consume el dominio puro de Cristian y las interfaces financieras de Ray sin acoplarse a sus implementaciones. |
| **Cristian** | **Base de Datos y Lógica Determinista del Juego** | Diseño, migraciones, índices, *pooling* y PITR en **PostgreSQL (RDS)** + estructuras en **Redis**; `Games.Poker.Domain` (evaluador de 7 cartas, reglas Texas Hold'em, `PotManager` y *side-pots*); motor de ciegas/premios de Sit & Go y *Freerolls*; `hand_histories`, `Social.Profile` (BD/queries) y rankings. | Entrega lógica de póker $100\%$ pura (sin red ni AWS) verificada por TDD ($\ge 95\%$) y co-diseña el esquema contable junto a Ray desde el Sprint 1. |
| **Ray** | **Pasarela de Pagos, Economía Digital y Dispersión de Premios** | `Finance.Ledger` (doble partida en 3 dominios), compras Carril A (Stripe, validación de recibos Apple IAP / Google Play), suscripción VIP, `IPaymentGateway` (Fase 2), `IPayoutProvider` (Tremendous/Wise/Payoneer), integración `IKycProvider` (Sumsub/Veriff), máquina de estados de premios y backend de `prizes.tudominio.com`. | Opera desde el Sprint 1 con billetera inicial y webhooks sandbox; integra *buy-in*/*cash-out* con mesas desde el Sprint 2. |
| **Josué** | **Frontend Completo (Flutter iOS, Android, Web + UI Portal de Premios)** | Toda la app en Flutter (*Feature-First*, Zero-Trust): Auth/18+/OTP, Mesa de Póker $60\text{ fps}$, **01. Lobby**, **02. Arena**, **03. Perfil**, **04. Billetera Digital**, SDKs cliente IAP/Stripe y vistas web de `prizes.tudominio.com`. | Arranca el Día 1 contra contratos congelados usando mocks y conecta contra AWS Staging a mitad de cada sprint. |

---

## 5. Criterios Globales de Aceptación por Sprint (Definition of Done)

Un sprint solo se cierra si cumple el $100\%$ de estos criterios (alineados al Documento 01):
1. **Entregable Vertical Funcional en Staging:** Los 4 especialistas entregan funcionalidad integrada y demostrable de extremo a extremo (App Flutter $\rightarrow$ Cloudflare $\rightarrow$ API/GameLift $\rightarrow$ PostgreSQL/Redis $\rightarrow$ Pagos/Premios).
2. **Protocolo `BETA` y `GAMMA`:** `NetArchTest` en verde, `TreatWarningsAsErrors=true`, `flutter analyze` con $0$ advertencias, complejidad ciclomática $\le 10$, cero *magic numbers* y cero `TODO` sin ticket.
3. **Cobertura TDD:** $\ge 95\%$ en `Games.Poker.Domain`, `Finance.Ledger` y `Security.AntiFraud`; $\ge 80\%$ global.
4. **Protocolo `DELTA`:** UUIDv7 en endpoints públicos, cero `SELECT *`, `Idempotency-Key` en webhooks/operaciones financieras, JWT $\le 15$ min + rotación, cero secretos en código.
5. **Observabilidad:** Logs JSON estructurados con `CorrelationId` y endpoints `/health` (*liveness*/*readiness*) activos.

---

## 6. Plan de Ejecución por Sprints (6 Sprints — 11 Semanas)

### Sprint 1 (Semana 1 — Duración: 1 semana)
**Objetivo:** Esqueleto Vivo End-to-End, Fundación AWS/Cloudflare, Billetera Inicial y Spike de Amazon GameLift.

**Entregable vertical funcional:** Un usuario mayor de 18 años se registra desde Flutter, recibe automáticamente su billetera balanceada con fichas sociales de bienvenida (`PLAY_CHIPS`), atraviesa Cloudflare hacia AWS y establece una sesión en tiempo real verificada contra Amazon GameLift.

| Especialista | Entregable Funcional Concreto |
| :--- | :--- |
| **Angel** | Provisionar AWS con Terraform (VPC, subredes privadas, RDS PostgreSQL, Redis, ECS Fargate, S3, KMS, Secrets Manager) + Cloudflare base; solución `.NET 9` modular con `NetArchTest` y pipeline CI/CD (`lint` $\rightarrow$ `test` $\rightarrow$ `build` $\rightarrow$ `deploy`); `Identity.Kyc` (registro 18+, login JWT $\le 15$ min + *refresh rotation*, *feature flags* por país con `RealMoneyEnabled = false`); **Spike de Amazon GameLift** (densidad objetivo de mesas por contenedor `.NET 9` y elección formal del protocolo WS/SignalR). |
| **Cristian** | Esquema base en PostgreSQL con UUIDv7 (`users`, tablas base de `ledger` acordadas con Ray, pipeline automatizado de migraciones); configuración inicial de ElastiCache Redis; primer bloque puro de `Games.Poker.Domain` (`Card`, `Deck`, `HandRank` con pruebas TDD). |
| **Ray** | Núcleo de `Finance.Ledger.Domain` (doble partida inmutable con cuentas estrictamente separadas `PLAY_CHIPS`, `PROMO_PRIZE_USD` y `REAL_TOKENS` apagado); provisión automática de billetera y acreditación de bono inicial `PLAY_CHIPS` al registrarse; endpoint de prueba de webhook firmado con `Idempotency-Key` en sandbox Stripe. |
| **Josué** | Arquitectura base Flutter (DI, interceptor JWT con rotación automática, navegación de las 4 pantallas); flujo funcional de Login y Registro con validación 18+; cabecera de saldo en vivo consumiendo la billetera de Ray; vista diagnóstica conectada en tiempo real al servidor GameLift de Angel. |

* **Criterios de Aceptación Integrados (`ALPHA`):**
  * `GIVEN` un usuario que declara edad $< 18$ años `WHEN` intenta registrarse desde Flutter vía Cloudflare `THEN` el backend responde `400 UNDERAGE_NOT_ALLOWED` sin persistir datos ni crear billetera.
  * `GIVEN` un usuario $\ge 18$ años que completa su registro `WHEN` inicia sesión `THEN` se persiste con UUIDv7, su cuenta contable se crea balanceada ($\sum \text{Débitos} = \sum \text{Créditos}$) con `PLAY_CHIPS` iniciales visibles en Flutter y recibe JWT ($\le 15$ min).
  * `GIVEN` un contenedor `.NET 9` desplegado en Amazon GameLift ejecutando múltiples sesiones simuladas `WHEN` $20$ clientes envían eventos concurrentes `THEN` la latencia p95 es $< 100\text{ ms}$ y quedan documentados el protocolo de transporte y la capacidad de mesas por instancia.

---

### Sprint 2 (Semanas 2 y 3 — Duración: 2 semanas)
**Objetivo:** Mesa Jugable de Texas Hold'em (2 a 9 Jugadores) con Movimiento Atómico de Fichas y Reconexión.

**Entregable vertical funcional:** Partida completa de Texas Hold'em en tiempo real desde Flutter contra Amazon GameLift con *buy-in* y *cash-out* atómicos de `PLAY_CHIPS` en PostgreSQL y recuperación limpia ante desconexiones.

| Especialista | Entregable Funcional Concreto |
| :--- | :--- |
| **Angel** | `Core.Gaming.Contracts` + `ISecureRng` (`RandomNumberGenerator` auditable); `GameServer.Host` en Amazon GameLift con máquina de estados autoritativa (`Waiting` $\rightarrow$ `PreFlop` $\rightarrow$ `Flop` $\rightarrow$ `Turn` $\rightarrow$ `River` $\rightarrow$ `Showdown`), temporizadores de turno (auto-check/fold), filtrado estricto de cartas privadas por conexión y protocolo de resincronización tras caída de red. |
| **Cristian** | Motor determinista completo en `Games.Poker.Domain`: evaluador de 7 cartas, reglas de *blinds*, *all-in*, *split pots* y `PotManager` con múltiples *side-pots* ($\ge 95\%$ TDD cubriendo escaleras bajas A-2-3-4-5, empates por *kicker* y $3+$ *all-in* desiguales); esquema de `hand_histories` en PostgreSQL. |
| **Ray** | Flujo financiero atómico de mesa (`Buy-In`, `Rebuy`, `Cash-Out`) transfiriendo `PLAY_CHIPS` entre `Available` e `InPlayEscrow` con bloqueo pesimista (`SELECT ... FOR UPDATE`), `Idempotency-Key` y servicio base de liquidación de mano; bloqueo duro de transferencias P2P entre jugadores. |
| **Josué** | Mesa interactiva de Póker en Flutter a $60\text{ fps}$ (2 a 9 asientos, reparto animado, fichas, slider de apuesta, botones rápidos `1/2 Pot`, `Pot`, `All-In`, temporizador de turno, indicador visual de reconexión y diálogo de entrada/salida con saldo de mesa). |

* **Criterios de Aceptación Integrados (`ALPHA`):**
  * `GIVEN` una mesa con 6 jugadores en `PLAY_CHIPS` donde 3 van *All-In* con stacks distintos `WHEN` concluye el Showdown `THEN` `PotManager` resuelve bote principal y *side-pots* en $< 10\text{ ms}$ con $0$ unidades perdidas y `Finance.Ledger` liquida los saldos exactos.
  * `GIVEN` un cliente Flutter inspeccionando el tráfico de red durante una mano `WHEN` recibe actualizaciones del servidor `THEN` únicamente recibe sus cartas privadas y las comunitarias públicas; jamás recibe cartas rivales ocultas ni el resto del mazo.
  * `GIVEN` un jugador que pierde señal durante su turno `WHEN` reconecta `THEN` recibe el estado autoritativo completo de la mesa sin desincronización visual.

---

### Sprint 3 (Semanas 4 y 5 — Duración: 2 semanas)
**Objetivo:** Monetización Social/VIP (Carril A), Billetera Digital, Persistencia de Manos y Reconciliación ante Caídas.

**Entregable vertical funcional:** El usuario compra paquetes de `PLAY_CHIPS` o membresía VIP desde la pantalla de Billetera (Stripe / Apple IAP / Google Play), consulta su historial contable paginado y el sistema recupera fondos automáticamente si un proceso de GameLift falla.

| Especialista | Entregable Funcional Concreto |
| :--- | :--- |
| **Angel** | Protocolo firmado de liquidación entre `GameServer.Host` y `Finance.Ledger` usando *Outbox Pattern*; coordinador de reconciliación automática ante terminación abrupta de nodos GameLift; logs JSON estructurados con `CorrelationId`, endpoints `/health` y dashboards iniciales en CloudWatch/OpenTelemetry. |
| **Cristian** | Persistencia transaccional mano a mano (`hand_histories` como *checkpoint* de recuperación); esquemas de BD para mesas, torneos e inscripciones; optimización e índices para consultas paginadas del libro mayor; lógica de dominio de reloj de ciegas y eliminaciones para Sit & Go. |
| **Ray** | Integración completa del Carril A (Stripe Checkout + validación servidor de recibos Apple IAP y Google Play Billing con `Idempotency-Key`); activación de membresía VIP; límites de compra; contrato `IPaymentGateway` y cálculo de *rake*/*entry fee* implementados y probados detrás de `FeatureFlag:RealMoneyEnabled = false`; pruebas de concurrencia ($50+$ peticiones simultáneas por cuenta). |
| **Josué** | Pantalla **04. Billetera y Tienda Digital** en Flutter (separación visual estricta entre `PLAY_CHIPS` y estado informativo de `PROMO_PRIZE_USD`, tienda de paquetes y VIP conectada a SDKs nativos IAP/Stripe sin violar políticas de tiendas, historial paginado de movimientos y límites de compra). |

* **Criterios de Aceptación Integrados (`ALPHA`):**
  * `GIVEN` un webhook de Stripe o recibo IAP entregado 3 veces con el mismo `Idempotency-Key` `WHEN` `Finance.Ledger` lo procesa `THEN` acredita `PLAY_CHIPS` exactamente una vez y devuelve `200 OK` idempotente en reintentos.
  * `GIVEN` un jugador con $1,000$ fichas que dispara dos *buy-ins* concurrentes de $800$ `WHEN` compiten en el mismo milisegundo `THEN` solo uno reserva en `InPlayEscrow`, el segundo falla con `INSUFFICIENT_FUNDS` y $\sum \text{Débitos} = \sum \text{Créditos}$ se mantiene exacto.
  * `GIVEN` la caída forzada de un contenedor de GameLift con jugadores sentados `WHEN` corre la reconciliación automática `THEN` los fondos en `InPlayEscrow` regresan al último *checkpoint* confirmado en `hand_histories`.

---

### Sprint 4 (Semanas 6 y 7 — Duración: 2 semanas)
**Objetivo:** Lobby en Vivo, Arena de Competencias, Sit & Go, Salas Privadas y Motor de *Freerolls* (Carril B).

**Entregable vertical funcional:** Flujo competitivo completo desde el Lobby hasta la premiación de torneos Sit & Go y *Freerolls* gratuitos (con SMS/OTP y cortafuegos legal activo), generando premios trazables en `PROMO_PRIZE_USD`.

| Especialista | Entregable Funcional Concreto |
| :--- | :--- |
| **Angel** | Orquestador `Competition.Arena` integrado con Amazon GameLift (asignación dinámica de sesiones para Cash Social, 1 vs. 1, Sit & Go, *Freerolls* y Salas Privadas); validación `403 FORBIDDEN` en salas privadas; verificación **SMS/OTP obligatoria** en `Identity.Kyc` como requisito de ingreso a *Freerolls*. |
| **Cristian** | Motor determinista de torneos Sit & Go (6 y 9 jugadores) y *Freerolls* (subida de ciegas, eliminación y tabla de premios); estado de lobby y presencia en tiempo real sobre Redis; persistencia de salas privadas, códigos de invitación y resultados de torneos en PostgreSQL. |
| **Ray** | Contabilidad del Carril B (`MarketingPrizePool` $\rightarrow$ `PROMO_PRIZE_USD`) con bloqueo en dominio y SQL ante cualquier cruce con `PLAY_CHIPS` o requisitos VIP/rebuys pagados; máquina de estados `PrizePayoutStateMachine` (`Won` $\rightarrow$ `PendingKyc` $\rightarrow$ `AntiFraudAudit` $\rightarrow$ `Approved` $\rightarrow$ `PayoutQueued` $\rightarrow$ `Disbursed` $\rightarrow$ `Reconciled`); integración sandbox de `IPayoutProvider` (Tremendous / Wise). |
| **Josué** | Pantallas **01. Inicio - Lobby** (Póker activo + espacios escalables para Ajedrez/Billar, jugadores conectados y acceso rápido) y **02. Arena - Competencias** (filtros por Cash Social, 1v1, Sit & Go, Salas Privadas y *Freerolls* con visor de Bases Oficiales, descargo de Apple/Google y verificación SMS/OTP). |

* **Criterios de Aceptación Integrados (`ALPHA`):**
  * `GIVEN` un usuario gratuito ($0$ `PLAY_CHIPS`, sin VIP) con teléfono verificado por SMS/OTP `WHEN` se inscribe a un *Freeroll* con cupo disponible `THEN` recibe asiento en igualdad exacta de fichas iniciales frente a usuarios VIP y, al ganar, su premio queda registrado en estado `Won` contra `MarketingPrizePool`.
  * `GIVEN` un administrador intentando activar `AllowPaidRebuy = true` o `VipOnly = true` en un *Freeroll* con premio real `WHEN` guarda la configuración `THEN` el dominio la rechaza por violación del Cortafuegos Legal de Fase 1.
  * `GIVEN` una sala privada 1 vs. 1 `WHEN` un usuario sin código o enlace válido intenta unirse `THEN` el servidor rechaza la solicitud con `403 FORBIDDEN`.

---

### Sprint 5 (Semanas 8 y 9 — Duración: 2 semanas)
**Objetivo:** Perfil, Comunidad, Antifraude en Tiempo Real, Portal Web (`prizes.tudominio.com`), KYC y Dispersión de Premios (24–48 h).

**Entregable vertical funcional:** Módulo social y rankings en vivo, antifraude bloqueando multicuentas en mesa y flujo completo de reclamo de premios desde `prizes.tudominio.com` con verificación KYC y ventana obligatoria de auditoría de 24–48 horas.

| Especialista | Entregable Funcional Concreto |
| :--- | :--- |
| **Angel** | Motor `Security.AntiFraud` (correlación de IP y *device fingerprint*, bloqueo en tiempo real de dos cuentas con misma IP o dispositivo en la misma mesa/*freeroll*, detección heurística de *chip-dumping* y validación de ventana 24–48 h); *presigned URLs* S3 (TTL $\le 15$ min + validación MIME real) para avatares; moderación y *rate limiting* de chat en mesa. |
| **Cristian** | Esquemas y consultas de `Social.Profile` (XP/niveles, estadísticas de póker, logros, historial consultable de manos, grafo de amigos y logs de chat); rankings semanales y por país en **Redis Sorted Sets**; tablas e índices de eventos de auditoría antifraude. |
| **Ray** | Integración productiva/sandbox de `IKycProvider` (Sumsub / Veriff); validación estricta de titularidad AML (cero desembolsos a cuentas de terceros); backend completo de `prizes.tudominio.com` y panel interno de aprobación 24–48 h; dispersión vía `IPayoutProvider` (tarjetas regalo $< \text{USD } 50$, transferencia $\ge \text{USD } 50$) con conciliación automática. |
| **Josué** | Pantalla **03. Perfil - Comunidad** (avatar, estadísticas, logros, historial, amigos, invitaciones, rankings y chat con *mute*), enlace seguro para ganadores desde Pantalla 04 e interfaz web completa del portal `prizes.tudominio.com` (estado del premio, flujo KYC y selección de cobro fuera de las tiendas). |

* **Criterios de Aceptación Integrados (`ALPHA`):**
  * `GIVEN` dos cuentas distintas compartiendo IP pública o *device fingerprint* `WHEN` la segunda intenta entrar a la misma mesa o *Freeroll* que la primera `THEN` `Security.AntiFraud` bloquea el asiento con `403 ANTIFRAUD_POLICY_BLOCK` y registra evento de auditoría.
  * `GIVEN` un ganador de *Freeroll* sin `KYC_VERIFIED` o dentro de la ventana `AntiFraudAudit` (24–48 h) `WHEN` solicita desembolso en `prizes.tudominio.com` `THEN` `Finance.Ledger` bloquea el paso a `PayoutQueued`.
  * `GIVEN` un ganador verificado que ingresa una cuenta bancaria cuyo titular no coincide con su identidad KYC `WHEN` intenta confirmar el cobro `THEN` el sistema rechaza la dispersión por regla AML de titularidad estricta.

---

### Sprint 6 (Semanas 10 y 11 — Duración: 2 semanas)
**Objetivo:** Endurecimiento (Hardening), Carga Masiva (3,000 Bots), Disaster Recovery (PITR) y Release Candidate Fase 1 ($\ge 90\%$).

**Entregable vertical funcional:** Plataforma endurecida en producción, simulacro de recuperación de desastres aprobado, prueba de estrés superada sin descuadres contables y builds firmados enviados a App Store, Google Play y Web.

| Especialista | Entregable Funcional Concreto |
| :--- | :--- |
| **Angel** | Endurecimiento de **Cloudflare WAF** (anti-bot, *rate limiting* estricto en auth/OTP/wallet, *geo-fencing* según *Legal Opinion*); cierre de auditoría OWASP API Top 10; pruebas de carga con bots headless ($\ge 500$ mesas / $\sim 3,000$ jugadores concurrentes, p95 $< 150\text{ ms}$) y prueba de caos (caída forzada de 1 tarea ECS + 1 contenedor GameLift); alertas P1 en CloudWatch/Grafana y Runbook operativo ($\le 5$ pasos por procedimiento). |
| **Cristian** | Simulacro real de restauración **PITR en RDS PostgreSQL** validando RTO/RPO; afinación de *connection pooling* (RDS Proxy/PgBouncer) e índices bajo carga de $3,000$ bots; estrategia de particionamiento y archivado de `hand_histories` y `ledger_entries`. |
| **Ray** | Auditoría de estrés financiero (concurrencia extrema en compras, *buy-ins* y premios); pruebas de ataques de repetición sobre webhooks; job continuo de vigilancia contable con alerta crítica P1 si $\sum \text{Débitos} \ne \sum \text{Créditos}$ o si `MarketingPrizePool` supera tope; verificación formal en Staging de aislamiento total de `REAL_TOKENS` (`RealMoneyEnabled = false`). |
| **Josué** | Optimización final de rendimiento Flutter ($60\text{ fps}$ en gama media, tamaño de bundle, resiliencia en 4G inestable); verificación final de cumplimiento Apple App Store / Google Play (bases visibles, descargo oficial, cero vínculo IAP–premios) y generación de builds firmados (Android AAB, iOS IPA, Web). |

* **Criterios de Aceptación Integrados (`ALPHA`):**
  * `GIVEN` $3,000$ bots ejecutando partidas, compras y torneos bajo la terminación abrupta de 1 contenedor API y 1 nodo GameLift `WHEN` corre la prueba de estrés `THEN` el sistema autoescala, mantiene disponibilidad $\ge 99.9\%$, latencia p95 $< 150\text{ ms}$ y descuadre contable $= 0$.
  * `GIVEN` tráfico proveniente de una jurisdicción bloqueada en Cloudflare `WHEN` intenta participar en un *Freeroll* con premio `THEN` es bloqueado automáticamente en borde y backend.
  * `GIVEN` un simulacro de corrupción de datos en Staging `WHEN` se ejecuta el procedimiento PITR del Runbook `THEN` la base de datos se restaura íntegra sin pérdida de asientos confirmados.

---

## 7. Guardarraíles Operativos y Checklist Pre-Sprint 1

### 7.1 Guardarraíles de Capacidad del Equipo
* **Protección de foco para Angel:** Al concentrar Arquitectura, Seguridad, Infraestructura y `GameServer.Host`, Angel **no interviene** en lógica pura de reglas de póker/scripts de BD (propiedad de **Cristian**) ni en código de pasarelas/webhooks/KYC (propiedad de **Ray**). Su prioridad absoluta es mantener contratos claros, seguridad blindada y Staging desplegable todos los días.
* **Protección de ruta crítica para Josué:** Al ser el único especialista de Frontend para iOS, Android, Web y `prizes.tudominio.com`, los wireframes/assets mínimos de mesa y las 4 pantallas deben entregarse antes de cerrar el Sprint 1; en su defecto, el Sprint 2 priorizará componentes funcionales limpios antes que pulido visual avanzado.

### 7.2 Insumos Cerrados Requeridos Antes de Iniciar Bloques Críticos

| # | Insumo Requerido | Responsable de Entrega | Receptor Técnico | Fecha Límite |
| :---: | :--- | :--- | :--- | :--- |
| 1 | **Lista inicial de países permitidos/bloqueados** (según *Legal Opinion* Fase 1) | Angel + Abogado | **Angel** (Cloudflare *geo-fencing*) | Fin Semana 1 |
| 2 | **Nombre comercial, moneda social (`PLAY_CHIPS`) y paquetes VIP** | Angel / Producto | **Ray** (SKUs) + **Josué** (Tienda UI) | Inicio Sprint 2 |
| 3 | **Diseño UI/UX (Figma) y assets de mesa** (cartas, fichas, avatares base) | Diseño / Producto | **Josué** (Mesa 60 fps y 4 pantallas) | Inicio Sprint 2 |
| 4 | **Credenciales sandbox de Stripe, Apple/Google, `IKycProvider` e `IPayoutProvider`** | Angel + Administración | **Ray** (Pasarelas/KYC) + **Josué** (SDKs IAP) | Inicio Sprint 2 / 3 |
| 5 | **Definición del segundo juego de Fase 2** (Ajedrez o Billar) | Angel + Cristian | **Angel** (`Core.Gaming.Contracts`) + **Cristian** (Esquema multi-juego) | Inicio Sprint 2 |