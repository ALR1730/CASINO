# 07 — Cliente Flutter, Portal de Premios y Roadmap

> **Estado:** D-36 y D-39 reflejan la estructura/contratos actuales. D-37, D-38 y el detalle de D-40 a D-42 son objetivo de Sprints 1–6.
> **Fuente:** `lib/`, `lib/core/contracts/v1_contracts.dart`, `web_portal/prizes_portal/`, Plan Maestro §3.3 y §6.

---

## D-36 — Arquitectura feature-first de Flutter

**Pregunta:** ¿Cómo se organiza la app para que Josué avance sin bloquearse por backend?

```mermaid
flowchart TB
  subgraph Lib["lib/"]
    subgraph Core["core/ — infraestructura transversal"]
      Http["HTTP / WS Client"]
      Auth["Auth Interceptor<br/>JWT + refresh rotation"]
      Flags["Feature Flags<br/>Social · Freerolls · RealMoney"]
      DI["DI · Theme · Router"]
    end

    subgraph Shared["shared/ — reutilizable"]
      Widgets["Widgets base"]
      Format["Formateadores de fichas / USD"]
      Legal["Badges legales 18+"]
    end

    subgraph Features["features/ — una carpeta por capacidad"]
      AuthF["auth_onboarding<br/>18+, login, SMS/OTP"]
      Lobby["lobby<br/>Pantalla 01"]
      Arena["arena<br/>Pantalla 02"]
      Profile["profile<br/>Pantalla 03"]
      Wallet["wallet_store<br/>Pantalla 04"]
      Poker["games/poker<br/>Mesa 60 fps"]
    end
  end

  Portal["web_portal/prizes_portal<br/>prizes.tudominio.com"]

  AuthF --> Core
  Lobby --> Core
  Arena --> Core
  Profile --> Core
  Wallet --> Core
  Poker --> Core
  Features --> Shared
  Portal --> Core

  Rule["Zero-Trust: el cliente solo renderiza estado<br/>y envía intenciones. Nunca calcula reglas ni saldos."]
  Rule:::warn
  classDef warn fill:#fef3c7,stroke:#d97706,color:#000
```

**Regla de dependencia:** `features/*` puede importar `core/` y `shared/`; `core/` no importa `features/`. La mesa de póker se mantiene aislada para no arrastrar estado global.

---

## D-37 — Navegación de las 4 pantallas + mesa

**Pregunta:** ¿Cuál es el recorrido mínimo de un jugador y dónde vive el portal externo?

```mermaid
flowchart LR
  Splash["Splash / arranque"] --> Session{"¿Sesión válida?"}
  Session -->|No| Onboarding["Registro 18+<br/>Login<br/>SMS/OTP"]
  Onboarding --> Lobby["01. Inicio — Lobby"]
  Session -->|Sí| Lobby

  Lobby --> Arena["02. Arena — Competencias"]
  Lobby --> Profile["03. Perfil — Comunidad"]
  Lobby --> Wallet["04. Billetera y Tienda"]

  Arena --> Cash["Cash Social"]
  Arena --> HeadsUp["1 vs 1"]
  Arena --> SnG["Sit & Go 6/9"]
  Arena --> Private["Sala privada con código"]
  Arena --> Freeroll["Freeroll con premio"]

  Cash --> Table["Mesa Texas Hold'em<br/>2–9 jugadores"]
  HeadsUp --> Table
  SnG --> Table
  Private --> Table
  Freeroll --> Table

  Wallet --> Store["Tienda IAP / VIP"]
  Wallet --> Prize["Estado de premio"]
  Prize --> Portal["prizes.tudominio.com<br/>navegador externo"]
  Profile --> History["Historial / Rankings / Amigos"]

  Table -.->|reconexión| Table

  classDef screen fill:#dbeafe,stroke:#2563eb,color:#000
  classDef external fill:#e5e7eb,stroke:#6b7280,color:#000
  class Lobby,Arena,Profile,Wallet,Table screen
  class Portal external
```

**Criterio de aceptación:** un usuario puede registrarse, ver su bono, entrar a una mesa y reconectar sin salir de la app; el cobro de premio siempre abre el portal externo.

---

## D-38 — Portal de premios y frontera de tiendas

**Pregunta:** ¿Cómo se cumple Apple/Google sin mezclar compras IAP con premios en efectivo?

```mermaid
flowchart TB
  subgraph App["App Flutter — territorio de las tiendas"]
    Win["Ganador ve premio y estado"]
    Link["Enlace informativo<br/>sin checkout IAP"]
  end

  subgraph Portal["prizes.tudominio.com — navegador externo"]
    Login["Enlace seguro / login"]
    Kyc["Verificación KYC"]
    Status["Estado del premio<br/>24–48 h"]
    Payout["Selección de cobro"]
  end

  subgraph External["Proveedores externos"]
    KYC["Sumsub / Veriff"]
    Pay["Tremendous / Wise / Payoneer"]
    Pool[("MarketingPrizePool<br/>PROMO_PRIZE_USD")]
  end

  Win --> Link --> Portal
  Login --> Kyc --> Status
  Kyc --> KYC
  Status --> Payout --> Pay
  Pool --> Status

  Note["Apple / Google no ven enlaces de pago de premios,<br/>ni IAP de PLAY_CHIPS vinculado a premios."]
  Note:::rule
  Portal --- Note

  classDef rule fill:#dcfce7,stroke:#16a34a,color:#000
```

**Cortafuegos legal:** `PLAY_CHIPS` (Carril A) y `PROMO_PRIZE_USD` (Carril B) no se mezclan en dominio, asiento ni pantalla. La app puede mostrar el estado; el cobro ocurre exclusivamente en el portal.

---

## D-39 — Mapa de contratos C# ↔ Dart

**Pregunta:** ¿Qué DTOs deben coincidir 1:1 entre backend y Flutter?

```mermaid
flowchart LR
  subgraph CSharp["Core.Contracts.V1 — C#"]
    C1["RegisterUserRequest"]
    C2["LoginRequest"]
    C3["RefreshTokenRequest"]
    C4["AuthSessionResponse"]
    C5["FeatureFlagsDto"]
    C6["ApiErrorResponse"]
    C7["WalletBalancesResponse"]
    C8["LedgerMovementItemDto"]
    C9["PagedWalletHistoryResponse"]
    C10["CreateGameSessionTicketRequest"]
    C11["GameLiftConnectionResponse"]
    C12["SpikePingCommand / SpikePongEvent"]
    C13["SeatSnapshotDto / TableStateSnapshotEvent"]
  end

  subgraph Dart["lib/core/contracts/v1_contracts.dart"]
    D1["RegisterUserRequest"]
    D2["LoginRequest"]
    D3["RefreshTokenRequest"]
    D4["AuthSessionResponse"]
    D5["FeatureFlagsDto"]
    D6["ApiErrorResponse"]
    D7["WalletBalancesResponse"]
    D8["LedgerMovementItemDto"]
    D9["PagedWalletHistoryResponse"]
    D10["CreateGameSessionTicketRequest"]
    D11["GameLiftConnectionResponse"]
    D12["SpikePingCommand / SpikePongEvent"]
    D13["SeatSnapshotDto / TableStateSnapshotEvent"]
  end

  C1 --- D1
  C2 --- D2
  C3 --- D3
  C4 --- D4
  C5 --- D5
  C6 --- D6
  C7 --- D7
  C8 --- D8
  C9 --- D9
  C10 --- D10
  C11 --- D11
  C12 --- D12
  C13 --- D13

  Convention["camelCase · ISO-8601 UTC · montos enteros<br/>Protocolo realtime v1.0 · edad mínima 18"]
  Convention:::rule
  classDef rule fill:#fef3c7,stroke:#d97706,color:#000
```

**Riesgo a vigilar:** cualquier cambio de nombre o tipo en C# debe replicarse en Dart en el mismo PR. `AuthSessionResponse` y `TableStateSnapshotEvent` son los contratos de mayor impacto.

---

## D-40 — Roadmap Gantt de 6 sprints (11 semanas)

**Pregunta:** ¿Cómo se distribuye el horizonte oficial?

```mermaid
gantt
  title AlrPokerPlatform — 6 Sprints / 11 Semanas (fechas ilustrativas)
  dateFormat YYYY-MM-DD
  axisFormat %d %b
  todayMarker off

  section Fundación
  Sprint 1 — Esqueleto E2E, Auth 18+, billetera y spike GameLift :s1, 2026-01-05, 7d

  section Juego
  Sprint 2 — Mesa Texas Hold'em, buy-in/cash-out y reconexión :s2, after s1, 14d
  Sprint 3 — Carril A, VIP, hand_histories y reconciliación :s3, after s2, 14d

  section Competencia
  Sprint 4 — Lobby, Arena, Sit & Go, privadas y freerolls :s4, after s3, 14d

  section Confianza
  Sprint 5 — Perfil, antifraude, portal de premios, KYC y pagos :s5, after s4, 14d
  Sprint 6 — Hardening, 3.000 bots, PITR y Release Candidate :s6, after s5, 14d

  section Hito
  Release Candidate Fase 1 :milestone, after s6, 0d
```

**Nota:** las fechas son ilustrativas (lunes de inicio). El compromiso oficial es relativo: 1 semana + 5 bloques de 2 semanas = 11 semanas.

---

## D-41 — Dependencias de entregables verticales

**Pregunta:** ¿Qué debe existir antes de que otro entregable sea demostrable?

```mermaid
flowchart LR
  Auth["Auth 18+<br/>JWT + refresh"] --> Wallet["Billetera PLAY_CHIPS<br/>bono inicial"]
  Auth --> Ticket["Ticket GameLift<br/>HMAC ≤ 2 min"]
  Wallet --> BuyIn["Buy-in / Cash-out<br/>escrow atómico"]
  Ticket --> Table["Mesa jugable<br/>2–9 jugadores"]
  BuyIn --> Table
  Table --> Hands["Hand histories<br/>liquidación + outbox"]
  Hands --> Lobby["Lobby / Arena<br/>Redis presencia"]
  Lobby --> Tournaments["Sit & Go<br/>Freerolls"]
  Tournaments --> Prizes["Premios PROMO_PRIZE_USD<br/>portal + KYC"]
  Prizes --> Risk["Antifraude 24–48 h<br/>+ AML"]
  Risk --> RC["Hardening + DR<br/>Release Candidate"]

  classDef done fill:#dcfce7,stroke:#16a34a,color:#000
  classDef next fill:#fef3c7,stroke:#d97706,color:#000
  class Auth,Wallet,Ticket done
  class BuyIn,Table,Hands,Lobby,Tournaments,Prizes,Risk,RC next
```

**Ruta crítica:** Auth → Wallet → Buy-in → Mesa → Liquidación. Si falla la liquidación, no se puede abrir Arena ni freerolls con premio.

---

## D-42 — Capacidades Fase 1 vs Fase 2

**Pregunta:** ¿Qué está activo, qué está apagado y qué cortafuegos los separa?

```mermaid
flowchart TB
  subgraph Phase1["Fase 1 — activo"]
    PC["PLAY_CHIPS<br/>Carril A"]
    PP["PROMO_PRIZE_USD<br/>Carril B"]
    VIP["VIP / cosméticos"]
    FR["Freerolls con premio"]
    Social["Cash social / 1v1 / Sit & Go"]
  end

  subgraph Firewall["Cortafuegos ADR-005"]
    NoP2P["Prohibido P2P de PLAY_CHIPS"]
    NoPaidFR["Prohibido compra/VIP/rebuy<br/>en freeroll con premio"]
    NoCross["Prohibido asiento cruzado<br/>PLAY_CHIPS ↔ premios/dinero real"]
    Age["18+ y SMS/OTP en freerolls"]
  end

  subgraph Phase2["Fase 2 — apagado"]
    RT["REAL_TOKENS"]
    PSP["PSP high-risk MCC 7995"]
    Rake["Rake / entry fee"]
    License["Licencia por país"]
  end

  Phase1 --> Firewall
  Firewall -->|3 gatillos + licencia + RNG| Phase2
  Flag["FeatureFlag:RealMoneyEnabled = false"] -.->|bloquea| RT

  classDef active fill:#dcfce7,stroke:#16a34a,color:#000
  classDef guard fill:#fef3c7,stroke:#d97706,color:#000
  classDef off fill:#e5e7eb,stroke:#6b7280,color:#000,stroke-dasharray: 5 5
  class PC,PP,VIP,FR,Social active
  class NoP2P,NoPaidFR,NoCross,Age guard
  class RT,PSP,Rake,License,Flag off
```

**Implementación actual:** el dominio ya rechaza `REAL_TOKENS` y las transferencias P2P; la UI y los adaptadores de Fase 2 se mantienen apagados hasta cumplir los gatillos.

---

## Enlaces

- [01 — Contexto, contenedores y componentes](./01_contexto_contenedores_componentes.md)
- [06 — Despliegue AWS, CI/CD y seguridad](./06_despliegue_aws_cicd_seguridad.md)
- [08 — Operaciones y Disaster Recovery](./08_operaciones_y_disaster_recovery.md)
