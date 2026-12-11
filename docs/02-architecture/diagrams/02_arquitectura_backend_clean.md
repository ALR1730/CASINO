# 02 — Arquitectura Backend Clean/Onion (`BETA`)

> **Estado:** D-05 y D-06 reflejan la solución actual. D-07 y D-08 son contratos definidos; los adaptadores productivos se completan en Sprints 2–5.
> **Fuente:** `AlrPokerPlatform.sln`, `src/*/*.csproj`, `tests/Architecture.Tests/`, `docs/01-governance/01_gobernanza_ingenieria_y_estandares_alr.md`.

---

## D-05 — Capas y regla de dependencia

**Pregunta:** ¿Hacia dónde pueden apuntar las dependencias y qué está prohibido?

```mermaid
flowchart TB
  subgraph Delivery["Delivery / Composition Root"]
    WebApi["WebApi.Gateway<br/>Minimal API + JWT + health"]
    GameHost["GameServer.Host<br/>GameLift autoritativo"]
    Flutter["Flutter / Portal<br/>UI Zero-Trust"]
  end

  subgraph Infrastructure["Infrastructure"]
    IdInfra["Identity.Kyc.Infrastructure"]
    FinInfra["Finance.Ledger.Infrastructure"]
    CoreInfra["Core.Infrastructure<br/>RNG CSPRNG, telemetría"]
  end

  subgraph Application["Application"]
    IdApp["Identity.Kyc.Application<br/>casos de uso + puertos"]
    FinApp["Finance.Ledger.Application<br/>ledger + pasarelas"]
    PokerApp["Games.Poker.Application<br/>puerto de mesa"]
  end

  subgraph Domain["Domain — cero dependencias externas"]
    IdDomain["Identity.Kyc.Domain<br/>User, RefreshToken, Flags"]
    FinDomain["Finance.Ledger.Domain<br/>cuentas, transacciones, asientos"]
    PokerDomain["Games.Poker.Domain<br/>Card, Deck, HandRank"]
    CoreDomain["Core.Domain<br/>Entity, Result, UUIDv7"]
  end

  Flutter -->|HTTPS/WSS| WebApi
  WebApi --> IdApp
  WebApi --> PokerApp
  GameHost --> PokerApp
  GameHost --> PokerDomain

  IdInfra -.->|implementa puertos| IdApp
  FinInfra -.->|implementa puertos| FinApp
  CoreInfra -.->|implementa| CoreDomain
  IdApp --> IdDomain
  FinApp --> FinDomain
  PokerApp --> PokerDomain
  IdDomain --> CoreDomain
  FinDomain --> CoreDomain
  PokerDomain --> CoreDomain

  Rule["Regla BETA:<br/>Delivery NO importa Infrastructure.<br/>Domain NO importa EF, Npgsql, Redis, AWS ni ASP.NET."]
  Rule:::forbidden
  WebApi -.->|PROHIBIDO| FinInfra
  WebApi -.->|PROHIBIDO| CoreInfra

  classDef forbidden fill:#f8d7da,stroke:#dc3545,color:#000,stroke-width:2px
  class WebApi,GameHost,Flutter delivery
  class IdInfra,FinInfra,CoreInfra infra
  class IdApp,FinApp,PokerApp app
  class IdDomain,FinDomain,PokerDomain,CoreDomain domain
  classDef delivery fill:#dbeafe,stroke:#2563eb,color:#000
  classDef infra fill:#fef3c7,stroke:#d97706,color:#000
  classDef app fill:#dcfce7,stroke:#16a34a,color:#000
  classDef domain fill:#ede9fe,stroke:#7c3aed,color:#000
```

**Verificación automática:** `tests/Architecture.Tests/LayerDependencyTests.cs` falla si un `*.Domain` referencia `Microsoft.EntityFrameworkCore`, `Npgsql`, `StackExchange.Redis`, `Amazon.GameLift`, `WebApi.Gateway`, `GameServer.Host` o `Core.Infrastructure`.

---

## D-06 — Mapa de módulos y dependencias

**Pregunta:** ¿Qué proyectos existen, cuáles están implementados y cómo se acoplan?

```mermaid
flowchart LR
  subgraph BB["BuildingBlocks"]
    CoreDomain["Core.Domain"]
    CoreContracts["Core.Gaming.Contracts"]
    CoreInfra["Core.Infrastructure"]
  end

  subgraph Mods["Módulos de negocio"]
    Identity["Identity.Kyc"]
    Finance["Finance.Ledger"]
    Poker["Games.Poker"]
    Arena["Competition.Arena"]
    Profile["Social.Profile"]
    AntiFraud["Security.AntiFraud"]
  end

  subgraph Hosts["Delivery"]
    WebApi["WebApi.Gateway"]
    GameHost["GameServer.Host"]
  end

  CoreContracts --> CoreDomain
  CoreInfra --> CoreDomain

  Identity --> CoreDomain
  Finance --> CoreDomain
  Poker --> CoreDomain
  Poker --> CoreContracts
  GameHost --> CoreContracts
  GameHost --> Poker

  WebApi --> Identity
  WebApi --> CoreContracts

  Arena -.-> CoreContracts
  Arena -.-> Poker
  Arena -.-> Finance
  Profile -.-> Identity
  AntiFraud -.-> Identity
  AntiFraud -.-> CoreDomain

  Identity -.->|IWelcomeWalletProvisioner| Finance
  Poker -.->|liquidación de mano| Finance

  classDef implemented fill:#dcfce7,stroke:#16a34a,color:#000
  classDef contract fill:#fef3c7,stroke:#d97706,color:#000
  classDef objective fill:#e5e7eb,stroke:#6b7280,color:#000,stroke-dasharray: 5 5
  class CoreDomain,CoreContracts,Identity,Finance,Poker,WebApi,GameHost implemented
  class CoreInfra contract
  class Arena,Profile,AntiFraud objective
```

**Lectura:** `WebApi.Gateway` referencia `Identity.Kyc.Application` y `Core.Gaming.Contracts`, nunca `*.Infrastructure`. `Competition.Arena`, `Social.Profile` y `Security.AntiFraud` existen como carpeta documental y se implementan en Sprints 4–5.

---

## D-07 — Puertos y adaptadores por módulo

**Pregunta:** ¿Qué interfaces definen los casos de uso y quién las implementa?

```mermaid
flowchart LR
  subgraph IdentityApp["Identity.Kyc.Application — puertos"]
    IUser["IUserRepository"]
    IFlags["ICountryFeatureFlagRepository"]
    IRefresh["IRefreshTokenRepository"]
    IHash["IPasswordHasher"]
    IJwt["IAccessTokenIssuer"]
    IProt["IRefreshTokenProtector"]
    IWallet["IWelcomeWalletProvisioner"]
    IUow["IIdentityUnitOfWork"]
    IKyc["IKycProvider"]
  end

  subgraph IdentityInfra["Identity.Kyc.Infrastructure / WebApi"]
    UserPg["UserRepository PostgreSQL<br/>OBJETIVO Sprint 2"]
    FlagsPg["CountryFeatureFlagsRepository<br/>OBJETIVO Sprint 2"]
    RefreshPg["RefreshTokenRepository<br/>OBJETIVO Sprint 2"]
    Argon["Argon2PasswordHasher<br/>IMPLEMENTADO"]
    JwtIssuer["JwtAccessTokenIssuer<br/>IMPLEMENTADO"]
    Sha["Sha256RefreshTokenProtector<br/>IMPLEMENTADO"]
    WalletAdapter["WelcomeWalletProvisioner<br/>OBJETIVO Sprint 1/2"]
    InMemory["Repos InMemory<br/>solo Development"]
    KycAdapter["Sumsub/Veriff Adapter<br/>OBJETIVO Sprint 5"]
  end

  IUser -.-> UserPg
  IUser -.-> InMemory
  IFlags -.-> FlagsPg
  IFlags -.-> InMemory
  IRefresh -.-> RefreshPg
  IRefresh -.-> InMemory
  IHash -.-> Argon
  IJwt -.-> JwtIssuer
  IProt -.-> Sha
  IWallet -.-> WalletAdapter
  IWallet -.-> InMemory
  IKyc -.-> KycAdapter

  subgraph FinanceApp["Finance.Ledger.Application — puertos"]
    ILedger["ILedgerRepository"]
    IPay["IPaymentGateway<br/>FASE 2 / Stripe"]
    IPayout["IPayoutProvider"]
    IHook["IWebhookIdempotencyStore"]
  end

  subgraph FinanceInfra["Finance.Ledger.Infrastructure"]
    LedgerPg["LedgerRepository PostgreSQL<br/>OBJETIVO Sprint 2"]
    Stripe["StripePaymentGateway<br/>OBJETIVO Sprint 3"]
    Payout["Tremendous/Wise Payout<br/>OBJETIVO Sprint 4"]
    HooksPg["ProcessedWebhooksStore<br/>OBJETIVO Sprint 3"]
  end

  ILedger -.-> LedgerPg
  IPay -.-> Stripe
  IPayout -.-> Payout
  IHook -.-> HooksPg

  classDef implemented fill:#dcfce7,stroke:#16a34a,color:#000
  classDef objective fill:#e5e7eb,stroke:#6b7280,color:#000,stroke-dasharray: 5 5
  classDef dev fill:#fef3c7,stroke:#d97706,color:#000
  class Argon,JwtIssuer,Sha implemented
  class UserPg,FlagsPg,RefreshPg,WalletAdapter,KycAdapter,LedgerPg,Stripe,Payout,HooksPg objective
  class InMemory dev
```

**Riesgo a vigilar:** `Identity:Persistence=Postgres` hoy lanza excepción explícita si no hay adaptadores reales; no debe activarse en Staging hasta completar la persistencia y sus pruebas de integración.

---

## D-08 — Extensión multi-juego

**Pregunta:** ¿Cómo se agrega Ajedrez, Billar o Dominó sin reescribir el motor de póker?

```mermaid
flowchart TB
  subgraph Contracts["Core.Gaming.Contracts — congelado"]
    IGameEngine["IGameEngine<br/>GameKey + CreateSession(sessionId)"]
    IGameSession["IGameSession<br/>SessionId + GameKey"]
    PlayerAction["PlayerAction<br/>PlayerId, ActionType, AmountChips, IdempotencyKey"]
    MatchResult["MatchResult<br/>MatchId, NetChipDeltas"]
    ISecureRng["ISecureRng<br/>NextInt(min, maxExclusive)"]
  end

  subgraph Implemented["Implementado"]
    PokerEngine["Games.Poker<br/>Texas Hold'em NL 2–9 jugadores"]
  end

  subgraph Future["Fase 2 — fuera de las 11 semanas"]
    ChessEngine["Ajedrez"]
    BilliardsEngine["Billar"]
    DominoEngine["Dominó"]
  end

  PokerEngine --> IGameEngine
  PokerEngine --> IGameSession
  PokerEngine --> PlayerAction
  PokerEngine --> MatchResult
  PokerEngine --> ISecureRng
  ChessEngine -.-> IGameEngine
  BilliardsEngine -.-> IGameEngine
  DominoEngine -.-> IGameEngine

  classDef implemented fill:#dcfce7,stroke:#16a34a,color:#000
  classDef contract fill:#fef3c7,stroke:#d97706,color:#000
  classDef future fill:#e5e7eb,stroke:#6b7280,color:#000,stroke-dasharray: 5 5
  class PokerEngine implemented
  class IGameEngine,IGameSession,PlayerAction,MatchResult,ISecureRng contract
  class ChessEngine,BilliardsEngine,DominoEngine future
```

**Riesgo a vigilar:** cualquier juego nuevo debe implementar `IGameEngine` y consumir `ISecureRng`; no puede tocar `Finance.Ledger` ni `Identity.Kyc` directamente.

---

## Enlaces

- [01 — Contexto, contenedores y componentes](./01_contexto_contenedores_componentes.md)
- [03 — Modelo de dominio y datos](./03_modelo_dominio_y_datos.md)
- [04 — Flujos de secuencia](./04_flujos_secuencia.md)
