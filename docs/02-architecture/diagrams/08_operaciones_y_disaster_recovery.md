# 08 — Operaciones y Disaster Recovery

> **Estado:** D-43 a D-45 son **OBJETIVO** de Sprint 6 (hardening/DR). Los runbooks deben vivir en `docs/05-operations-and-runbooks/` y ejecutarse en ≤ 5 pasos.
> **Fuente:** Plan Maestro Sprint 6, `docs/05-operations-and-runbooks/README.md`, `infra/terraform/modules/data/rds.tf`.

---

## D-43 — Restauración PITR en RDS PostgreSQL (Sprint 6)

**Pregunta:** ¿Cómo se recupera la base sin perder asientos confirmados?

```mermaid
flowchart TB
  A["Detección: corrupción, borrado o descuadre contable"] --> B["1. Contener<br/>declarar P1 y congelar escrituras"]
  B --> C["2. Elegir punto<br/>timestamp inmediatamente anterior al daño"]
  C --> D["3. Restaurar<br/>RDS PostgreSQL PITR a instancia nueva"]
  D --> E["4. Validar<br/>triggers, conteos y Σ Débitos = Σ Créditos"]
  E --> F{"¿Integridad OK?"}
  F -->|No| C
  F -->|Sí| G["5. Repuntar<br/>Secrets/endpoint + smoke tests"]
  G --> H["Reabrir tráfico<br/>y postmortem con RTO/RPO reales"]

  Note["RPO objetivo: 0 asientos confirmados.<br/>RTO objetivo: definido en el runbook y medido en el simulacro."]
  Note:::note
  H --- Note

  classDef note fill:#fef3c7,stroke:#d97706,color:#000
```

**Regla:** nunca se restaura “encima” de la instancia productiva. Se restaura a una instancia nueva, se valida la invariante contable y solo entonces se repunta el secreto/endpoint. El simulacro se ejecuta en Staging antes del Release Candidate.

---

## D-44 — Reconciliación de escrow tras caída de GameLift (Sprint 3)

**Pregunta:** ¿Cómo vuelven las fichas a `Available` sin inventar saldo?

```mermaid
flowchart TB
  A["GameLift / contenedor termina abruptamente"] --> B["Job detecta sesión huérfana<br/>InPlayEscrow > 0 sin mesa activa"]
  B --> C["Lee último checkpoint confirmado<br/>en hand_histories"]
  C --> D["Calcula escrow esperado por jugador<br/>según deltas de la última mano"]
  D --> E{"¿Escrow real = esperado?"}
  E -->|Sí| F["Marca sesión reconciliada<br/>sin asiento nuevo"]
  E -->|No| G["Crea LedgerTransaction(EscrowRecovery)<br/>Idempotency-Key: escrow-recovery:{sessionId}"]
  G --> H["DEBIT InPlayEscrow / CREDIT Available<br/>COMMIT con bloqueo FOR UPDATE"]
  H --> I{"¿Diferencia residual?"}
  I -->|Sí| J["Alerta P1 + auditoría antifraude<br/>congela nuevas mesas del torneo"]
  I -->|No| F
  F --> K["Registra evidencia y cierra incidente"]

  classDef danger fill:#f8d7da,stroke:#dc3545,color:#000
  class J danger
```

**Riesgo a vigilar:** si el checkpoint es anterior a la última mano, se reconcilia al último estado confirmado, se documenta la diferencia y se audita. Nunca se “ajusta” un saldo sin asiento.

---

## D-45 — Flujo de alerta e incidente P1

**Pregunta:** ¿Qué ocurre cuando se rompe una invariante crítica?

```mermaid
flowchart LR
  Metrics["CloudWatch / OTel<br/>métricas y logs"] --> Alarm{"¿Alerta P1?"}
  Alarm -->|No| Ticket["SOP normal<br/>ticket + revisión"]
  Alarm -->|Sí| Page["Pager on-call<br/>Angel / Ray según dominio"]
  Page --> Triage["Triaje ≤ 5 min<br/>¿financiero, juego, datos o seguridad?"]
  Triage --> Runbook["Runbook ≤ 5 pasos<br/>contención + mitigación"]
  Runbook --> Verify{"¿Invariantes verdes?"}
  Verify -->|No| Escalate["Escalar a incidente mayor<br/>congelar operaciones afectadas"]
  Escalate --> Runbook
  Verify -->|Sí| Comms["Comunicación + postmortem<br/>acción correctiva con ticket"]
  Comms --> Close["Cierre y lecciones aprendidas"]

  subgraph P1["Ejemplos de P1"]
    L["Σ Débitos ≠ Σ Créditos"]
    M["MarketingPrizePool sobre tope"]
    R["RDS / Redis no disponible"]
    G["GameLift sin capacidad"]
    K["KYC / payout atascado > 48 h"]
  end

  P1 -.-> Alarm

  classDef p1 fill:#f8d7da,stroke:#dc3545,color:#000
  classDef ok fill:#dcfce7,stroke:#16a34a,color:#000
  class L,M,R,G,K p1
  class Close ok
```

**Regla `ZETA`/`DELTA`:**
- Un descuadre contable o un tope de premios superado es **P1 inmediato**, no un ticket para el lunes.
- El on-call no “arregla” datos a mano: ejecuta un asiento de recuperación idempotente o restaura PITR.
- Todo incidente P1 deja evidencia, `CorrelationId`, línea de tiempo y acción correctiva con ticket.

---

## Enlaces

- [05 — Máquinas de estado](./05_maquinas_estado.md)
- [06 — Despliegue AWS, CI/CD y seguridad](./06_despliegue_aws_cicd_seguridad.md)
- [04 — Flujos de secuencia](./04_flujos_secuencia.md)
