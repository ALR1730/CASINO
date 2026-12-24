# Centro de Documentación Oficial — `AlrPokerPlatform` (ALR COMPANY)

> **Regla de Oro Documental:** Ningún documento suelto vive en la raíz del repositorio (excepto el `README.md` principal). Todo documento nuevo se guarda en su categoría correspondiente siguiendo el prefijo numérico `NN_nombre_en_snake_case.md`.

---

## 1. Índice Navegable Actual

### `01-governance/` — Gobernanza y Estándares de Ingeniería
- [01_gobernanza_ingenieria_y_estandares_alr.md](./01-governance/01_gobernanza_ingenieria_y_estandares_alr.md) — Normativa oficial v5.2.0 (`ALPHA`, `BETA`, `GAMMA`, `DELTA`, `EPSILON`, `ZETA`, `QA & TDD`).
- [02_regla_tamano_commits_y_prs.md](./01-governance/02_regla_tamano_commits_y_prs.md) — Límite obligatorio de tamaño (`<= 100` líneas/commit y `<= 1,000` líneas/PR).

### `02-architecture/` — Arquitectura Maestra y Decisiones (ADRs)
- [02_plan_maestro_arquitectura_y_sprints_v2_1_0.md](./02-architecture/02_plan_maestro_arquitectura_y_sprints_v2_1_0.md) — Plan maestro de módulos `.NET 9` / `Flutter` y hoja de ruta de 6 Sprints (11 semanas); **stack vigente gratuito según [ADR-008](./02-architecture/adrs/adr_008_stack_gratuito_vercel_render_neon_supabase.md)**.
- [adrs/README.md](./02-architecture/adrs/README.md) — Índice de ADRs (`ADR-001` a `ADR-008`; `ADR-001` superseded por `ADR-008`).
- [diagrams/README.md](./02-architecture/diagrams/README.md) — Catálogo de 45 diagramas Mermaid: C4, capas `BETA`, dominio, ER, secuencias, estados, AWS/CI-CD, Flutter/roadmap y DR.

### `03-legal-and-finance/` — Marco Legal, Presupuesto y Compliance (Fases 1 y 2)
- [03_marco_legal_presupuesto_y_operacion_dos_fases_v3_1_0.md](./03-legal-and-finance/03_marco_legal_presupuesto_y_operacion_dos_fases_v3_1_0.md) — Cortafuegos Fase 1 (`PLAY_CHIPS` vs `PROMO_PRIZE_USD`), reglas AML/KYC, cumplimiento Apple/Google y gatillos cuantitativos hacia Fase 2 (`REAL_TOKENS`).

### `04-sprints/` — Contratos, Asignaciones y Cierres por Sprint
- [04-sprints/README.md](./04-sprints/README.md) — Estándar de 3 archivos por cada sprint (`sprint-01` al `sprint-06`).
- [plan_solo_4_fases_stack_gratuito.md](./04-sprints/plan_solo_4_fases_stack_gratuito.md) — **Plan vigente en solitario (4 fases, coste `$0`)** con Vercel + Render + Neon + Supabase Storage.
- **Sprint 1 (Semana 1 — referencia histórica):**
  - [sprint-01/01_contrato_ejecucion_dia_1_alpha.md](./04-sprints/sprint-01/01_contrato_ejecucion_dia_1_alpha.md) — Solución `.NET 9`, esquema SQL `v1` y DTOs congelados C#/Dart.
  - [sprint-01/02_manual_ejecucion_nominal_sprint_1.md](./04-sprints/sprint-01/02_manual_ejecucion_nominal_sprint_1.md) — Qué hace exactamente Angel, Cristian, Ray y Josué con fechas y horas límite.

### `05-operations-and-runbooks/` — Operación Cloud, DR (PITR) y SOPs
- [05-operations-and-runbooks/README.md](./05-operations-and-runbooks/README.md) — Estructura para Runbooks ($\le 5$ pasos), simulacros PITR, SOP de auditoría antifraude 24–48 h y reportes de carga.

---

## 2. Guía Rápida: ¿Dónde Guardo un Documento Nuevo?

| Tipo de documento que vas a crear | Carpeta exacta | Formato del nombre |
| :--- | :--- | :--- |
| Norma de código, flujo Git, calidad o seguridad | `docs/01-governance/` | `NN_tema_normativo.md` |
| Decisión técnica nueva (ej. protocolo WS, caché, cambio de proveedor) | `docs/02-architecture/adrs/` | `adr_009_titulo_corto.md` |
| Diagrama de contexto, contenedores, dominio, ER, flujo, estado, despliegue o DR | `docs/02-architecture/diagrams/` | `NN_tema.md` (con bloque `mermaid`) |
| Opinión legal, países permitidos, bases de *Freerolls*, SKUs/precios | `docs/03-legal-and-finance/` | `NN_tema_legal_o_financiero.md` |
| Contrato Día 1, asignación de equipo o acta de demo de un Sprint | `docs/04-sprints/sprint-XX/` | `01_contrato...`, `02_manual...`, `03_cierre...` |
| Procedimiento de despliegue (Render/Neon/Vercel), backup, SOP de pagos/antifraude | `docs/05-operations-and-runbooks/` | `rb_01_nombre_procedimiento.md` |
| Especificación técnica puntual previa a un PR (Protocolo `ALPHA`) | `.alr/specs/<nombre-rama-o-tarea>/` | `plan.md` |
