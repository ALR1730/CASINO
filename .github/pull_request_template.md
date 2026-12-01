## 🎯 ALR COMPANY — Pull Request de Ingeniería

> **Organización:** ALR COMPANY — `AlrPokerPlatform`  
> **Líder y Founder:** Angel Luis Rosario  
> **Equipo Nominal:** Angel · Cristian · Ray · Josué  
> **Estándar:** Clean/Onion `BETA` · TDD · Zero-Trust · `ALPHA / DELTA / EPSILON / ZETA`

---

### 📌 1. Descripción del Cambio y Contrato ALPHA
- **Especificación vinculada:** `.alr/specs/<nombre-tarea>/plan.md`
- **Qué cambia / Por qué se diseñó así (EPSILON):**
- **Impacto y Plan de Rollback:**

### 🏷️ 2. Tipo de Cambio
- [ ] 🚀 **Feature (`feat`):** Nueva funcionalidad de negocio.
- [ ] 🐛 **Fix (`fix`):** Corrección de bug o fallo de lógica.
- [ ] ♻️ **Refactor (`refactor`):** Mejora de diseño sin alterar comportamiento.
- [ ] 🛡️ **Security (`sec`):** Endurecimiento de auth, validación o WAF.
- [ ] 🏗️ **Infra / Chore (`infra` / `chore`):** Terraform, CI/CD, gobernanza.
- [ ] 📝 **Docs (`docs`):** Documentación técnica, ADRs o guías.

### 📏 3. Control de Tamaño (Regla de Revisión)
- [ ] **Commits granulares:** Cada commit del PR modifica **≤ 100 líneas** (`additions + deletions`).
- [ ] **PR enfocado:** El diff total del PR no supera **1,000 líneas** (`additions + deletions`).

### 🏛️ 4. Capas del Sistema Afectadas (Protocolo BETA)
- [ ] 🟢 **`Domain`:** Entidades puras, *Value Objects*, invariantes (cero deps externas).
- [ ] 🔵 **`Application`:** Casos de uso, DTOs (`V1Contracts`), puertos e interfaces.
- [ ] 🟡 **`Infrastructure`:** `Npgsql` (PostgreSQL 17), `Redis 7`, `S3`, Pasarelas/KYC.
- [ ] 🟣 **`Delivery`:** `WebApi.Gateway` / `GameServer.Host` (cero lógica de negocio).
- [ ] 🗄️ **`Database / Migrations`:** Scripts SQL versionados (aprobación de Angel + Cristian).
- [ ] 📱 **`Flutter` / `Web Portal`:** `lib/` Zero-Trust o `web_portal/prizes_portal/`.
- [ ] ☁️ **`Infra / CI-CD`:** `infra/terraform/**`, `.github/workflows/**`.

### 🧪 5. Quality Gates & Certificación (Protocolo ZETA)
- [ ] **Build & Lint:** `dotnet format --verify-no-changes` y `dotnet build` con **0 warnings** (`flutter analyze` / `terraform fmt + validate` si aplica).
- [ ] **Tests & Cobertura:** `dotnet test` 100% en verde (`>= 95%` crítico, `>= 80%` global) + `Architecture.Tests` (`BETA`).
- [ ] **Zero Deuda (`GAMMA`) & Zero Mocks en Runtime:** Cero `TODO/FIXME/HACK`, cero *magic numbers*, sin mocks en producción.

### 🛡️ 6. Checklist de Seguridad Inline (Protocolo DELTA)
- [ ] **Validación en Servidor:** Inputs validados en backend (`400 ApiErrorResponse` honesto, sin exponer stacktraces).
- [ ] **Datos & Identificadores:** Queries parametrizadas sin `SELECT *`; **UUIDv7** en APIs públicas; `Idempotency-Key` en pagos/webhooks.
- [ ] **Secretos & Storage:** Cero `.env`/llaves en Git; S3 *Presigned URLs* `<= 15 min` y validación MIME real.
- [ ] **Observabilidad:** Logs JSON estructurados con `CorrelationId` sin exponer PII ni tokens.

### 📸 7. Evidencia de Verificación
<!-- Pega aquí outputs de dotnet test / terraform validate / gh pr checks y métricas de líneas -->

---
*Aprobación requerida del revisor antes del merge a `main`.*
