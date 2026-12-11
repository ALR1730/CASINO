# Centro de Diagramas de Arquitectura — `AlrPokerPlatform`

> **ALR COMPANY** · Documentación viva de la arquitectura, dominio, datos, flujos, estados, despliegue y operación.
> **Herramienta:** [Mermaid](https://mermaid.js.org/) embebido en Markdown (render nativo en GitHub, VS Code y la mayoría de visores).
> **Regla:** el código y la infraestructura son la fuente de verdad; si un diagrama difiere, se corrige el diagrama en el mismo PR.

---

## 1. Leyenda de Estado

| Etiqueta | Significado |
| :--- | :--- |
| **IMPLEMENTADO** | Existe en el código/migración actual del repositorio (Sprint 1). |
| **CONTRATO** | Puerto, DTO o invariante de dominio ya definido; falta adaptador productivo. |
| **OBJETIVO Sprint N** | Diseño acordado en el Plan Maestro; aún no implementado. |
| **FASE 2** | Puerto o dominio preparado pero apagado por `FeatureFlag:RealMoneyEnabled = false`. |

---

## 2. Catálogo de Documentos

| # | Documento | Qué responde |
| :---: | :--- | :--- |
| 01 | [Contexto, contenedores y componentes](./01_contexto_contenedores_componentes.md) | ¿Quién usa el sistema, qué contenedores existen y cómo se componen? |
| 02 | [Arquitectura backend Clean/Onion](./02_arquitectura_backend_clean.md) | ¿Cómo se respeta `BETA`, qué módulos existen y dónde viven los puertos? |
| 03 | [Modelo de dominio y datos](./03_modelo_dominio_y_datos.md) | ¿Qué entidades, invariantes y tablas existen hoy y cuáles son objetivo? |
| 04 | [Flujos de secuencia](./04_flujos_secuencia.md) | ¿Cómo viaja una petición de registro, juego, compra o premio? |
| 05 | [Máquinas de estado](./05_maquinas_estado.md) | ¿Qué transiciones válidas tienen mano, premio, KYC, token y mesa? |
| 06 | [Despliegue AWS, CI/CD y seguridad](./06_despliegue_aws_cicd_seguridad.md) | ¿Dónde corre cada pieza, cómo se despliega y dónde están las fronteras de confianza? |
| 07 | [Cliente Flutter, portal y roadmap](./07_cliente_flutter_portal_y_roadmap.md) | ¿Cómo se organiza la app, el portal de premios y la hoja de ruta de 11 semanas? |
| 08 | [Operaciones y Disaster Recovery](./08_operaciones_y_disaster_recovery.md) | ¿Cómo se restaura PITR, se reconcilia escrow y se responde a un P1? |

---

## 3. Inventario Rápido de Diagramas

| ID | Diagrama | Tipo | Documento | Estado |
| :--- | :--- | :--- | :---: | :--- |
| D-01 | Contexto C4 (actores y sistemas externos) | C4 | 01 | IMPLEMENTADO + objetivo |
| D-02 | Contenedores C4 (Flutter, Cloudflare, AWS, GameLift) | C4 | 01 | IMPLEMENTADO + objetivo |
| D-03 | Componentes de `WebApi.Gateway` y módulos | C4 | 01 | IMPLEMENTADO + objetivo |
| D-04 | Vista dinámica de registro y bienvenida | C4 Dynamic | 01 | IMPLEMENTADO |
| D-05 | Capas Clean/Onion y regla `BETA` | Flowchart | 02 | IMPLEMENTADO |
| D-06 | Mapa de módulos y dependencias | Flowchart | 02 | IMPLEMENTADO + objetivo |
| D-07 | Puertos y adaptadores por módulo | Flowchart | 02 | CONTRATO |
| D-08 | Extensión multi-juego (`Core.Gaming.Contracts`) | Flowchart | 02 | CONTRATO |
| D-09 | Dominio `Identity.Kyc` | Class | 03 | IMPLEMENTADO |
| D-10 | Dominio `Finance.Ledger` | Class | 03 | IMPLEMENTADO |
| D-11 | Dominio `Games.Poker` | Class | 03 | IMPLEMENTADO + objetivo |
| D-12 | Mapa de contextos delimitados | Flowchart | 03 | IMPLEMENTADO + objetivo |
| D-13 | ER actual (migración `001`) | ER | 03 | IMPLEMENTADO |
| D-14 | ER objetivo por sprints | ER | 03 | OBJETIVO |
| D-15 | Registro 18+ + billetera + JWT | Sequence | 04 | IMPLEMENTADO |
| D-16 | Login + emisión de sesión | Sequence | 04 | IMPLEMENTADO |
| D-17 | Refresh rotation y detección de reuso | Sequence | 04 | IMPLEMENTADO |
| D-18 | Ticket GameLift + conexión WebSocket | Sequence | 04 | IMPLEMENTADO + objetivo |
| D-19 | Buy-in atómico a mesa | Sequence | 04 | OBJETIVO Sprint 2 |
| D-20 | Liquidación de mano y outbox | Sequence | 04 | OBJETIVO Sprint 2–3 |
| D-21 | Cash-out y recuperación de escrow | Sequence | 04 | OBJETIVO Sprint 2–3 |
| D-22 | Webhook de compra idempotente | Sequence | 04 | OBJETIVO Sprint 3 |
| D-23 | Reclamo de premio de freeroll 24–48 h | Sequence | 04 | OBJETIVO Sprint 4–5 |
| D-24 | Bloqueo antifraude al sentarse | Sequence | 04 | OBJETIVO Sprint 5 |
| D-25 | Mano de Texas Hold'em | State | 05 | OBJETIVO Sprint 2 |
| D-26 | Premio: `Won` → `Reconciled` | State | 05 | IMPLEMENTADO (dominio) + objetivo |
| D-27 | Estado KYC | State | 05 | IMPLEMENTADO + objetivo |
| D-28 | Familia de refresh tokens | State | 05 | IMPLEMENTADO |
| D-29 | Ciclo de vida de mesa/sesión GameLift | State | 05 | OBJETIVO Sprint 2 |
| D-30 | Fases de plataforma y gatillos Fase 2 | State | 05 | IMPLEMENTADO (flag) |
| D-31 | Despliegue AWS + Cloudflare | Deployment | 06 | IMPLEMENTADO (IaC staging) |
| D-32 | Zonas de confianza Zero-Trust | Flowchart | 06 | IMPLEMENTADO |
| D-33 | Pipeline CI/CD y OIDC | Flowchart | 06 | IMPLEMENTADO |
| D-34 | Promoción de ambientes | Flowchart | 06 | IMPLEMENTADO + objetivo |
| D-35 | Observabilidad y `CorrelationId` | Flowchart | 06 | IMPLEMENTADO + objetivo |
| D-36 | Arquitectura feature-first de Flutter | Flowchart | 07 | IMPLEMENTADO (estructura) |
| D-37 | Navegación de las 4 pantallas + mesa | Flowchart | 07 | OBJETIVO |
| D-38 | Portal de premios y frontera de tiendas | Flowchart | 07 | OBJETIVO Sprint 5 |
| D-39 | Mapa de contratos C# ↔ Dart | Flowchart | 07 | IMPLEMENTADO |
| D-40 | Roadmap Gantt de 6 sprints | Gantt | 07 | PLAN |
| D-41 | Dependencias de entregables verticales | Flowchart | 07 | PLAN |
| D-42 | Capacidades Fase 1 vs Fase 2 | Flowchart | 07 | IMPLEMENTADO (flag) |
| D-43 | Restauración PITR en RDS | Flowchart | 08 | OBJETIVO Sprint 6 |
| D-44 | Reconciliación de escrow | Flowchart | 08 | OBJETIVO Sprint 3 |
| D-45 | Flujo de alerta e incidente P1 | Flowchart | 08 | OBJETIVO Sprint 6 |

---

## 4. Convenciones

1. **Un diagrama = una pregunta.** No mezclar contexto con secuencia ni despliegue con dominio.
2. **Nombres exactos:** módulos, tablas, endpoints y estados se escriben igual que en el código (`PLAY_CHIPS`, `InPlayEscrow`, `Prizes`, `X-Correlation-Id`).
3. **Estado explícito:** todo diagrama declara `Estado:` y `Fuente:` en su encabezado.
4. **Sin secretos:** nunca incluir tokens, claves, ARNs reales, IPs privadas ni datos personales.
5. **Fase 2 apagada:** `REAL_TOKENS` se dibuja punteado y marcado como bloqueado por `RealMoneyEnabled = false`.

---

## 5. Mantenimiento por Sprint

| Momento | Acción |
| :--- | :--- |
| Día 1 de cada sprint | Congelar DTOs/contratos y actualizar D-18, D-19, D-22 y D-39. |
| Mitad de sprint | Verificar D-31 y D-33 contra Terraform y workflows reales. |
| Cierre de sprint | Actualizar estados, ER objetivo y marcar diagramas implementados. |
| Cierre de release | Revisar D-43 a D-45 contra el runbook PITR y el reporte de estrés. |

---

## 6. Validación Local

```bash
# Opcional: validar sintaxis Mermaid en CI o localmente
npx -y @mermaid-js/mermaid-cli -i docs/02-architecture/diagrams/01_contexto_contenedores_componentes.md -o /tmp/diagrama.svg
```

> Si un visor no soporta C4, los diagramas D-01 a D-04 incluyen una vista `flowchart` equivalente en los documentos de flujos y despliegue.
