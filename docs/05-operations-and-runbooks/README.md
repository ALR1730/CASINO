# Operaciones, Runbooks y SOPs (`05-operations-and-runbooks`)

Todo procedimiento operativo almacenado aquí debe ser ejecutable en **$\le 5$ pasos verificables** (estándar **DX & DevOps** de ALR COMPANY).

## Nomenclatura Estándar
- `rb_01_...md` — **Runbooks técnicos** (ej. `rb_01_restauracion_pitr_rds_postgresql.md`, `rb_02_reconciliacion_escrow_caida_gamelift.md`).
- `sop_01_...md` — **Procedimientos operativos de negocio/seguridad** (ej. `sop_01_auditoria_antifraude_premios_24_48h.md`).
- `stress_01_...md` — **Reportes de carga y caos** (ej. `stress_01_reporte_3000_bots_sprint6.md`).

## Runbooks vigentes
- [rb_01_despliegue_render_neon.md](rb_01_despliegue_render_neon.md) — despliegue gratuito de Gateway y GameServer en Render con PostgreSQL 17 en Neon.
