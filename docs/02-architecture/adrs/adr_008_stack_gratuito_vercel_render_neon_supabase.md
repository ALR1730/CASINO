# ADR-008: Stack Gratuito — Vercel + Render + Neon + Supabase Storage

| Campo | Definición |
| :--- | :--- |
| **Estado** | Aceptado — Sustituye a `ADR-001` en infraestructura y ajusta el hosting de `ADR-007` |
| **Fecha** | `2026-12-22` |
| **Autor** | Angel Luis Rosario (ALR COMPANY) |
| **ADRs Relacionados** | `ADR-001` (superseded), `ADR-002` (vigente), `ADR-003` (vigente), `ADR-004` (vigente), `ADR-005` (vigente), `ADR-006` (vigente), `ADR-007` (transporte vigente, hosting ajustado) |

---

## 1. Contexto y Decisión (Qué cambia)

El proyecto entra en una etapa de desarrollo en solitario con presupuesto `$0`. Se retiran del MVP todos los servicios de pago de AWS y se reemplazan por capas gratuitas ya dominadas por el autor:

| Necesidad | Stack anterior (pago) | Stack nuevo (gratuito) |
| :--- | :--- | :--- |
| Frontend Flutter Web y portal de premios | Cloudflare + S3/CloudFront | **Vercel** (Hobby, deploy estático/Next.js) |
| `WebApi.Gateway` (`.NET 9`) | ECS Fargate + ALB | **Render** Web Service (Docker, HTTPS) |
| `GameServer.Host` (WebSocket `.NET 9`) | Amazon GameLift | **Render** Web Service (Docker, WebSockets) |
| PostgreSQL 17 | Amazon RDS Multi-AZ + PITR | **Neon** (Postgres serverless gratuito, pooler incluido) |
| Redis 7 (presencia/lobby/rankings) | Amazon ElastiCache | **Omitido en el MVP**: estado en memoria y consultas a Neon |
| Avatares | Amazon S3 + KMS | **Supabase Storage** (capa gratuita, buckets privados) |
| Secretos | AWS Secrets Manager + KMS | Variables de entorno en **Render / Vercel / GitHub Actions Secrets** |
| CI/CD | GitHub Actions + OIDC AWS | **GitHub Actions** gratuito + auto-deploy de Render y Vercel |
| Observabilidad | CloudWatch + OpenTelemetry | Logs de Render/Vercel + `/health/live` y `/health/ready` + JSON estructurado |
| Pagos sandbox | Stripe Sandbox | **Stripe Sandbox** (sin cambios) |

**Decisiones derivadas:**

1. Se mantiene todo el código `.NET 9` y la arquitectura modular (`ADR-002` a `ADR-006`). No se reescribe el backend.
2. `GameServer.Host` conserva el protocolo WebSocket nativo de `ADR-007`; solo cambia el hosting: contenedor gestionado en Render en lugar de GameLift.
3. `infra/terraform/` se conserva como referencia histórica/opcional y **no forma parte del camino crítico** del MVP.
4. El entorno local sigue usando `docker-compose.dev.yml` (PostgreSQL 17 y Redis locales) o una rama de Neon; Redis local es opcional.

---

## 2. Justificación Técnica (Por qué se diseñó así)

- **Coste cero real:** Vercel Hobby, Render free, Neon free, Supabase free y GitHub Actions free cubren de sobra un MVP en solitario y una demo de staging sin tarjeta ni facturación AWS.
- **Vercel no ejecuta `.NET 9` persistente ni WebSockets:** por eso el frontend/portal van a Vercel y el backend `.NET` (API + WebSocket) va a Render, que sí ejecuta contenedores Docker con conexiones WebSocket.
- **Neon es PostgreSQL 17 estándar:** mantiene intactas las migraciones `001`/`002`, triggers de inmutabilidad y el libro mayor; se usa la cadena de conexión con *pooler* y `Npgsql` con pooling. No hay cambios de SQL.
- **Sin Redis en el MVP:** la presencia y el lobby pueden vivir en memoria del proceso mientras exista una sola instancia de Render. Si más adelante hace falta escalar o rankings persistentes, se evalúa Upstash Redis (capa gratuita) sin tocar el dominio.
- **Supabase Storage:** reemplaza S3 para avatares con buckets privados y URLs firmadas, suficiente para el perfil social del MVP.
- **Portabilidad:** el backend sigue siendo una imagen Docker `.NET 9` y la base sigue siendo PostgreSQL. Si un límite gratuito se vuelve bloqueante, se cambia solo el proveedor de hosting sin tocar dominio ni contratos.

---

## 3. Consecuencias, Límites y Riesgos Operativos

- **Arranque en frío de Render:** el servicio free se suspende por inactividad (arranque típico de decenas de segundos). Aceptable para demo/MVP; una partida en tiempo real con jugadores reales requerirá mantenerlo activo o migrar el `GameServer.Host` a un host sin suspensión.
- **Instancia única:** sin Redis ni sesiones compartidas, el MVP asume **una sola instancia** de `GameServer.Host` y `WebApi.Gateway`; no escalar horizontalmente hasta introducir estado compartido.
- **Límites de Neon:** almacenamiento, horas de cómputo y conexiones limitados según plan gratuito vigente. Usar siempre el endpoint *pooled*, cerrar conexiones y evitar consultas N+1. No hay PITR Multi-AZ; las ramas/backups de Neon cubren la recuperación básica.
- **Límites de Vercel/Supabase:** cuota de ancho de banda/builds y tamaño de archivos; validar MIME y tamaño en servidor antes de subir avatares.
- **Sin KMS/Secrets Manager:** los secretos viven en variables de entorno de Render/Vercel y GitHub Secrets; el `.env` local nunca se versiona. Rotar `JWT` y `STRIPE_WEBHOOK_SECRET` ante cualquier exposición.
- **Cortafuegos legal y contabilidad intactos:** el reemplazo es de infraestructura; siguen vigentes `PLAY_CHIPS` vs `PROMO_PRIZE_USD` vs `REAL_TOKENS` apagado, inmutabilidad del ledger e idempotencia.
- **Terraform legado:** los archivos AWS permanecen solo como referencia documental; no se ejecutan en el MVP y no deben confundirse con la arquitectura vigente.
