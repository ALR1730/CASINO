# Registro de Decisiones Arquitectónicas (ADRs)

## ADRs Fundacionales Cerrados
Los `ADR-001` al `ADR-006` están formalizados en [02_plan_maestro_arquitectura_y_sprints_v2_1_0.md](../02_plan_maestro_arquitectura_y_sprints_v2_1_0.md):
- **ADR-001:** AWS + Amazon GameLift como infraestructura única (PlayFab descartado). **Superseded por ADR-008.**
- **ADR-002:** Monolito Modular en `.NET 9` con puertos multi-juego (`Core.Gaming.Contracts`).
- **ADR-003:** Libro Mayor de Doble Partida con 3 dominios contables aislados (`PLAY_CHIPS`, `PROMO_PRIZE_USD`, `REAL_TOKENS`).
- **ADR-004:** Cliente Flutter *Zero-Trust*.
- **ADR-005:** Cortafuegos Legal de Fase 1 en código.
- **ADR-006:** Máquina de estados de premios (24–48 h) y portal web desacoplado (`prizes.tudominio.com`).
- **[ADR-007](./adr_007_spike_gamelift_densidad_y_transporte.md):** Spike Amazon GameLift — Transporte WebSocket nativo (`.NET 9` Kestrel, `p95 = 13.10 ms`) y densidad multi-mesa (`150–250` mesas/contenedor). *Transporte vigente; hosting de juego ajustado por ADR-008.*
- **[ADR-008](./adr_008_stack_gratuito_vercel_render_neon_supabase.md):** Stack gratuito (`$0`) — Vercel (frontend/portal), Render (Gateway + GameServer), Neon (PostgreSQL 17), Supabase Storage (avatares); sin Redis, AWS, GameLift ni Terraform en el MVP.

## Convención para Nuevos ADRs (`ADR-009+`)
Guardar cada nueva decisión en esta carpeta como `adr_NNN_titulo_corto.md` usando las 3 secciones del **Protocolo EPSILON**:
1. **Contexto y Decisión (Qué cambia)**
2. **Justificación Técnica (Por qué se diseñó así)**
3. **Consecuencias, Límites y Riesgos Operativos**
