## Contrato de Ejecución (Protocolo ALPHA)
- **Especificación vinculada:** `.alr/specs/<nombre-tarea>/plan.md`
- **Capas afectadas:** `Domain` / `Application` / `Infrastructure` / `Delivery` / `Database` / `Flutter`

---

## Resumen Técnico (Protocolo EPSILON)
1. **Qué cambia:**
   -
2. **Por qué se diseñó así:**
   -
3. **Qué riesgos o efectos colaterales vigilar (Impacto en Producción & Plan de Rollback):**
   - **Impacto:**
   - **Rollback:**

---

## Gate de Autovalidación Pre-Merge (Protocolo ZETA)
- [ ] Compila sin advertencias (`dotnet build` con `TreatWarningsAsErrors=true` / `dotnet format --verify-no-changes` limpio).
- [ ] Cumple `BETA` (`NetArchTest` en verde) y principios SOLID (complejidad ciclomática <= 10).
- [ ] Cero *magic numbers*, cero código comentado, cero `TODO/FIXME/HACK` huérfanos (`GAMMA`).
- [ ] Incluye pruebas unitarias/integración con casos límite y respeta cobertura (>= 95% crítico / >= 80% global).
- [ ] Cumple `DELTA` (UUIDv7, queries parametrizadas sin `SELECT *`, `Idempotency-Key`, cero secretos en código).
- [ ] Emite logs JSON estructurados con `CorrelationId` sin exponer PII ni tokens en texto plano.
