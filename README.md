# AlrPokerPlatform — Plataforma Competitiva Multi-Juego (Módulo 1: Póker)

> **ALR COMPANY** · Líder y Founder: **Angel Luis Rosario**  
> **Arquitectura:** Monolito Modular `.NET 9` (Clean/Onion `BETA`) + `Amazon GameLift` + `PostgreSQL 17` + `Redis 7` + `Flutter` (Zero-Trust)

---

## 1. Documentación Oficial del Repositorio

| # | Documento | Alcance |
| :---: | :--- | :--- |
| **01** | [01_gobernanza_de_ingenier_a_y_est_ndares_alr_proyecto_p_ker.md](./01_gobernanza_de_ingenier_a_y_est_ndares_alr_proyecto_p_ker.md) | Normativa v5.2.0: Protocolos `ALPHA`, `BETA`, `GAMMA`, `DELTA`, `EPSILON`, `ZETA` y `QA & TDD`. |
| **02** | [02_plan_maestro_de_arquitectura_y_sprints_v2_1_0.md](./02_plan_maestro_de_arquitectura_y_sprints_v2_1_0.md) | Plan Maestro v2.1.0: ADRs, topología AWS/GameLift/Cloudflare y 6 Sprints (11 semanas). |
| **03** | [03_marco_legal_presupuesto_y_operaci_n_en_dos_fases_v3_1_0.md](./03_marco_legal_presupuesto_y_operaci_n_en_dos_fases_v3_1_0.md) | Marco Legal v3.1.0: Cortafuegos Fase 1 (`PLAY_CHIPS` vs `PROMO_PRIZE_USD`) y gatillos Fase 2 (`REAL_TOKENS`). |
| **04** | [04_contrato_ejecucion_dia_1_sprint_1_alpha.md](./04_contrato_ejecucion_dia_1_sprint_1_alpha.md) | Contrato de Ejecución congelado del Día 1 / Sprint 1 (Solución `.NET 9`, SQL `v1` y DTOs C#/Dart). |

---

## 2. Arranque Rápido en <= 5 Pasos (Estándar DX)

1. **Configurar variables locales (cero secretos en Git):**
   ```bash
   cp .env.example .env
   ```
2. **Levantar PostgreSQL 17 (con migración `001` auto-aplicada) y Redis 7:**
   ```bash
   docker compose -f docker-compose.dev.yml up -d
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

## 3. Estructura del Repositorio y Propiedad Nominal

```plaintext
.
├── .alr/specs/                         # Contratos de Ejecución en disco (Protocolo ALPHA)
├── .github/                            # Pipeline CI (.NET 9) y plantilla de PR (EPSILON + ZETA)
├── infra/terraform/                    # IaC AWS + Cloudflare [Angel]
├── lib/                                # Cliente Flutter Multi-Plataforma Zero-Trust [Josué]
│   └── core/contracts/v1_contracts.dart
├── migrations/                         # Esquemas e invariantes SQL PostgreSQL [Cristian + Ray]
│   └── 001_sprint1_identity_and_ledger.sql
├── src/
│   ├── BuildingBlocks/
│   │   ├── Core.Domain/                # Primitivas puras, Result<T>, UUIDv7 [Angel]
│   │   ├── Core.Gaming.Contracts/      # Puertos multi-juego + DTOs congelados V1 [Angel + Ray]
│   │   └── Core.Infrastructure/        # CSPRNG, telemetría y base de infraestructura [Angel + Cristian]
│   ├── Modules/
│   │   ├── Identity.Kyc/               # Auth JWT <=15m, Refresh Rotation, 18+, KYC [Angel + Ray]
│   │   ├── Finance.Ledger/             # Doble Partida inmutable en 3 dominios [Ray + Cristian]
│   │   ├── Games.Poker/                # Dominio puro de Póker + aplicación autoritativa [Cristian + Angel]
│   │   ├── Competition.Arena/          # Orquestación GameLift, Sit & Go, Freerolls [Angel + Cristian]
│   │   ├── Social.Profile/             # Perfil, stats, amigos, rankings Redis [Cristian + Angel]
│   │   └── Security.AntiFraud/         # Device fingerprint, IP velocity, ventana 24-48h [Angel + Cristian]
│   ├── GameServer.Host/                # Host autoritativo .NET 9 para Amazon GameLift [Angel]
│   └── WebApi.Gateway/                 # Delivery HTTP sin lógica de negocio [Angel]
├── tests/
│   ├── Architecture.Tests/             # Gate automático NetArchTest (Protocolo BETA)
│   ├── Identity.Kyc.Domain.Tests/      # TDD Identidad y 18+
│   ├── Finance.Ledger.Domain.Tests/    # TDD Doble Partida y Cortafuegos Legal (>= 95%)
│   └── Games.Poker.Domain.Tests/       # TDD Baraja y Cartas (>= 95%)
└── web_portal/prizes_portal/           # Portal web desacoplado prizes.tudominio.com [Josué + Ray]
```
