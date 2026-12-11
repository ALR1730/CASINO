# 04 — Flujos de Secuencia

> **Estado:** D-15 a D-17 y la emisión del ticket D-18 están **IMPLEMENTADO** en Sprint 1. D-19 a D-24 son diseño objetivo de Sprints 2–5.
> **Fuente:** `src/WebApi.Gateway/Endpoints/`, `src/Modules/Identity.Kyc/Application/`, `src/BuildingBlocks/Core.Gaming.Contracts/`, Plan Maestro.

---

## D-15 — Registro 18+ → billetera → JWT

**Pregunta:** ¿Cómo se garantiza que un menor no se persiste y que el bono inicial queda balanceado?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Jugador
  participant CF as Cloudflare
  participant API as WebApi.Gateway
  participant Auth as AuthService
  participant Reg as RegisterUserHandler
  participant User as User.Register
  participant Flags as ICountryFeatureFlagRepository
  participant Users as IUserRepository
  participant Hash as IPasswordHasher
  participant Tok as IRefreshTokenRepository
  participant Wallet as IWelcomeWalletProvisioner
  participant UoW as IIdentityUnitOfWork
  participant JWT as IAccessTokenIssuer

  Player->>CF: POST /api/v1/auth/register
  CF->>API: TLS + WAF + geo-fencing
  API->>Auth: RegisterAsync(RegisterUserCommand)
  Auth->>Reg: HandleAsync(command)

  Reg->>User: User.Register(email, displayName, "precheck", birthDate, country, nowUtc)
  alt Edad < 18
    User-->>Reg: UNDERAGE_NOT_ALLOWED
    Reg-->>API: Result.Failure
    API-->>Player: 400 UNDERAGE_NOT_ALLOWED
  else Edad válida
    Reg->>Flags: FindByCountryCode(country)
    alt País no habilitado
      Flags-->>Reg: null
      Reg-->>API: COUNTRY_NOT_SUPPORTED
      API-->>Player: 400 COUNTRY_NOT_SUPPORTED
    else País habilitado
      Reg->>Users: FindByEmail(normalizedEmail)
      alt Email ya registrado
        Users-->>Reg: User existente
        Reg-->>API: EMAIL_ALREADY_REGISTERED
        API-->>Player: 409 EMAIL_ALREADY_REGISTERED
      else Email libre
        Reg->>Hash: HashPassword(password)
        Reg->>User: User.Register(...) con hash real
        Reg->>Tok: RefreshToken.Issue(userId, familyId, hash, now, now+7d, ip)
        Reg->>UoW: BeginAsync()
        Reg->>Users: AddAsync(user)
        Reg->>Wallet: ProvisionAsync(userId, "welcome-bonus:{userId}")
        alt Wallet falla
          Reg->>UoW: RollbackAsync()
          Reg-->>API: WALLET_PROVISIONING_FAILED
          API-->>Player: 503 WALLET_PROVISIONING_FAILED
        else Wallet OK
          Reg->>Tok: AddAsync(refreshToken)
          Reg->>UoW: CommitAsync()
          Reg->>JWT: Issue(user)
          Reg-->>API: AuthSessionResult
          API-->>Player: 200 AuthSessionResponse + featureFlags
        end
      end
    end
  end
```

**Garantía:** la billetera se provisiona dentro de la misma unidad de trabajo. Si falla, se revierte el usuario y no queda una cuenta sin bono.

---

## D-16 — Login y emisión de sesión

**Pregunta:** ¿Qué se valida antes de entregar un access token de ≤ 15 minutos?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Jugador
  participant API as WebApi.Gateway
  participant Auth as AuthService
  participant Login as LoginUserHandler
  participant Users as IUserRepository
  participant Hash as IPasswordHasher
  participant Flags as ICountryFeatureFlagRepository
  participant Tok as IRefreshTokenRepository
  participant JWT as IAccessTokenIssuer

  Player->>API: POST /api/v1/auth/login
  API->>Auth: LoginAsync(LoginCommand)
  Auth->>Login: HandleAsync(command)
  Login->>Users: FindByEmail(normalizedEmail)
  alt Usuario inexistente o inactivo
    Login-->>API: INVALID_CREDENTIALS
    API-->>Player: 401 INVALID_CREDENTIALS
  else Usuario activo
    Login->>Hash: VerifyPassword(password, passwordHash)
    alt Contraseña inválida
      Login-->>API: INVALID_CREDENTIALS
      API-->>Player: 401 INVALID_CREDENTIALS
    else Contraseña válida
      Login->>Flags: FindByCountryCode(user.CountryCode)
      alt País no habilitado
        Login-->>API: COUNTRY_NOT_SUPPORTED
        API-->>Player: 400 COUNTRY_NOT_SUPPORTED
      else País habilitado
        Login->>Tok: RefreshToken.Issue(nueva familia)
        Login->>Tok: AddAsync(refreshToken)
        Login->>JWT: Issue(user)
        Login-->>API: AuthSessionResult
        API-->>Player: 200 AuthSessionResponse
      end
    end
  end
```

**Riesgo a vigilar:** el login no consulta `KYC` para bloquear acceso social; el estado KYC se devuelve en la sesión y solo bloquea premios/dispersión.

---

## D-17 — Refresh rotation y detección de reuso

**Pregunta:** ¿Cómo se invalida una familia completa si un refresh token robado se reutiliza?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Cliente
  participant API as WebApi.Gateway
  participant Auth as AuthService
  participant Refresh as RefreshSessionHandler
  participant Prot as IRefreshTokenProtector
  participant Tok as IRefreshTokenRepository
  participant Users as IUserRepository
  participant Flags as ICountryFeatureFlagRepository
  participant UoW as IIdentityUnitOfWork
  participant JWT as IAccessTokenIssuer

  Player->>API: POST /api/v1/auth/refresh { refreshToken }
  API->>Auth: RefreshAsync(command)
  Auth->>Refresh: HandleAsync(command)
  Refresh->>Prot: HashRawToken(raw)
  Prot-->>Refresh: SHA-256 hex
  Refresh->>Tok: FindByHashAsync(hash)
  alt Token inexistente
    Refresh-->>API: REFRESH_TOKEN_INVALID
    API-->>Player: 401 REFRESH_TOKEN_INVALID
  else Token revocado (reuso)
    Refresh->>Tok: RevokeFamilyAsync(tokenFamilyId, now)
    Refresh-->>API: REFRESH_TOKEN_REUSE_DETECTED
    API-->>Player: 401 REFRESH_TOKEN_REUSE_DETECTED
  else Token expirado
    Refresh-->>API: REFRESH_TOKEN_INVALID
    API-->>Player: 401 REFRESH_TOKEN_INVALID
  else Token activo
    Refresh->>Users: FindByIdAsync(userId)
    Refresh->>Flags: FindByCountryCode(user.CountryCode)
    alt Usuario inactivo o país no habilitado
      Refresh-->>API: Error de sesión
      API-->>Player: 401/400
    else Sesión válida
      Refresh->>Prot: Create() nuevo material
      Refresh->>Refresh: existingToken.Rotate(nuevoHash, now, now+7d, ip)
      Refresh->>UoW: BeginAsync()
      Refresh->>Tok: UpdateAsync(token anterior revocado)
      Refresh->>Tok: AddAsync(token nuevo)
      Refresh->>UoW: CommitAsync()
      Refresh->>JWT: Issue(user)
      Refresh-->>API: AuthSessionResult
      API-->>Player: 200 { accessToken, refreshToken nuevo }
    end
  end
  Note over Tok: Un refresh token solo se usa una vez.<br/>El reuso revoca toda la familia.
```

**Defensa `DELTA`:** el token en claro nunca se guarda; solo su hash SHA-256. El access token vive ≤ 15 minutos y el refresh ≤ 7 días.

---

## D-18 — Ticket GameLift y conexión WebSocket

**Pregunta:** ¿Cómo obtiene un jugador autenticado un asiento sin exponer el servidor de juego?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Cliente Flutter
  participant CF as Cloudflare
  participant API as WebApi.Gateway
  participant JWT as JwtAuthentication
  participant Issuer as HmacGameSessionTicketService
  participant GL as GameServer.Host / GameLift
  participant Verifier as IGameSessionTicketVerifier

  Player->>CF: POST /api/v1/gamelift/sessions (Bearer JWT)
  CF->>API: Proxy WSS/HTTPS
  API->>JWT: Valida issuer, audience, firma y expiración
  alt JWT inválido
    JWT-->>Player: 401 UNAUTHORIZED
  else JWT válido
    API->>API: Extrae claim "sub" = playerId
    API->>Issuer: Issue(playerId, tableId, gameMode)
    alt tableId/playerId/mode inválido
      Issuer-->>API: INVALID_TABLE_ID / INVALID_PLAYER_ID / INVALID_GAME_MODE
      API-->>Player: 400
    else Válido
      Issuer->>Issuer: Claims + HMAC-SHA256, exp = now + 2 min
      Issuer-->>API: IssuedGameSessionTicket
      API-->>Player: 200 { protocolVersion, webSocketEndpoint, playerSessionId, tableId, expiresAt }
      Player->>GL: WSS connect(playerSessionId)
      GL->>Verifier: Verify(playerSessionId)
      alt Firma inválida / expirado / reutilizado
        Verifier-->>GL: SESSION_TICKET_INVALID / EXPIRED / REPLAYED
        GL-->>Player: Cierra conexión 401
      else Ticket válido
        Verifier-->>GL: Claims(sessionId, playerId, tableId, gameMode)
        GL->>GL: Reserva asiento y carga estado autoritativo
        GL-->>Player: TableStateSnapshotEvent filtrado por conexión
      end
    end
  end
  Note over GL: Estado actual: GameServer.Host implementa ping/pong del spike.<br/>Mesa completa, timers y reconexión son OBJETIVO Sprint 2.
```

**Regla Zero-Trust:** el cliente nunca recibe cartas rivales ni el mazo restante; el snapshot solo incluye `localPlayerHoleCards` y cartas comunitarias.

---

## D-19 — Buy-in atómico a mesa (Sprint 2)

**Pregunta:** ¿Cómo se evita que dos buy-ins concurrentes sobregiren las fichas de un jugador?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Jugador
  participant API as WebApi.Gateway
  participant Finance as Finance Application
  participant Repo as ILedgerRepository
  participant DB as RDS PostgreSQL

  Player->>API: POST /api/v1/tables/{tableId}/buy-in (Idempotency-Key)
  API->>Finance: BuyInCommand(userId, tableId, amountChips)
  Finance->>Repo: FindByIdempotencyKey(key)
  alt Ya procesado
    Repo-->>Finance: LedgerTransaction existente
    Finance-->>API: Resultado idempotente
    API-->>Player: 200 (sin doble débito)
  else Nuevo
    Finance->>DB: BEGIN
    Finance->>DB: SELECT id, cached_balance, version FROM ledger_accounts<br/>WHERE owner_user_id = userId AND account_type IN (AVAILABLE, IN_PLAY_ESCROW)<br/>ORDER BY id FOR UPDATE
    Finance->>Finance: Valida dominio PLAY_CHIPS y saldo disponible >= amount
    alt Saldo insuficiente
      Finance->>DB: ROLLBACK
      Finance-->>API: INSUFFICIENT_FUNDS
      API-->>Player: 409 INSUFFICIENT_FUNDS
    else Saldo suficiente
      Finance->>Finance: LedgerTransaction.Record(TableBuyIn)<br/>DEBIT Available / CREDIT InPlayEscrow
      Finance->>Repo: AppendTransactionAsync(tx)
      Finance->>DB: UPDATE ledger_accounts SET cached_balance, version
      Finance->>DB: COMMIT
      Finance-->>API: BuyInAceptado
      API-->>Player: 200 { tableId, stackChips }
    end
  end
  Note over DB: Bloqueo pesimista ordenado por account_id<br/>para evitar deadlocks entre mesas concurrentes.
```

**Invariante:** `Σ Débitos = Σ Créditos` incluso entre cuentas escrow. El segundo buy-in concurrente falla con `INSUFFICIENT_FUNDS`, no deja saldo negativo.

---

## D-20 — Liquidación de mano y Outbox (Sprints 2–3)

**Pregunta:** ¿Cómo se liquidan los deltas de una mano sin perder ni duplicar asientos si el servidor cae?

```mermaid
sequenceDiagram
  autonumber
  participant GL as GameServer.Host
  participant Pot as PotManager
  participant HH as hand_histories
  participant Outbox as Outbox
  participant API as WebApi.Gateway
  participant Finance as Finance Application
  participant Repo as ILedgerRepository
  participant DB as RDS PostgreSQL

  GL->>Pot: BuildSidePots(bets)
  Pot-->>GL: bote principal + side-pots
  GL->>GL: Evalúa 7 cartas y calcula NetChipDeltas
  GL->>HH: Persiste checkpoint de la mano
  GL->>Outbox: Encola HandSettlement(handId, deltas, correlationId)
  Outbox->>API: POST interno firmado (at-least-once)
  API->>Finance: SettleHandCommand
  Finance->>Repo: FindByIdempotencyKey("hand-settlement:{handId}")
  alt Ya liquidada
    Repo-->>Finance: Existente
    Finance-->>Outbox: ACK idempotente
  else Nueva
    Finance->>Finance: LedgerTransaction.Record(HandSettlement)<br/>DEBIT escrow perdedores / CREDIT escrow ganadores
    Finance->>Repo: AppendTransactionAsync(tx)
    Finance->>DB: COMMIT
    Finance-->>Outbox: ACK
    Outbox->>Outbox: Marca evento entregado
  end
  Note over GL,DB: Si el contenedor muere antes del ACK,<br/>el reintento usa la misma Idempotency-Key y no duplica.
```

**Regla de oro:** el servidor de juego calcula, pero **solo** `Finance.Ledger` escribe saldos. `referenceId` y `correlationId` apuntan al `handId`.

---

## D-21 — Cash-out y recuperación de escrow

**Pregunta:** ¿Cómo vuelven las fichas de `InPlayEscrow` a `Available` al salir o tras una caída?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Jugador
  participant API as WebApi.Gateway
  participant Finance as Finance Application
  participant DB as RDS PostgreSQL
  participant Job as Reconciliación
  participant HH as hand_histories

  Player->>API: POST /api/v1/tables/{tableId}/cash-out (Idempotency-Key)
  API->>Finance: CashOutCommand(userId, tableId)
  Finance->>DB: SELECT ... FOR UPDATE (Available + InPlayEscrow)
  Finance->>Finance: LedgerTransaction.Record(TableCashOut)<br/>DEBIT InPlayEscrow / CREDIT Available
  Finance->>DB: COMMIT
  Finance-->>API: CashOutAceptado
  API-->>Player: 200 { playChipsAvailable }

  Note over Job,DB: Recuperación automática si GameLift termina abruptamente

  Job->>DB: Busca mesas/sesiones huérfanas con escrow > 0
  Job->>HH: Lee último checkpoint confirmado por handId
  Job->>Finance: EscrowRecovery(mesa, saldoConfirmado)
  Finance->>Finance: LedgerTransaction.Record(EscrowRecovery)<br/>DEBIT escrow / CREDIT Available
  Finance->>DB: COMMIT
  Job->>DB: Marca sesión reconciliada
  alt Descuadre detectado
    Job-->>Job: Alerta P1 + bloqueo de nueva mesa
  end
```

**Riesgo a vigilar:** si el checkpoint es anterior a la última mano, se prioriza no inventar saldo: se reconcilia al último estado confirmado y se audita la diferencia.

---

## D-22 — Webhook de compra idempotente (Sprint 3)

**Pregunta:** ¿Qué pasa si Stripe, Apple o Google entregan el mismo evento tres veces?

```mermaid
sequenceDiagram
  autonumber
  participant Provider as Stripe / Apple / Google
  participant CF as Cloudflare
  participant API as WebApi.Gateway
  participant Hook as IWebhookIdempotencyStore
  participant Finance as Finance Application
  participant Repo as ILedgerRepository
  participant DB as RDS PostgreSQL

  Provider->>CF: POST /webhooks/{provider} (firma + evento)
  CF->>API: Proxy TLS
  API->>API: Verifica firma HMAC / recibo del proveedor
  alt Firma inválida
    API-->>Provider: 401 (no procesa)
  else Firma válida
    API->>Hook: TryMarkProcessed(provider, idempotencyKey, externalEventId, sha256)
    alt Evento ya procesado
      Hook-->>API: false (duplicado)
      API-->>Provider: 200 OK idempotente
    else Evento nuevo
      Hook-->>API: true (reservado)
      API->>Finance: ApplyPurchaseCommand(sku, userId, key)
      Finance->>Repo: FindByIdempotencyKey("purchase:{externalEventId}")
      alt Ya existe transacción
        Repo-->>Finance: Existente
      else Nueva
        Finance->>Finance: LedgerTransaction.Record(SocialChipPurchase)<br/>DEBIT SystemChipIssuance / CREDIT UserAvailable
        Finance->>Repo: AppendTransactionAsync(tx)
        Finance->>DB: COMMIT
      end
      API-->>Provider: 200 OK
    end
  end
  Note over Hook,DB: La reserva de idempotencia y el asiento<br/>deben confirmarse en la misma unidad de trabajo.
```

**Cortafuegos:** una compra de `PLAY_CHIPS` jamás acredita `PROMO_PRIZE_USD` ni `REAL_TOKENS`.

---

## D-23 — Reclamo de premio de freeroll (Sprints 4–5)

**Pregunta:** ¿Cómo se recorre `Won` → `Reconciled` sin pagar antes de KYC y de la ventana 24–48 h?

```mermaid
sequenceDiagram
  autonumber
  actor Winner as Ganador
  participant Portal as prizes.tudominio.com
  participant API as Backend Portal
  participant KYC as IKycProvider
  participant Risk as Security.AntiFraud
  participant Finance as Finance Application
  participant Payout as IPayoutProvider
  participant DB as RDS PostgreSQL

  Winner->>Portal: Abre enlace seguro desde la app
  Portal->>API: GET /prizes/{prizeId}
  API-->>Portal: Estado Won + requisitos KYC
  Winner->>Portal: Inicia verificación KYC
  Portal->>API: POST /prizes/{id}/kyc-session
  API->>KYC: CreateVerificationSessionAsync(userId)
  KYC-->>API: URL / sessionId
  API-->>Portal: Redirige al proveedor KYC
  KYC-->>API: Webhook KYC_VERIFIED / REJECTED
  alt KYC rechazado
    API->>Finance: Prize → Rejected
    API-->>Portal: Estado Rejected
  else KYC verificado
    API->>Finance: Prize → PendingKyc → AntiFraudAudit (inicio 24–48 h)
    Note over Risk: Correlación IP / device / chip-dumping
    alt Dentro de la ventana 24–48 h
      Portal->>API: Intento de cobro
      API-->>Portal: 409 ANTIFRAUD_WINDOW_ACTIVE
    else Ventana cumplida y sin fraude
      API->>Finance: AntiFraudAudit → Approved
      Winner->>Portal: Selecciona cobro (tarjeta < USD 50 o transferencia >= USD 50)
      API->>API: Valida titularidad AML contra identidad KYC
      alt Titular no coincide
        API-->>Portal: 422 AML_NAME_MISMATCH
      else Titular coincide
        API->>Finance: Approved → PayoutQueued
        Finance->>Payout: QueuePrizeDisbursement(userId, cents, Idempotency-Key)
        Payout-->>Finance: accepted
        Payout-->>API: Webhook disbursed
        API->>Finance: PayoutQueued → Disbursed → Reconciled
        API-->>Portal: Estado Reconciled
      end
    end
  end
  Note over Portal: Todo el cobro ocurre fuera de la app y de las tiendas.<br/>Apple/Google no ven enlaces de pago de premios.
```

**Cortafuegos legal `ADR-005`:** el freeroll con premio no exige compra, VIP, rebuy ni add-on pagado; el premio se financia desde `MarketingPrizePool` y se paga solo por el portal.

---

## D-24 — Bloqueo antifraude al sentarse (Sprint 5)

**Pregunta:** ¿Cómo se impide que dos cuentas de la misma IP/dispositivo jueguen la misma mesa?

```mermaid
sequenceDiagram
  autonumber
  actor Player as Jugador
  participant Arena as Competition.Arena
  participant Risk as Security.AntiFraud
  participant Events as antifraud_events
  participant DB as RDS PostgreSQL
  participant Redis as ElastiCache

  Player->>Arena: POST /arena/tables/{id}/join
  Arena->>Risk: EvaluateJoin(userId, tableId, ip, deviceFingerprint)
  Risk->>DB: Busca cuentas con mismo ip_hash/device_hash
  Risk->>Redis: Consulta presencia y locks de la mesa
  alt Duplicado en la misma mesa/freeroll
    Risk->>Events: Registra ANTIFRAUD_POLICY_BLOCK
    Risk-->>Arena: Block
    Arena-->>Player: 403 ANTIFRAUD_POLICY_BLOCK
  else Sin duplicado
    Risk->>Events: Registra evaluación permitida
    Risk-->>Arena: Allow
    Arena->>Redis: Reserva asiento
    Arena-->>Player: 200 { seatIndex, tableTicket }
  end
  Note over Risk: Heurísticas adicionales: chip-dumping,<br/>velocidad de IP y cuentas duplicadas.
```

---

## Enlaces

- [03 — Modelo de dominio y datos](./03_modelo_dominio_y_datos.md)
- [05 — Máquinas de estado](./05_maquinas_estado.md)
- [08 — Operaciones y Disaster Recovery](./08_operaciones_y_disaster_recovery.md)
