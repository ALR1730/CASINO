# Contrato de Ejecución ALPHA — Set Completo de Diagramas de Arquitectura

| Campo | Valor |
| :--- | :--- |
| **ID Especificación** | `architecture-diagrams` |
| **Rama Git sugerida** | `docs/architecture-diagrams` (cero commits directos a `main`) |
| **Líder / Arquitecto** | Angel Luis Rosario (ALR COMPANY) |
| **Protocolos Activos** | `ALPHA` · `BETA` · `GAMMA` · `DELTA` · `EPSILON` · `ZETA` |
| **Tipo de cambio** | Documentación técnica (Mermaid). **No toca código, contratos ni migraciones.** |

---

## 1. Alcance y Archivos Afectados

### 1.1 Nuevo centro de diagramas (`docs/02-architecture/diagrams/`)
- `README.md` — catálogo, convenciones, estado de implementación y guía de mantenimiento.
- `01_contexto_contenedores_componentes.md` — C4 Nivel 1, 2 y 3 + vista dinámica.
- `02_arquitectura_backend_clean.md` — capas `BETA`, módulos, puertos/adaptadores y extensión multi-juego.
- `03_modelo_dominio_y_datos.md` — clases de dominio (`Identity.Kyc`, `Finance.Ledger`, `Games.Poker`), mapa de contextos y ER (actual + objetivo).
- `04_flujos_secuencia.md` — registro, login, refresh rotation, ticket GameLift, buy-in, liquidación, cash-out, webhooks, premios y antifraude.
- `05_maquinas_estado.md` — mano de póker, premios 24–48 h, KYC, refresh token, sesión de mesa y fases de plataforma.
- `06_despliegue_aws_cicd_seguridad.md` — despliegue AWS/Cloudflare, zonas de confianza, CI/CD, promoción de ambientes y observabilidad.
- `07_cliente_flutter_portal_y_roadmap.md` — arquitectura Flutter, navegación, portal de premios, mapa de contratos, Gantt y dependencias de entregables.
- `08_operaciones_y_disaster_recovery.md` — PITR, reconciliación de escrow, alertas y flujo de incidentes.

### 1.2 Índices actualizados
- `docs/README.md` — nueva entrada para el centro de diagramas.
- `README.md` (raíz) — enlace directo a los diagramas de arquitectura.

### 1.3 Fuera de Alcance
- Cero cambios en `src/`, `tests/`, `migrations/`, `infra/`, `lib/` o `web_portal/`.
- Cero cambios de contratos OpenAPI/WS, esquema SQL o infraestructura.
- No se ejecutan migraciones ni despliegues.

---

## 2. Criterios de Aceptación (`GIVEN / WHEN / THEN`)

1. **Cobertura documental**
   - **GIVEN** un miembro del equipo que necesita entender el sistema
   - **WHEN** abre `docs/02-architecture/diagrams/README.md`
   - **THEN** encuentra en un solo índice los diagramas de contexto, contenedores, componentes, dominio, datos, secuencia, estados, despliegue, CI/CD, cliente, operaciones y roadmap, con enlace y estado de implementación.

2. **Fidelidad al código y a los documentos oficiales**
   - **GIVEN** los diagramas de Sprint 1
   - **WHEN** se comparan con `migrations/001_sprint1_identity_and_ledger.sql`, `WebApi.Gateway`, `Identity.Kyc`, `Finance.Ledger`, `Games.Poker` e `infra/terraform`
   - **THEN** nombres de entidades, tablas, endpoints, estados y módulos coinciden 1:1; los elementos aún no implementados se marcan explícitamente como `OBJETIVO Sprint N`.

3. **Renderizado reproducible**
   - **GIVEN** cualquier archivo `.md` del nuevo centro
   - **WHEN** se abre en GitHub o en un visor compatible con Mermaid 11
   - **THEN** todos los bloques `mermaid` parsean sin errores (validación local con `mermaid.parse`).

4. **Trazabilidad y gobernanza**
   - **GIVEN** el cambio completo
   - **WHEN** se prepara el PR
   - **THEN** se respeta `GAMMA` (sin `TODO/FIXME`), `DELTA` (cero secretos, PII o endpoints sensibles reales) y `EPSILON` (cada documento declara qué muestra, por qué y qué riesgo vigilar).

---

## 3. Riesgos y Guardarraíles

- **PR > 1,000 líneas:** por la regla de tamaño, el set se dividirá en PRs apilados por familia (`C4 + backend`, `dominio + datos`, `flujos + estados`, `despliegue + cliente + operaciones`) antes de fusionar.
- **Deriva documento-código:** cada diagrama incluye un encabezado de estado y fuente; en cada cierre de sprint se actualiza el catálogo.
- **Sobreinterpretación:** los flujos de Sprints 2–6 se dibujan como diseño objetivo, nunca como funcionalidad ya desplegada.
- **Seguridad documental:** no se incluyen tokens, claves, ARNs reales, IPs privadas ni datos personales.
- **TDD:** no aplica (cambio documental sin código ejecutable); la validación es de sintaxis Mermaid y consistencia con las fuentes citadas.
