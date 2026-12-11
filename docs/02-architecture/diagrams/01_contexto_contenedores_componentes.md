# 01 — Contexto, Contenedores y Componentes (C4)

> **Estado:** D-01 a D-03 mezclan lo implementado en Sprint 1 con el objetivo cerrado del Plan Maestro. D-04 es el flujo real de registro.
> **Fuente:** `docs/02-architecture/02_plan_maestro_arquitectura_y_sprints_v2_1_0.md`, `src/WebApi.Gateway/`, `src/GameServer.Host/`, `infra/terraform/environments/staging/`.

---

## D-01 — Contexto del Sistema (C4 Nivel 1)

**Pregunta:** ¿Quién interactúa con la plataforma y de qué sistemas externos depende?

```mermaid
C4Context
  title AlrPokerPlatform — Contexto (Fase 1)

  Person(player, "Jugador", "Mayor de 18 años. Usa Flutter en iOS, Android o Web.")
  Person(winner, "Ganador de Freeroll", "Reclama su premio promocional en el portal web.")
  Person(admin, "Operador / Antifraude", "Revisa colas de premios, KYC y eventos de auditoría.")
  Person(dev, "Equipo ALR", "Angel, Cristian, Ray y Josué: construyen y operan la plataforma.")

  System(platform, "AlrPokerPlatform", "Monolito modular .NET 9 + Amazon GameLift + Flutter. Póker Texas Hold'em y competencias.")

  System_Ext(cloudflare, "Cloudflare", "DNS, WAF, DDoS, rate limiting, geo-fencing y CDN.")
  System_Ext(stores, "Apple App Store / Google Play", "Distribución de la app y compras IAP de PLAY_CHIPS/VIP.")
  System_Ext(stripe, "Stripe", "Checkout web y webhooks firmados del Carril A.")
  System_Ext(kyc, "Proveedor KYC", "Sumsub o Veriff: verificación de identidad y AML.")
  System_Ext(payout, "Proveedor de dispersión", "Tremendous, Wise o Payoneer: premios PROMO_PRIZE_USD.")
  System_Ext(aws, "AWS", "ECS Fargate, RDS PostgreSQL 17, ElastiCache Redis 7, S3, KMS, Secrets Manager, CloudWatch y GameLift.")

  Rel(player, cloudflare, "HTTPS REST / WSS", "TLS 1.2+")
  Rel(winner, cloudflare, "HTTPS", "Portal prizes.tudominio.com")
  Rel(admin, cloudflare, "HTTPS", "Panel interno")
  Rel(dev, platform, "CI/CD, Terraform, observabilidad", "GitHub Actions + OIDC")
  Rel(cloudflare, platform, "Proxy, WAF y geo-fencing", "HTTPS / WSS")
  Rel(platform, stores, "Valida recibos IAP", "Server-to-server")
  Rel(platform, stripe, "Checkout + webhooks", "HTTPS firmado")
  Rel(platform, kyc, "Sesiones de verificación", "API REST")
  Rel(platform, payout, "Cola de dispersión", "API REST")
  Rel(platform, aws, "Cómputo, datos y secretos", "IAM / VPC privada")
```

**Riesgo a vigilar:** el jugador nunca debe hablar directo con RDS, Redis o GameLift sin pasar por Cloudflare + API/ticket firmado (`ADR-004`).

---

## D-02 — Contenedores (C4 Nivel 2)

**Pregunta:** ¿Qué procesos/almacenes componen la plataforma y cómo se comunican?

```mermaid
C4Container
  title AlrPokerPlatform — Contenedores (Fase 1)

  Person(player, "Jugador", "Flutter iOS / Android / Web")
  Person(winner, "Ganador", "Portal web de premios")

  System_Boundary(edge, "Borde Cloudflare") {
    Container(cf, "Cloudflare Edge", "WAF / DNS / CDN", "TLS, DDoS, rate limiting, geo-fencing y proxy WebSocket.")
  }

  System_Boundary(aws, "AWS — VPC privada") {
    Container(alb, "Application Load Balancer", "AWS ALB", "Expone únicamente HTTPS hacia ECS Fargate.")
    Container(webapi, "WebApi.Gateway", ".NET 9 / ASP.NET Core", "Auth, JWT, ticket GameLift, health checks y composición. Sin lógica de negocio.")
    Container(gameserver, "GameServer.Host", ".NET 9 + GameLift Server SDK", "Servidor autoritativo multi-mesa: baraja, turnos, timers y reconexión.")
    ContainerDb(rds, "RDS PostgreSQL 17", "Multi-AZ + PITR", "Identidad, feature flags, ledger inmutable, webhooks y datos de juego.")
    ContainerDb(redis, "ElastiCache Redis 7", "Cifrado en tránsito/reposo", "Lobby, presencia, rankings, locks y caché de sesión.")
    Container(s3, "S3 Avatares", "Bucket privado", "Objetos con presigned URLs de TTL corto.")
    Container(secrets, "KMS + Secrets Manager", "Cifrado gestionado", "JWT, Stripe webhook, Redis auth y credenciales RDS.")
  }

  System_Boundary(external, "Sistemas externos") {
    System_Ext(stores, "Apple / Google", "IAP y distribución")
    System_Ext(stripe, "Stripe", "Checkout y webhooks")
    System_Ext(kyc, "KYC Provider", "Identidad / AML")
    System_Ext(payout, "Payout Provider", "Dispersión de premios")
  }

  Container(portal, "prizes.tudominio.com", "Web segura", "Reclamo, KYC, selección de cobro y estado 24–48 h.")
  Container(flutter, "App Flutter", "Dart / BLoC", "4 pantallas + mesa de póker 60 fps. Zero-Trust: solo renderiza estado.")

  Rel(player, flutter, "Usa")
  Rel(winner, portal, "Reclama premio")
  Rel(flutter, cf, "HTTPS / WSS")
  Rel(portal, cf, "HTTPS")
  Rel(cf, alb, "Proxy")
  Rel(alb, webapi, "HTTP 8080", "Subred privada")
  Rel(webapi, rds, "SQL parametrizado", "TLS")
  Rel(webapi, redis, "Comandos", "TLS")
  Rel(webapi, flutter, "Entrega ticket HMAC de corta vida", "JSON")
  Rel(flutter, gameserver, "Abre WSS con el ticket", "TLS")
  Rel(gameserver, rds, "Checkpoints de mano", "TLS")
  Rel(gameserver, redis, "Presencia / locks", "TLS")
  Rel(webapi, s3, "Presigned URLs", "HTTPS")
  Rel(webapi, secrets, "Lee secretos", "IAM")
  Rel(webapi, stores, "Valida recibos", "Server-to-server")
  Rel(webapi, stripe, "Webhooks", "Firma HMAC")
  Rel(webapi, kyc, "Sesión KYC", "API")
  Rel(webapi, payout, "Cola de pago", "API")
```

**Riesgo a vigilar:** `WebApi.Gateway` no debe abrir conexiones directas a `Npgsql`/`StackExchange.Redis`; eso viola `BETA` y lo bloquea `Architecture.Tests`.

---

## D-03 — Componentes de `WebApi.Gateway` y módulos

**Pregunta:** ¿Cómo se descompone la API y qué módulos de aplicación/dominio consume?

```mermaid
C4Component
  title WebApi.Gateway — Componentes (Sprint 1 + objetivo)

  Container_Boundary(api, "WebApi.Gateway") {
    Component(corr, "CorrelationMiddleware", "Middleware", "Genera/propaga X-Correlation-Id y logs JSON.")
    Component(authEp, "AuthEndpoints", "Minimal API", "POST /api/v1/auth/register, /login, /refresh.")
    Component(gameEp, "GameLiftEndpoints", "Minimal API", "POST /api/v1/gamelift/sessions con Bearer JWT.")
    Component(health, "HealthChecks", "ASP.NET Core", "GET /health/live y /health/ready.")
    Component(meta, "ContractsMeta", "Endpoint", "GET /api/v1/contracts/meta.")
    Component(jwt, "JwtAuthentication", "JWT Bearer", "Valida issuer, audience, firma y lifetime.")
    Component(ticket, "HmacGameSessionTicketService", "HMAC-SHA256", "Emite y verifica tickets de sesión GameLift.")
  }

  Container_Boundary(identity, "Identity.Kyc.Application") {
    Component(authSvc, "AuthService", "Caso de uso", "Orquesta Register / Login / Refresh.")
    Component(portsId, "Puertos de identidad", "Interfaces", "IUserRepository, IRefreshTokenRepository, IPasswordHasher, IAccessTokenIssuer, IWelcomeWalletProvisioner.")
  }

  Container_Boundary(identityDomain, "Identity.Kyc.Domain") {
    Component(user, "User", "AggregateRoot", "18+, email único, país ISO, KYC y estado activo.")
    Component(token, "RefreshToken", "Entity", "Hash SHA-256, familia, rotación y revocación.")
    Component(flags, "CountryFeatureFlags", "ValueObject", "Social, freerolls y RealMoneyEnabled por país.")
  }

  Container_Boundary(finance, "Finance.Ledger") {
    Component(ledgerDomain, "LedgerAccount / LedgerTransaction", "Domain", "Doble partida inmutable y 3 dominios aislados.")
    Component(financePorts, "ILedgerRepository / IPaymentGateway / IPayoutProvider", "Application", "Puertos de persistencia y pasarelas.")
  }

  Container_Boundary(poker, "Games.Poker") {
    Component(deck, "Deck / Card", "Domain", "Baraja determinista de 52 cartas y Fisher-Yates con RNG inyectado.")
    Component(pokerSession, "IPokerTableSession", "Application", "Puerto de mesa que consume Core.Gaming.Contracts.")
  }

  Container_Boundary(contracts, "Core.Gaming.Contracts") {
    Component(igm, "IGameEngine / IGameSession", "Contrato", "Punto de extensión multi-juego.")
    Component(rng, "ISecureRng", "Contrato", "CSPRNG auditable.")
    Component(playerAction, "PlayerAction / MatchResult", "DTO", "Intención del cliente y resultado de partida.")
  }

  Rel(authEp, authSvc, "Comando")
  Rel(gameEp, ticket, "Issue(playerId, tableId, mode)")
  Rel(authSvc, portsId, "Usa")
  Rel(portsId, user, "Persiste/lee")
  Rel(portsId, token, "Rota/revoca")
  Rel(authSvc, flags, "Valida país")
  Rel(authSvc, financePorts, "IWelcomeWalletProvisioner")
  Rel(pokerSession, deck, "Orquesta")
  Rel(pokerSession, igm, "Implementa")
  Rel(pokerSession, rng, "Consume")
  Rel(corr, authEp, "Envuelve")
  Rel(jwt, gameEp, "Protege")
```

**Riesgo a vigilar:** `GameLiftEndpoints` solo firma un ticket de corta vida; la autorización real de asiento y turno pertenece a `GameServer.Host`.

---

## D-04 — Vista dinámica: registro, bono y sesión

**Pregunta:** ¿Qué ocurre, en orden, cuando un mayor de 18 años se registra?

```mermaid
C4Dynamic
  title Registro 18+ → billetera PLAY_CHIPS → JWT

  Person(player, "Jugador")
  Container(cf, "Cloudflare Edge", "WAF")
  Container(webapi, "WebApi.Gateway", ".NET 9")
  Container(auth, "AuthService", "Application")
  ContainerDb(rds, "RDS PostgreSQL", "Datos")
  Container(wallet, "WelcomeWalletProvisioner", "Finance.Ledger")
  Container(jwt, "JwtAccessTokenIssuer", "Security")

  Rel(player, cf, "1. POST /api/v1/auth/register")
  Rel(cf, webapi, "2. Proxy + WAF")
  Rel(webapi, auth, "3. RegisterUserCommand")
  Rel(auth, rds, "4. Valida país y email; persiste usuario")
  Rel(auth, wallet, "5. Provisiona bono (Idempotency-Key welcome-bonus:userId)")
  Rel(wallet, rds, "6. Asiento balanceado PLAY_CHIPS")
  Rel(auth, jwt, "7. Emite access token ≤ 15 min")
  Rel(auth, webapi, "8. Access + refresh + feature flags")
  Rel(webapi, player, "9. 200 OK AuthSessionResponse")
```

**Nota:** si el país no está habilitado, el email ya existe, el usuario es menor de 18 o falla la billetera, la transacción se revierte y no se persiste usuario parcial.

---

## Enlaces

- [02 — Arquitectura backend Clean/Onion](./02_arquitectura_backend_clean.md)
- [04 — Flujos de secuencia](./04_flujos_secuencia.md)
- [06 — Despliegue AWS, CI/CD y seguridad](./06_despliegue_aws_cicd_seguridad.md)
