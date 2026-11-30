# Contrato de Ejecución ALPHA — Taxonomía Escalable `docs/` y Manual Sprint 1

## 1. Alcance y Archivos Afectados
- Reubicación limpia desde la raíz hacia `docs/` conservando historial Git (`git mv`):
  - `01_gobernanza_de_ingenier_a_y_est_ndares_alr_proyecto_p_ker.md` -> `docs/01-governance/01_gobernanza_ingenieria_y_estandares_alr.md`
  - `02_plan_maestro_de_arquitectura_y_sprints_v2_1_0.md` -> `docs/02-architecture/02_plan_maestro_arquitectura_y_sprints_v2_1_0.md`
  - `03_marco_legal_presupuesto_y_operaci_n_en_dos_fases_v3_1_0.md` -> `docs/03-legal-and-finance/03_marco_legal_presupuesto_y_operacion_dos_fases_v3_1_0.md`
  - `04_contrato_ejecucion_dia_1_sprint_1_alpha.md` -> `docs/04-sprints/sprint-01/01_contrato_ejecucion_dia_1_alpha.md`
- Nuevos archivos de organización documental y ejecución del Sprint 1:
  - `docs/README.md` (índice maestro y guía rápida de clasificación para futuros documentos)
  - `docs/02-architecture/adrs/README.md` (plantilla y registro de ADRs)
  - `docs/04-sprints/README.md` (estándar repetible para `sprint-01` .. `sprint-06`)
  - `docs/04-sprints/sprint-01/02_manual_ejecucion_nominal_sprint_1.md` (asignación exacta y tiempos límite para Angel, Cristian, Ray y Josué)
  - `docs/04-sprints/sprint-02/.gitkeep` .. `docs/04-sprints/sprint-06/.gitkeep`
  - `docs/05-operations-and-runbooks/README.md`
- Actualización de enlaces en `README.md` raíz.

## 2. Criterios de Aceptación (`GIVEN / WHEN / THEN`)
- **GIVEN** la raíz del repositorio **WHEN** un miembro del equipo inspecciona los directorios **THEN** encuentra únicamente `README.md` en raíz y toda la documentación técnica, legal y de sprints clasificada bajo `docs/`.
- **GIVEN** un nuevo sprint, ADR o runbook futuro **WHEN** alguien necesita documentarlo **THEN** `docs/README.md` define la carpeta y prefijo numérico exacto en menos de 10 segundos.
- **GIVEN** `docs/04-sprints/sprint-01/02_manual_ejecucion_nominal_sprint_1.md` **WHEN** Angel, Cristian, Ray o Josué lo consultan **THEN** tienen sus ramas, archivos permitidos/prohibidos, horarios de corte y criterios de cierre del Sprint 1 sin ambigüedades.
