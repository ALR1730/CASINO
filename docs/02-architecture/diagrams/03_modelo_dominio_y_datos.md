# 03 — Modelo de Dominio y Datos

> **Estado:** D-09 a D-11 y D-13 son **IMPLEMENTADO** en Sprint 1. D-12 y D-14 son el mapa objetivo de Sprints 2–5.
> **Fuente:** `src/Modules/*/Domain/*.cs`, `migrations/001_sprint1_identity_and_ledger.sql`, `src/BuildingBlocks/Core.Gaming.Contracts/`.

---

## D-09 — Dominio `Identity.Kyc`

**Pregunta:** ¿Qué entidades gobiernan registro, mayoría de edad, sesión y feature flags?

```mermaid
classDiagram
  direction LR

  class User {
    <<AggregateRoot>>
    +Guid Id
    +string Email
    +string DisplayName
    +string PasswordHash
    +DateOnly BirthDate
    +string CountryCode
    +KycStatus KycState
    +bool IsActive
    +DateTimeOffset CreatedAtUtc
    +DateTimeOffset UpdatedAtUtc
    +Register(...) Result~User~
  }

  class RefreshToken {
    <<Entity>>
    +Guid Id
    +Guid UserId
    +Guid TokenFamilyId
    +string TokenHash
    +DateTimeOffset ExpiresAtUtc
    +DateTimeOffset? RevokedAtUtc
    +Guid? ReplacedByTokenId
    +string CreatedIp
    +bool IsActive(nowUtc) bool
    +Issue(...) Result~RefreshToken~
    +Rotate(...) Result~RefreshToken~
  }

  class CountryFeatureFlags {
    <<ValueObject>>
    +string CountryCode
    +bool SocialEnabled
    +bool FreerollsEnabled
    +bool RealMoneyEnabled
    +DateTimeOffset UpdatedAtUtc
    +CreatePhaseOne(...) Result~CountryFeatureFlags~
  }

  class KycStatus {
    <<enumeration>>
    NotStarted
    Pending
    Verified
    Rejected
  }

  CountryFeatureFlags "1" --> "*" User : habilita país
  User "1" --> "*" RefreshToken : emite familia
  User ..> KycStatus : estado
  RefreshToken ..> RefreshToken : revoca y reemplaza
```

**Invariantes clave:**
- `BirthDate <= fecha UTC de registro - 18 años`; si no, `UNDERAGE_NOT_ALLOWED`.
- `CountryCode` ISO-3166 alpha-2 en mayúsculas; el país debe existir en `country_feature_flags`.
- `RealMoneyEnabled` siempre `false` en `CreatePhaseOne`.
- `RefreshToken.TokenHash` es SHA-256 hex de 64 caracteres; jamás se guarda el token en claro.
- La rotación marca el token anterior como revocado y crea uno nuevo en la misma familia.

---

## D-10 — Dominio `Finance.Ledger`

**Pregunta:** ¿Cómo se garantiza que todo saldo derive de asientos inmutables y balanceados?

```mermaid
classDiagram
  direction LR

  class LedgerAccount {
    <<Entity>>
    +Guid Id
    +Guid? OwnerUserId
    +LedgerAccountType AccountType
    +CurrencyDomain Domain
    +bool AllowNegative
    +long CachedBalance
    +long Version
    +bool IsSystemAccount
    +CreateUserAccount(...) Result~LedgerAccount~
    +CreateSystemAccount(...) Result~LedgerAccount~
    +ApplyEntry(direction, amount) Result
  }

  class LedgerTransaction {
    <<AggregateRoot>>
    +Guid Id
    +string IdempotencyKey
    +LedgerTransactionType TransactionType
    +CurrencyDomain Domain
    +Guid? ReferenceId
    +Guid CorrelationId
    +DateTimeOffset CreatedAtUtc
    +IReadOnlyList~LedgerEntry~ Entries
    +Record(...) Result~LedgerTransaction~
  }

  class LedgerEntry {
    <<ValueObject>>
    +Guid Id
    +Guid TransactionId
    +Guid AccountId
    +CurrencyDomain AccountDomain
    +EntryDirection Direction
    +long AmountMinorUnits
    +DateTimeOffset CreatedAtUtc
  }

  class JournalEntryDraft {
    <<ValueObject>>
    +LedgerAccount Account
    +EntryDirection Direction
    +long AmountMinorUnits
  }

  class CurrencyDomain {
    <<enumeration>>
    PlayChips
    PromoPrizeUsd
    RealTokens
  }

  class LedgerAccountType {
    <<enumeration>>
    UserAvailable
    UserInPlayEscrow
    UserWithdrawable
    UserBonus
    SystemChipIssuance
    MarketingPrizePool
    PlatformRevenue
  }

  class EntryDirection {
    <<enumeration>>
    Debit
    Credit
  }

  class LedgerTransactionType {
    <<enumeration>>
    WelcomeBonusChips
    SocialChipPurchase
    TableBuyIn
    TableCashOut
    HandSettlement
    FreerollPrizeAward
    FreerollPrizeDisbursement
    EscrowRecovery
  }

  LedgerTransaction "1" *-- "2..*" LedgerEntry : compone
  LedgerAccount "1" --> "*" LedgerEntry : recibe
  LedgerTransaction ..> JournalEntryDraft : valida borradores
  LedgerTransaction ..> CurrencyDomain : un solo dominio
  LedgerAccount ..> CurrencyDomain : pertenece
  LedgerAccount ..> LedgerAccountType : tipo
  LedgerEntry ..> EntryDirection : débito o crédito
  LedgerTransaction ..> LedgerTransactionType : motivo
```

**Invariantes clave:**
- `Σ Débitos = Σ Créditos` y al menos 2 líneas por transacción.
- Prohibido mezclar `PlayChips`, `PromoPrizeUsd` y `RealTokens` en la misma transacción.
- `RealTokens` rechazado si `realMoneyEnabled == false`.
- En `PlayChips`, máximo un usuario no-escrow por transacción: bloquea P2P directo.
- `IdempotencyKey` obligatoria (máx. 128) y `CorrelationId` no vacío.
- Montos siempre `long` en unidades mínimas; prohibido `float`, `double` o `decimal`.

---

## D-11 — Dominio `Games.Poker`

**Pregunta:** ¿Qué piezas puras existen hoy y qué falta para una mano completa?

```mermaid
classDiagram
  direction LR

  class Card {
    <<ValueObject>>
    +Rank Rank
    +Suit Suit
    +Create(rank, suit) Result~Card~
    +Parse(notation) Result~Card~
    +ToNotation() string
  }

  class Deck {
    <<Entity>>
    +int RemainingCount
    +IReadOnlyList~Card~ RemainingCards
    +CreateStandard() Deck
    +Shuffle(randomIndexExclusive) Result~Deck~
    +DrawOne() Result
    +DrawMany(count) Result
  }

  class Suit {
    <<enumeration>>
    Clubs
    Diamonds
    Hearts
    Spades
  }

  class Rank {
    <<enumeration>>
    Two
    Three
    Four
    Five
    Six
    Seven
    Eight
    Nine
    Ten
    Jack
    Queen
    King
    Ace
  }

  class HandRank {
    <<enumeration>>
    HighCard
    OnePair
    TwoPair
    ThreeOfAKind
    Straight
    Flush
    FullHouse
    FourOfAKind
    StraightFlush
    RoyalFlush
  }

  class HandEvaluator {
    <<OBJETIVO Sprint 2>>
    +EvaluateSeven(cards) HandRank
  }

  class PotManager {
    <<OBJETIVO Sprint 2>>
    +BuildSidePots(bets) IReadOnlyList~Pot~
  }

  class PokerTableSession {
    <<OBJETIVO Sprint 2>>
    +MaxSeats int
    +ApplyAction(action) Result
  }

  Deck "1" --> "52" Card : contiene
  Card ..> Rank : tiene
  Card ..> Suit : tiene
  HandEvaluator ..> HandRank : produce
  HandEvaluator ..> Card : evalúa 7
  PotManager ..> Card : reparte botes
  PokerTableSession ..> Deck : usa
  PokerTableSession ..> HandEvaluator : usa
  PokerTableSession ..> PotManager : usa
```

**Estado real:** `Card`, `Deck` y `HandRank` están implementados con TDD. `HandEvaluator`, `PotManager` y `PokerTableSession` son el objetivo del Sprint 2; no deben simularse como si ya existieran.

---

## D-12 — Mapa de contextos delimitados

**Pregunta:** ¿Qué módulos pueden hablar entre sí y por dónde?

```mermaid
flowchart LR
  subgraph Core["Núcleo compartido"]
    CoreDomain["Core.Domain"]
    Contracts["Core.Gaming.Contracts"]
  end

  subgraph Identity["Identity.Kyc"]
    UserCtx["Registro, JWT, refresh, 18+, flags"]
  end

  subgraph Finance["Finance.Ledger"]
    Ledger["PLAY_CHIPS · PROMO_PRIZE_USD · REAL_TOKENS"]
  end

  subgraph Poker["Games.Poker + GameServer.Host"]
    Game["Baraja, turnos, potes, settlement"]
  end

  subgraph Arena["Competition.Arena"]
    Match["Mesas, 1v1, Sit & Go, freerolls, salas privadas"]
  end

  subgraph Social["Social.Profile"]
    Profile["XP, stats, historial, amigos, rankings"]
  end

  subgraph Anti["Security.AntiFraud"]
    Risk["IP, device fingerprint, chip-dumping, 24–48 h"]
  end

  subgraph Ext["Externos"]
    KYC["IKycProvider"]
    Pay["IPaymentGateway / IPayoutProvider"]
  end

  UserCtx -->|IWelcomeWalletProvisioner| Ledger
  Game -->|HandSettlement| Ledger
  Match -->|BuyIn / CashOut| Ledger
  Match -->|ticket de sesión| Game
  Profile -->|historial| Game
  Risk -->|bloquea asiento| Match
  Risk -->|audita premio| Ledger
  Ledger -->|KYC de ganador| KYC
  Ledger -->|compra / dispersión| Pay
  Ledger -.->|PROHIBIDO P2P PLAY_CHIPS| Ledger

  classDef core fill:#fef3c7,stroke:#d97706,color:#000
  classDef module fill:#dbeafe,stroke:#2563eb,color:#000
  classDef external fill:#e5e7eb,stroke:#6b7280,color:#000
  class CoreDomain,Contracts core
  class UserCtx,Ledger,Game,Match,Profile,Risk module
  class KYC,Pay external
```

**Regla dura:** ningún módulo lee o escribe las tablas de otro. La comunicación es por puerto de `Application` o evento de dominio; `Finance.Ledger` es el único dueño de saldos.

---

## D-13 — ER actual (migración `001`)

**Pregunta:** ¿Qué tablas, claves y relaciones existen hoy en PostgreSQL?

```mermaid
erDiagram
  COUNTRY_FEATURE_FLAGS ||--o{ USERS : "habilita"
  USERS ||--o{ REFRESH_TOKENS : "emite"
  USERS ||--o{ LEDGER_ACCOUNTS : "posee"
  LEDGER_TRANSACTIONS ||--|{ LEDGER_ENTRIES : "compone"
  LEDGER_ACCOUNTS ||--o{ LEDGER_ENTRIES : "afecta"

  COUNTRY_FEATURE_FLAGS {
    char country_code PK
    boolean social_enabled
    boolean freerolls_enabled
    boolean real_money_enabled
    timestamptz updated_at
  }

  USERS {
    uuid id PK
    varchar email
    varchar display_name
    text password_hash
    date birth_date
    char country_code FK
    kyc_status kyc_state
    boolean is_active
    timestamptz created_at
    timestamptz updated_at
  }

  REFRESH_TOKENS {
    uuid id PK
    uuid user_id FK
    uuid token_family_id
    char token_hash UK
    timestamptz expires_at
    timestamptz revoked_at
    uuid replaced_by_token_id FK
    inet created_ip
    timestamptz created_at
  }

  LEDGER_ACCOUNTS {
    uuid id PK
    uuid owner_user_id FK
    ledger_account_type account_type
    currency_domain domain
    boolean allow_negative
    bigint cached_balance
    bigint version
    timestamptz created_at
  }

  LEDGER_TRANSACTIONS {
    uuid id PK
    varchar idempotency_key UK
    ledger_transaction_type transaction_type
    currency_domain domain
    uuid reference_id
    uuid correlation_id
    timestamptz created_at
  }

  LEDGER_ENTRIES {
    uuid id PK
    uuid transaction_id FK
    uuid account_id FK
    entry_direction direction
    bigint amount_minor_units
    timestamptz created_at
  }

  PROCESSED_WEBHOOKS {
    varchar provider PK
    varchar idempotency_key PK
    varchar external_event_id
    char payload_sha256
    timestamptz processed_at
  }
```

**Notas de integridad:**
- `ledger_entries` y `ledger_transactions` tienen triggers que bloquean `UPDATE`/`DELETE`.
- Un trigger diferido valida al `COMMIT` que débitos = créditos y que no se mezclen dominios.
- `processed_webhooks` no tiene FK: es un registro de idempotencia por `(provider, idempotency_key)`.
- `refresh_tokens.replaced_by_token_id` es una auto-referencia lógica; se omite la arista para evitar ruido visual.

---

## D-14 — ER objetivo por sprints

**Pregunta:** ¿Qué tablas faltan para mesas, torneos, premios y antifraude?

```mermaid
erDiagram
  USERS ||--o{ TABLE_SEATS : "ocupa"
  TABLES ||--o{ TABLE_SEATS : "tiene"
  TABLES ||--o{ HANDS : "juega"
  HANDS ||--o{ HAND_PLAYERS : "incluye"
  HANDS ||--o{ HAND_ACTIONS : "registra"
  HANDS ||--o{ HAND_HISTORIES : "checkpoint"
  TOURNAMENTS ||--o{ TOURNAMENT_ENTRIES : "inscribe"
  USERS ||--o{ TOURNAMENT_ENTRIES : "participa"
  TOURNAMENTS ||--o{ PRIZES : "genera"
  USERS ||--o{ PRIZES : "gana"
  PRIZES ||--|| PRIZE_PAYOUTS : "dispersa"
  USERS ||--o{ KYC_VERIFICATIONS : "verifica"
  USERS ||--o{ ANTIFRAUD_EVENTS : "genera"

  TABLES {
    uuid id PK
    string game_key
    string mode
    string status
    int max_seats
    bigint small_blind
    bigint big_blind
    timestamptz created_at
  }

  TABLE_SEATS {
    uuid table_id FK
    int seat_index PK
    uuid user_id FK
    bigint stack_chips
    string status
    timestamptz joined_at
  }

  HANDS {
    uuid id PK
    uuid table_id FK
    int hand_number
    string phase
    bigint pot_chips
    timestamptz started_at
    timestamptz completed_at
  }

  HAND_PLAYERS {
    uuid hand_id FK
    uuid user_id FK
    int seat_index
    bigint starting_stack
    bigint ending_stack
  }

  HAND_ACTIONS {
    uuid id PK
    uuid hand_id FK
    int seat_index
    string action_type
    bigint amount_chips
    timestamptz acted_at
  }

  HAND_HISTORIES {
    uuid id PK
    uuid hand_id FK
    uuid table_id FK
    jsonb checkpoint
    timestamptz created_at
  }

  TOURNAMENTS {
    uuid id PK
    string mode
    string status
    int seats
    bigint entry_fee_chips
    bigint prize_pool_usd_cents
    timestamptz starts_at
  }

  TOURNAMENT_ENTRIES {
    uuid tournament_id FK
    uuid user_id FK
    string status
    int placement
  }

  PRIZES {
    uuid id PK
    uuid user_id FK
    uuid tournament_id FK
    bigint amount_usd_cents
    string state
    timestamptz created_at
  }

  PRIZE_PAYOUTS {
    uuid id PK
    uuid prize_id FK
    string provider
    string provider_reference
    string status
    timestamptz queued_at
    timestamptz disbursed_at
  }

  KYC_VERIFICATIONS {
    uuid id PK
    uuid user_id FK
    string provider
    string status
    string external_reference
    timestamptz verified_at
  }

  ANTIFRAUD_EVENTS {
    uuid id PK
    uuid user_id FK
    string event_type
    string ip_hash
    string device_hash
    uuid table_id
    timestamptz created_at
  }
```

**Nota:** este ER es **objetivo**. No se crea ninguna de estas tablas hasta que el sprint correspondiente congele su contrato y la migración sea aprobada por Angel y validada por Cristian. Los rankings semanales viven en Redis Sorted Sets, no en PostgreSQL.

---

## Enlaces

- [02 — Arquitectura backend Clean/Onion](./02_arquitectura_backend_clean.md)
- [04 — Flujos de secuencia](./04_flujos_secuencia.md)
- [05 — Máquinas de estado](./05_maquinas_estado.md)
