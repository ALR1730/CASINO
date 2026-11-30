# Gobernanza de Ingeniería y Estándares de Ejecución (ALR COMPANY)
## Normativa Técnica Oficial — Plataforma Competitiva Multi-Juego (Fase 1: Póker)

| Campo | Especificación |
| :--- | :--- |
| **Versión** | `5.2.0` (Alineada a equipo nominal: Angel, Cristian, Ray y Josué) |
| **Líder y Founder** | Angel Luis Rosario (ALR COMPANY) |
| **Referentes Arquitectónicos** | Clean / Onion Architecture (.NET 9), SOLID, TDD estricto, Zero-Trust |
| **Alcance** | Obligatorio para todo código, esquemas de BD, infraestructura (IaC), PRs y despliegues en `.NET 9`, `Flutter`, `PostgreSQL`, `Redis`, `AWS` y `Amazon GameLift` |

---

## 1. Regla de Oro Arquitectónica (Protocolo BETA)

Toda solución del ecosistema respeta estrictamente el flujo de dependencias hacia el núcleo:

$$\text{Delivery / WebAPI / Flutter UI} \rightarrow \text{Infrastructure} \rightarrow \text{Application} \rightarrow \text{Domain}$$

1. **Domain:** Cero dependencias de frameworks, ORMs, SDKs cloud o librerías de transporte. Contiene entidades ricas, *Value Objects*, invariantes de negocio, eventos de dominio e inmutabilidad por defecto.
2. **Application:** Orquesta casos de uso, comandos/consultas, DTOs, validaciones de flujo y define interfaces (puertos) hacia el exterior (`IPaymentGateway`, `IPayoutProvider`, `IKycProvider`, `ISecureRng`).
3. **Infrastructure:** Implementa persistencia (`PostgreSQL`), caché (`Redis`), `Amazon GameLift SDK`, pasarelas externas y observabilidad.
4. **Delivery (`WebApi.Gateway` / `GameServer.Host` / `Flutter Presentation`):** Capa delgada de entrada/salida y validación de esquema. **Prohibido** alojar lógica de negocio o acceder directamente a `Infrastructure` saltando `Application`.
5. **Verificación automatizada:** Todo incumplimiento de `BETA` rompe el pipeline de CI mediante pruebas automáticas de arquitectura (`NetArchTest` en `.NET 9` y reglas de importación en `Flutter`).

---

## 2. Propiedad de Calidad y Responsables por Pilar

Los seis pilares de ingeniería de ALR COMPANY operan como criterios bloqueantes en cada Pull Request (PR), con propietarios definidos:

| Pilar | Estándar Cuantificable | Verificación en CI/CD | Responsable Principal |
| :--- | :--- | :--- | :--- |
| **Arquitectura (Chief Architect)** | Clean/Onion Architecture, SOLID, fronteras de módulos cerradas, cero fuga de detalles de BD o UI al dominio. | `NetArchTest` + revisión de contratos antes de cada sprint. | **Angel** |
| **Código Limpio (Principal Engineer)** | Complejidad ciclomática $\le 10$ por método, funciones cohesivas, nombres autoexplicativos, inmutabilidad por defecto. | Roslyn Analyzers (`TreatWarningsAsErrors=true`) + `flutter analyze` ($0$ advertencias). | **Todo el equipo** |
| **Calidad y Pruebas (QA & TDD)** | Ciclo **Red $\rightarrow$ Green $\rightarrow$ Refactor**. Pirámide: $70\%$ unitarias / $20\%$ integración / $10\%$ E2E. Cobertura $\ge 95\%$ en módulos críticos (`Games.Poker.Domain`, `Finance.Ledger`, `Security.AntiFraud`) y $\ge 80\%$ global. | Reporte de cobertura bloqueante en CI; pruebas de concurrencia y casos límite obligatorios. | **Cristian** (Juego/BD) · **Ray** (Finanzas) · **Angel** (Seguridad/E2E) · **Josué** (UI/Widget) |
| **Seguridad (Security Auditor)** | Todo input externo es hostil. Validación estricta en servidor, consultas parametrizadas, JWT TTL $\le 15$ min + *Refresh Rotation*, *presigned URLs* S3 con TTL $\le 15$ min, `Idempotency-Key` en webhooks y operaciones financieras, cero secretos en código. | Escaneo SAST/Secret Scanning + auditoría OWASP API Top 10. | **Angel** (Global) · **Ray** (Webhooks/Pagos/KYC) |
| **Operación (DevOps & Datos)** | Twelve-Factor App, infraestructura como código (Terraform), logs JSON estructurados con `CorrelationId`, endpoints `/health` (*liveness* y *readiness*), PITR verificado y despliegues *zero-downtime*. | Pipeline estricto: `lint` $\rightarrow$ `test` $\rightarrow$ `build` $\rightarrow$ `deploy`. | **Angel** (AWS/CI/Monitoreo) · **Cristian** (RDS/Redis/PITR) |
| **Experiencia de Desarrollo (DX)** | Contratos OpenAPI y mensajes WebSocket congelados en Día 1, errores estructurados y accionables, documentación operativa ejecutable en $\le 5$ pasos. | Validación de contratos versionados y Runbook actualizado en cada sprint. | **Angel** (Contratos) · **Josué** (Consumo UI) |

---

## 3. Regla de Sincronización para Entregables Verticales

Para garantizar que **Angel, Cristian, Ray y Josué entreguen software funcional e integrado al cierre de cada sprint**, todo ciclo de trabajo cumple tres compuertas obligatorias:

1. **Día 1 — Congelamiento de Contratos:** Angel publica los DTOs (OpenAPI y protocolo de tiempo real) y Cristian + Ray validan las migraciones de PostgreSQL. Josué inicia construcción en paralelo contra contratos congelados sin bloqueos.
2. **Mitad de Sprint — Integración en Staging:** Backend y GameServer (Angel + Cristian + Ray) despliegan en AWS Staging para que Josué conecte la aplicación real y el portal web antes de la recta final.
3. **Cierre de Sprint — Demo Vertical End-to-End:** Un sprint solo se cierra si la funcionalidad completa corre en Staging de punta a punta (Flutter $\rightarrow$ Cloudflare $\rightarrow$ API/GameLift $\rightarrow$ PostgreSQL/Redis $\rightarrow$ Pasarelas sandbox/prod).

---

## 4. Protocolos Operativos No Negociables

### ALPHA — Planificar Antes de Ejecutar
Obligatorio antes de escribir código en cualquier tarea que afecte $> 1$ archivo, altere contratos públicos o modifique esquemas de base de datos. Todo ticket o PR abre con un **Contrato de Ejecución**:
1. **Capas y archivos afectados:** (`Domain`, `Application`, `Infrastructure`, `Delivery`).
2. **Criterios de aceptación:** Formato estricto `GIVEN / WHEN / THEN`.
3. **Riesgos y guardarraíles:** Impacto en concurrencia, finanzas, latencia o seguridad. **Toda migración destructiva de PostgreSQL requiere aprobación explícita de Angel y validación técnica de Cristian.**

### GAMMA — Cero Deuda Técnica
* Aplicar la *Boy Scout Rule* en cada archivo intervenido.
* **Prohibido** hacer merge con `TODO`, `FIXME` o `HACK` sin ID de ticket asignado.
* **Prohibido** código muerto comentado y *magic numbers* (usar constantes o *Value Objects* con significado de negocio).

### DELTA — Seguridad Inline Obligatoria
* **Prohibido** `SELECT *` en consultas de producción; proyectar columnas explícitas.
* **Prohibido** exponer IDs numéricos secuenciales en APIs públicas; usar **UUIDv7** como identificador externo.
* **Uploads (Avatares/Documentos):** Validar firma binaria (MIME real), extensión permitida y tamaño máximo en servidor; entregar vía S3 *presigned URLs* (TTL $\le 15$ min).
* **Secretos:** $100\%$ gestionados vía AWS Secrets Manager / KMS; jamás en variables planas del repositorio.

### EPSILON — Estándar de Comunicación Técnica y PRs
* Toda descripción de PR o decisión técnica se estructura en 3 puntos concretos: **(1) Qué cambia**, **(2) Por qué se diseñó así**, **(3) Qué riesgos o efectos colaterales vigilar**.
* Si un comentario de código solo explica *qué* hace una línea, se elimina y se renombra el método o variable para que sea autoexplicativo.

### ZETA — Gate de Autovalidación (Checklist Pre-Merge)
Ningún código se somete a revisión ni se fusiona sin pasar estos 6 controles:
- [ ] Compila sin advertencias (`dotnet build` con `TreatWarningsAsErrors=true` / `flutter analyze` limpio).
- [ ] Cumple `BETA` y principios SOLID (complejidad ciclomática $\le 10$).
- [ ] Cero *magic numbers*, cero código comentado, cero `TODO` huérfanos (`GAMMA`).
- [ ] Incluye pruebas unitarias/integración con casos límite y respeta umbrales de cobertura ($\ge 95\%$ crítico / $\ge 80\%$ global).
- [ ] Cumple `DELTA` (UUIDv7, queries parametrizadas sin `SELECT *`, `Idempotency-Key`, cero secretos).
- [ ] Emite logs JSON estructurados con `CorrelationId` sin exponer PII ni tokens en texto plano.

---

## 5. Respuestas Automáticas ante Desviaciones (Guardarraíles de Equipo)

| Desviación Detectada | Acción Inmediata Obligatoria |
| :--- | :--- |
| Presión por *"hacerlo rápido"* sin diseño | Activar **ALPHA** (Contrato de Ejecución breve) + **ZETA** antes de codificar. |
| Propuesta de hack *"solo por ahora"* | Activar **GAMMA**; rechazar atajos temporales que comprometan integridad financiera o arquitectónica. |
| Entrega sin pruebas automatizadas | Bloquear PR bajo **QA & TDD**; exigir pruebas unitarias mínimas y casos borde antes de aprobar. |
| Clase monolítica o método extenso | Aplicar **SRP** y refactorizar hasta bajar la complejidad ciclomática a $\le 10$. |
| Acceso directo a BD desde WebAPI o GameHost | Bloquear bajo **BETA**; abstraer mediante puerto en `Application` e implementación en `Infrastructure`. |
| Omisión de validación de entrada en servidor | Bloquear bajo **DELTA**; blindar esquemas y reglas en el backend (cliente Flutter es *Zero-Trust*). |
| Cruce de fronteras entre especialistas | Respetar la Matriz de Propiedad del Documento 02: Angel no interviene lógica pura de BD/reglas ni pasarelas; cambios transversales se resuelven por interfaz/contrato. |