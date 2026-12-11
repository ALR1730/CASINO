# 05 — Máquinas de Estado

> **Estado:** D-26 (dominio del premio), D-28 y D-30 (flag) están definidos; D-25, D-29 y las transiciones operativas de D-26/D-27 son objetivo de Sprints 2–6.
> **Fuente:** Plan Maestro `ADR-006`, `PokerModels.cs`, `IdentityModels.cs`, `LedgerModels.cs`, `docs/03-legal-and-finance/`.

---

## D-25 — Mano de Texas Hold'em (Sprint 2)

**Pregunta:** ¿Qué fases autoritativas puede atravesar una mano y cuándo se liquida?

```mermaid
stateDiagram-v2
  [*] --> Waiting
  Waiting --> PreFlop : 2–9 jugadores + ciegas
  Waiting --> Cancelled : timeout sin jugadores

  PreFlop --> Flop : apuestas igualadas
  PreFlop --> Showdown : solo queda 1 jugador
  Flop --> Turn : apuestas igualadas
  Flop --> Showdown : todos fold
  Turn --> River : apuestas igualadas
  Turn --> Showdown : todos fold
  River --> Showdown : apuestas igualadas o all-in
  River --> Showdown : todos fold

  Showdown --> Settlement : evalúa 7 cartas + side-pots
  Settlement --> Waiting : nueva mano
  Settlement --> Closed : mesa vacía

  Cancelled --> [*]
  Closed --> [*]

  note right of PreFlop
    Acciones válidas por turno:
    fold, check, call, bet, raise, all-in.
    El servidor valida turno, fondos y timeout.
  end note

  note right of Settlement
    PotManager resuelve bote principal
    y side-pots antes de tocar Finance.Ledger.
  end note
```

**Regla `ADR-004`:** el cliente solo envía `PlayerAction`; el servidor autoritativo decide la fase y filtra cartas privadas. `All-In` no es una fase: es una acción que puede saltar directo a `Showdown`.

---

## D-26 — Premio promocional: `Won` → `Reconciled`

**Pregunta:** ¿Qué estados debe recorrer un premio antes de pagarse?

```mermaid
stateDiagram-v2
  [*] --> Won : freeroll finaliza
  Won --> PendingKyc : ganador abre el portal
  PendingKyc --> Rejected : KYC rechazado
  PendingKyc --> AntiFraudAudit : KYC_VERIFIED

  AntiFraudAudit --> Approved : ventana 24–48 h sin hallazgos
  AntiFraudAudit --> Blocked : fraude o AML

  Approved --> PayoutQueued : titularidad validada
  PayoutQueued --> Disbursed : IPayoutProvider confirma
  PayoutQueued --> PayoutFailed : proveedor rechaza
  PayoutFailed --> Approved : reintento autorizado

  Disbursed --> Reconciled : conciliación automática

  Rejected --> [*]
  Blocked --> [*]
  Reconciled --> [*]

  note right of AntiFraudAudit
    Ningún premio se liquida al instante.
    La ventana mínima es 24 h y la máxima 48 h.
  end note

  note right of PayoutQueued
    Tarjeta regalo < USD 50.
    Transferencia >= USD 50.
    Titular debe coincidir con KYC.
  end note
```

**Cortafuegos `ADR-005`:** el freeroll con premio no admite compra, VIP, rebuy ni add-on pagado. El único origen contable es `MarketingPrizePool` → `PROMO_PRIZE_USD`.

---

## D-27 — Estado KYC

**Pregunta:** ¿Qué estados de verificación existen y cuándo bloquean un cobro?

```mermaid
stateDiagram-v2
  [*] --> NotStarted
  NotStarted --> Pending : inicia sesión con IKycProvider
  Pending --> Verified : proveedor aprueba
  Pending --> Rejected : proveedor rechaza o documento inválido
  Rejected --> Pending : reintento permitido
  Verified --> [*]
  Rejected --> [*]

  note right of NotStarted
    El registro crea al usuario en NotStarted.
    Puede jugar PLAY_CHIPS y freerolls.
  end note

  note right of Verified
    Requisito obligatorio para
    PayoutQueued de PROMO_PRIZE_USD.
  end note
```

**Regla:** el estado KYC no bloquea el login social; solo bloquea el paso a `PayoutQueued` y cualquier dispersión de premio.

---

## D-28 — Familia de refresh tokens

**Pregunta:** ¿Qué pasa con un token revocado, expirado o reutilizado?

```mermaid
stateDiagram-v2
  [*] --> Active : Issue
  Active --> Rotated : Refresh válido
  Rotated --> Active : nuevo token de la misma familia
  Active --> Expired : now >= ExpiresAtUtc
  Active --> ReuseDetected : token ya revocado
  ReuseDetected --> FamilyRevoked : RevokeFamily(tokenFamilyId)
  Expired --> [*]
  FamilyRevoked --> [*]

  note right of Rotated
    El token anterior queda revocado
    y apunta a ReplacedByTokenId.
  end note

  note right of FamilyRevoked
    Todos los tokens de la familia
    quedan inutilizables.
  end note
```

**Defensa `DELTA`:** solo se persiste el hash SHA-256; el valor en claro viaja una vez al cliente y nunca se registra en logs.

---

## D-29 — Ciclo de vida de mesa/sesión GameLift (Sprint 2)

**Pregunta:** ¿Cómo se crea, juega, reconecta y termina una mesa autoritativa?

```mermaid
stateDiagram-v2
  [*] --> Provisioning : Competition.Arena solicita sesión
  Provisioning --> WaitingForPlayers : GameLift activo
  Provisioning --> Failed : sin capacidad o error de flota

  WaitingForPlayers --> InHand : 2+ jugadores sentados
  WaitingForPlayers --> Terminating : timeout o sala vacía

  InHand --> HandComplete : showdown + settlement
  HandComplete --> InHand : nueva mano
  HandComplete --> WaitingForPlayers : pausa o jugadores insuficientes

  InHand --> Reconnecting : desconexión de un jugador
  Reconnecting --> InHand : resync autoritativo exitoso
  Reconnecting --> Terminating : timeout de reconexión

  Terminating --> Terminated : checkpoint + escrow recovery
  Failed --> Terminated : limpieza
  Terminated --> [*]

  note right of Reconnecting
    El jugador recibe TableStateSnapshotEvent
    completo; nunca se confía en estado local.
  end note
```

**Riesgo a vigilar:** una terminación abrupta no debe perder escrow; D-44 define la reconciliación.

---

## D-30 — Fases de plataforma y gatillos Fase 2

**Pregunta:** ¿Qué impide activar `REAL_TOKENS` antes de tiempo?

```mermaid
stateDiagram-v2
  [*] --> Phase1

  state Phase1 {
    [*] --> SocialChips
    SocialChips --> PromoPrizes : freerolls habilitados por país
    PromoPrizes --> SocialChips : compras y VIP
  }

  Phase1 --> GateReview : 3 gatillos + licencia + certificación RNG
  GateReview --> Phase1 : rechazado o flag false
  GateReview --> Phase2 : aprobado + RealMoneyEnabled true

  state Phase2 {
    [*] --> RealTokensEnabled
    RealTokensEnabled --> RealTokensLive : PSP high-risk + país licenciado
  }

  Phase2 --> [*]
  note right of Phase1
    PLAY_CHIPS y PROMO_PRIZE_USD
    están aislados. Cero asientos cruzados.
  end note

  note right of Phase2
    REAL_TOKENS permanece apagado
    hasta cumplir los 3 gatillos del Documento 03.
  end note
```

**Implementación actual:** `CountryFeatureFlags.CreatePhaseOne` fuerza `RealMoneyEnabled = false`; `LedgerTransaction.Record` rechaza `CurrencyDomain.RealTokens` con `REAL_TOKENS_DISABLED` si el flag no está activo.

---

## Enlaces

- [03 — Modelo de dominio y datos](./03_modelo_dominio_y_datos.md)
- [04 — Flujos de secuencia](./04_flujos_secuencia.md)
- [08 — Operaciones y Disaster Recovery](./08_operaciones_y_disaster_recovery.md)
