# 06 — Despliegue AWS, CI/CD y Seguridad

> **Estado:** D-31 a D-35 reflejan la IaC de Staging y los workflows actuales. GameLift con acceso privado a RDS sigue siendo un riesgo de integración.
> **Fuente:** `infra/terraform/`, `.github/workflows/`, `src/WebApi.Gateway/Program.cs`, `docs/05-operations-and-runbooks/`.

---

## D-31 — Despliegue AWS + Cloudflare (Staging)

**Pregunta:** ¿Dónde corre cada pieza y qué red la contiene?

```mermaid
flowchart TB
  User(("Internet<br/>Jugador / Portal"))

  subgraph CF["Cloudflare — borde global"]
    Edge["DNS · WAF · DDoS · Rate Limiting<br/>Geo-Fencing · CDN · WebSocket"]
  end

  subgraph AWS["AWS — cuenta staging"]
    subgraph VPC["VPC — 2 Availability Zones"]
      subgraph Public["Subredes públicas"]
        ALB["Application Load Balancer<br/>HTTPS 443"]
        NAT["NAT Gateway<br/>salida controlada"]
      end

      subgraph Private["Subredes privadas"]
        ECS["ECS Fargate<br/>WebApi.Gateway :8080"]
        RDS[("RDS PostgreSQL 17<br/>Multi-AZ · PITR ≥ 7 días")]
        Redis[("ElastiCache Redis 7<br/>TLS · cifrado en reposo")]
      end
    end

    subgraph Managed["Servicios gestionados"]
      GL["Amazon GameLift<br/>Container Fleet · GameServer.Host"]
      ECR["ECR inmutable<br/>escaneo al push"]
      S3["S3 avatares<br/>privado · TLS obligatorio"]
      KMS["KMS + Secrets Manager<br/>JWT · Stripe · Redis · RDS"]
      CW["CloudWatch Logs / Metrics<br/>alarmas P1"]
    end
  end

  User --> Edge
  Edge -->|HTTPS / WSS| ALB
  ALB -->|HTTP 8080| ECS
  ECS -->|SQL TLS| RDS
  ECS -->|Redis TLS| Redis
  ECS -->|presigned URL| S3
  ECS -->|lee secretos| KMS
  ECS -->|logs JSON| CW
  ECR -->|imagen inmutable| ECS
  ECR -->|imagen inmutable| GL
  User -->|WSS ticket firmado| GL
  GL -.->|OBJETIVO: VPC peering / endpoint privado| RDS
  GL -.->|OBJETIVO: VPC peering / endpoint privado| Redis
  GL -->|logs| CW
  NAT -->|egress| User

  classDef risk fill:#f8d7da,stroke:#dc3545,color:#000,stroke-width:2px
  class GL risk
```

**Riesgo abierto:** el `awscc_gamelift_container_fleet` actual no declara VPC peering hacia RDS/Redis. Antes de Sprint 2 hay que decidir: peering, PrivateLink o un endpoint de datos dedicado para GameLift. Sin eso, el servidor autoritativo no puede persistir `hand_histories` de forma privada.

---

## D-32 — Zonas de confianza Zero-Trust

**Pregunta:** ¿Qué puede hablar con qué y dónde se aplican los controles?

```mermaid
flowchart TB
  subgraph Z0["Zona 0 — No confiable"]
    App["Flutter iOS / Android / Web"]
    Portal["prizes.tudominio.com"]
    Hostile["Tráfico hostil / bots / países bloqueados"]
  end

  subgraph Z1["Zona 1 — Borde"]
    WAF["Cloudflare WAF<br/>rate limit · geo-fencing · DDoS"]
  end

  subgraph Z2["Zona 2 — Pública controlada"]
    ALB["ALB HTTPS<br/>TLS estricto"]
  end

  subgraph Z3["Zona 3 — Privada"]
    API["WebApi.Gateway<br/>JWT ≤ 15 min"]
    Game["GameLift / GameServer.Host<br/>ticket HMAC ≤ 2 min"]
    DB[("RDS PostgreSQL<br/>sin IP pública")]
    Cache[("Redis<br/>sin IP pública")]
    S3["S3 privado<br/>presigned ≤ 15 min"]
  end

  subgraph Z4["Zona 4 — Secretos"]
    Secrets["KMS + Secrets Manager<br/>cero secretos en Git"]
  end

  App -->|HTTPS/WSS| WAF
  Portal -->|HTTPS| WAF
  Hostile -.->|bloqueado| WAF
  WAF -->|proxy| ALB
  ALB --> API
  API -->|JWT validado| DB
  API --> Cache
  API --> S3
  API --> Secrets
  App -->|ticket firmado| Game
  Game --> DB
  Game --> Cache

  classDef hostile fill:#f8d7da,stroke:#dc3545,color:#000
  classDef trusted fill:#dcfce7,stroke:#16a34a,color:#000
  class Hostile hostile
  class WAF,ALB,API,Game,DB,Cache,S3,Secrets trusted
```

**Controles por zona:**
- **Zona 0:** todo input es hostil (`DELTA`); el cliente no calcula reglas ni saldos.
- **Zona 1:** WAF, rate limiting, geo-fencing y bloqueo de países de la *Legal Opinion*.
- **Zona 2:** solo HTTPS; ALB no expone HTTP.
- **Zona 3:** sin IP pública; security groups mínimos; TLS a datos.
- **Zona 4:** credenciales rotadas y leídas por IAM; nada en `appsettings` ni en el repositorio.

---

## D-33 — Pipeline CI/CD

**Pregunta:** ¿Qué compuertas debe pasar un cambio antes de tocar Staging?

```mermaid
flowchart LR
  PR["Pull Request"] --> Size["PR Size Guard<br/>≤ 100 líneas/commit<br/>≤ 1.000 líneas/PR"]
  Size --> CI["CI .NET 9"]
  CI --> Fmt["dotnet format<br/>--verify-no-changes"]
  Fmt --> Build["dotnet build Release<br/>TreatWarningsAsErrors"]
  Build --> Test["dotnet test<br/>cobertura XPlat"]
  Test --> Arch["Architecture.Tests<br/>BETA + ApplicationBoundary"]
  Arch -->|verde| Merge["Merge a main"]

  Merge --> Deploy["deploy-staging.yml<br/>workflow_dispatch"]
  Deploy --> OIDC["GitHub OIDC<br/>assume role temporal"]
  OIDC --> ECR["Build + push imágenes<br/>tag inmutable"]
  ECR --> ECS["ECS update-service<br/>force new deployment"]
  ECS --> Smoke["Smoke: /health/live<br/>/health/ready"]

  PR --> TF["infra-terraform.yml"]
  TF --> TFmt["terraform fmt -check"]
  TFmt --> TVal["terraform validate"]
  TVal --> TPlan["terraform plan"]
  TPlan -->|aprobación manual| TApply["terraform apply"]

  classDef gate fill:#fef3c7,stroke:#d97706,color:#000
  classDef success fill:#dcfce7,stroke:#16a34a,color:#000
  class Size,Fmt,Build,Test,Arch,TFmt,TVal gate
  class Merge,Smoke,TApply success
```

**Regla:** no hay `deploy` directo desde un PR. Staging se promueve con tag inmutable (SHA corto) y `workflow_dispatch`; producción Fase 1 reutiliza el mismo artefacto.

---

## D-34 — Promoción de ambientes

**Pregunta:** ¿Cómo se asciende un cambio de local a producción sin reescribirlo?

```mermaid
flowchart LR
  Local["Local<br/>docker compose + InMemory<br/>PostgreSQL 17 + Redis 7"] --> CI["CI<br/>format + build + test + arch"]
  CI -->|cobertura ≥ 95% crítico<br/>≥ 80% global| Staging["Staging AWS<br/>Cloudflare + ECS + GameLift + RDS"]
  Staging -->|E2E vertical verde| Prod["Producción Fase 1<br/>PLAY_CHIPS + PROMO_PRIZE_USD"]
  Staging -.->|FeatureFlag false| Phase2["Fase 2<br/>REAL_TOKENS apagado"]
  Prod -->|3 gatillos + licencia + RNG| Phase2

  classDef env fill:#dbeafe,stroke:#2563eb,color:#000
  classDef gate fill:#fef3c7,stroke:#d97706,color:#000
  classDef off fill:#e5e7eb,stroke:#6b7280,color:#000,stroke-dasharray: 5 5
  class Local,CI,Staging,Prod env
  class Phase2 off
```

**Criterio de cierre:** un sprint solo pasa a `Prod` si la demo vertical corre E2E en Staging y los gates `BETA`, `GAMMA`, `DELTA`, `ZETA` están en verde.

---

## D-35 — Observabilidad y `CorrelationId`

**Pregunta:** ¿Cómo se sigue una petición desde el cliente hasta el asiento contable?

```mermaid
flowchart LR
  Client["Cliente / Portal"] -->|X-Correlation-Id| Edge["Cloudflare"]
  Edge --> API["WebApi.Gateway"]
  API -->|genera UUIDv7 si falta| Scope["Log Scope<br/>CorrelationId"]
  Scope --> Logs["Logs JSON<br/>CloudWatch"]
  API -->|/health/live| Health["ALB / ECS health check"]
  API -->|/health/ready| Health
  API -.->|OTel traces<br/>OBJETIVO| OTel["OpenTelemetry Collector"]
  OTel --> Logs
  Logs --> Alarms["CloudWatch Alarms"]
  Alarms -->|P1| OnCall["On-call / Runbook"]
  Job["Vigilancia contable"] -->|Σ débitos ≠ Σ créditos| Alarms
  Job -->|MarketingPrizePool sobre tope| Alarms

  classDef critical fill:#f8d7da,stroke:#dc3545,color:#000
  class Alarms,OnCall critical
```

**Regla `ZETA`:** logs JSON con `CorrelationId`, sin PII, sin tokens y sin secretos. Un P1 contable (descuadre o tope de premios) despierta al on-call, no espera al horario laboral.

---

## Enlaces

- [01 — Contexto, contenedores y componentes](./01_contexto_contenedores_componentes.md)
- [07 — Cliente Flutter, portal y roadmap](./07_cliente_flutter_portal_y_roadmap.md)
- [08 — Operaciones y Disaster Recovery](./08_operaciones_y_disaster_recovery.md)
