# AlrPokerPlatform — Plataforma Competitiva Multi-Juego (Módulo 1: Póker)

> **ALR COMPANY** · Líder y Founder: **Angel Luis Rosario**  
> **Arquitectura:** Monolito Modular `.NET 9` (Clean/Onion `BETA`) + WebSocket nativo + `PostgreSQL 17 (Neon)` + `Flutter` (Zero-Trust)
>
> **Stack gratuito (`$0`):** Vercel (Flutter Web / portal) · Render (Gateway + GameServer) · Neon (PostgreSQL) · Supabase Storage — ver [`ADR-008`](./docs/02-architecture/adrs/adr_008_stack_gratuito_vercel_render_neon_supabase.md)

---

## 1. Centro de Documentación (`docs/`)

Toda la documentación oficial, legal, arquitectónica y de sprints está centralizada en [`docs/README.md`](./docs/README.md):

| Categoría | Documento Principal |
| :--- | :--- |
| **Índice Maestro** | [docs/README.md](./docs/README.md) *(incluye guía rápida para guardar futuros documentos)* |
| **01. Gobernanza** | [01_gobernanza_ingenieria_y_estandares_alr.md](./docs/01-governance/01_gobernanza_ingenieria_y_estandares_alr.md) |
| **02. Arquitectura** | [02_plan_maestro_arquitectura_y_sprints_v2_1_0.md](./docs/02-architecture/02_plan_maestro_arquitectura_y_sprints_v2_1_0.md) · [ADRs](./docs/02-architecture/adrs/README.md) (stack vigente: [ADR-008](./docs/02-architecture/adrs/adr_008_stack_gratuito_vercel_render_neon_supabase.md)) · [Diagramas C4/ER/Secuencia/Despliegue](./docs/02-architecture/diagrams/README.md) |
| **03. Legal y Finanzas** | [03_marco_legal_presupuesto_y_operacion_dos_fases_v3_1_0.md](./docs/03-legal-and-finance/03_marco_legal_presupuesto_y_operacion_dos_fases_v3_1_0.md) |
| **04. Sprints** | [01_contrato_ejecucion_dia_1_alpha.md](./docs/04-sprints/sprint-01/01_contrato_ejecucion_dia_1_alpha.md) · [02_manual_ejecucion_nominal_sprint_1.md](./docs/04-sprints/sprint-01/02_manual_ejecucion_nominal_sprint_1.md) · [Plan en solitario 4 fases](./docs/04-sprints/plan_solo_4_fases_stack_gratuito.md) |
| **05. Operaciones / DR** | [Runbooks y SOPs](./docs/05-operations-and-runbooks/README.md) |

---

## 2. Arranque Rápido en <= 5 Pasos (Estándar DX)

1. **Configurar variables locales (cero secretos en Git):**
   ```bash
   cp .env.example .env
   ```
2. **Levantar PostgreSQL 17 local (con migraciones `000`, `001` y `002` auto-aplicadas) y Redis 7 opcional** *(alternativa sin Docker: usar una rama de desarrollo de Neon y exportar `ConnectionStrings__Postgres`)*:
   ```bash
   docker compose -f docker-compose.dev.yml up -d
   ```
   Para ejecutar el Gateway contra PostgreSQL en lugar de la persistencia en memoria:
   ```bash
   export ConnectionStrings__Postgres="Host=localhost;Port=5432;Database=alr_poker_dev;Username=alr_dev_user;Password=<tu-password-local>"
   export Identity__Persistence=Postgres
   dotnet run --project src/WebApi.Gateway
   ```
   Los tests de integración PostgreSQL se ejecutan definiendo `ALR_TEST_POSTGRES` con una cadena de conexión a una base de pruebas; si la variable no existe, se omiten sin fallar:
   ```bash
   dotnet test tests/Infrastructure.Integration.Tests
   ```
3. **Compilar la solución `.NET 9` con cero advertencias (`TreatWarningsAsErrors=true`):**
   ```bash
   dotnet build AlrPokerPlatform.sln
   ```
4. **Ejecutar gates de arquitectura (`BETA`) y suite TDD (`>= 95%` en dominios críticos):**
   ```bash
   dotnet test AlrPokerPlatform.sln --collect:"XPlat Code Coverage"
   ```
5. **Verificar formato y estilo limpio (`GAMMA`):**
   ```bash
   dotnet format AlrPokerPlatform.sln --verify-no-changes
   ```

---

## 3. Despliegue Gratuito (Render + Neon)

- **Blueprint:** [`render.yaml`](./render.yaml) define `WebApi.Gateway`, `GameServer.Host` y sus variables compartidas.
- **Runbook:** [`docs/05-operations-and-runbooks/rb_01_despliegue_render_neon.md`](./docs/05-operations-and-runbooks/rb_01_despliegue_render_neon.md) cubre Neon, Render, verificación end-to-end y el pendiente de Vercel.
- **Conectividad:** `ConnectionStrings__Postgres` se configura como secreto en Render con el endpoint *pooled* de Neon en formato `Npgsql`; no se versiona.

---

## 4. Estructura del Repositorio y Propiedad Nominal

```plaintext
.
├── .alr/specs/                         # Especificaciones técnicas por PR (Protocolo ALPHA)
├── .github/                            # Pipeline CI (.NET 9) y plantilla de PR (EPSILON + ZETA)
├── docs/                               # Centro único de documentación escalable
│   ├── 01-governance/                  # Normativa de ingeniería y protocolos ALR
│   ├── 02-architecture/                # Plan maestro, adrs/ y diagrams/ (Mermaid)
│   ├── 03-legal-and-finance/           # Marco regulatorio, presupuestos y compliance
│   ├── 04-sprints/                     # Carpetas sprint-01/ .. sprint-06/
│   └── 05-operations-and-runbooks/     # Runbooks operativos y SOPs
├── infra/terraform/                    # Referencia legada AWS (no usada en el MVP, ver ADR-008)
├── lib/                                # Cliente Flutter Multi-Plataforma Zero-Trust (Flutter Web en Vercel)
│   └── core/contracts/v1_contracts.dart
├── migrations/                         # Esquemas e invariantes SQL PostgreSQL [Cristian + Ray]
│   └── 001_sprint1_identity_and_ledger.sql
├── src/
│   ├── BuildingBlocks/                 # Core.Domain, Core.Gaming.Contracts, Core.Infrastructure
│   ├── Modules/                        # Identity.Kyc, Finance.Ledger, Games.Poker, Arena, Profile, AntiFraud
│   ├── GameServer.Host/                # Host autoritativo .NET 9 (WebSocket; Render en stack gratuito)
│   └── WebApi.Gateway/                 # Delivery HTTP sin lógica de negocio (Render)
├── tests/                              # Architecture.Tests + suites TDD de dominio
└── web_portal/prizes_portal/           # Portal web desacoplado prizes.tudominio.com (Vercel)
```
