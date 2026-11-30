# Organización Estándar por Sprint (`sprint-01` a `sprint-06`)

Cada carpeta `sprint-XX/` sigue exactamente la misma estructura de **3 documentos** para mantener trazabilidad total sin desorden durante las 11 semanas:

```plaintext
docs/04-sprints/sprint-XX/
├── 01_contrato_ejecucion_dia_1_alpha.md       # Contratos DTO, migraciones SQL y alcance congelado en Día 1
├── 02_manual_ejecucion_nominal_sprint_XX.md   # Tareas exactas, ramas, fronteras y horas límite (Angel, Cristian, Ray, Josué)
└── 03_acta_cierre_y_metricas_sprint_XX.md     # Evidencia de Demo E2E en Staging, cobertura TDD, p95 y pendientes
```

## Estado de Sprints (Horizonte: 11 Semanas)

| Carpeta | Ventana | Estado | Objetivo Principal |
| :--- | :--- | :---: | :--- |
| [sprint-01/](./sprint-01/) | Semana 1 (1 sem) | **En Curso** | Esqueleto vivo E2E, AWS/Cloudflare, Auth 18+, Billetera `10k PLAY_CHIPS` y Spike GameLift. |
| `sprint-02/` | Semanas 2–3 (2 sem) | Pendiente | Mesa jugable Texas Hold'em (2–9 jugadores), `PotManager` (*side-pots*), Buy-In/Cash-Out atómico y reconexión. |
| `sprint-03/` | Semanas 4–5 (2 sem) | Pendiente | Monetización Carril A (Stripe + Apple IAP + Google Play), VIP, `hand_histories` y reconciliación ante caídas. |
| `sprint-04/` | Semanas 6–7 (2 sem) | Pendiente | Lobby en vivo, Arena, Sit & Go, Salas Privadas y motor de *Freerolls* promocionales (Carril B + SMS/OTP). |
| `sprint-05/` | Semanas 8–9 (2 sem) | Pendiente | Perfil social, rankings Redis, `Security.AntiFraud` en vivo, portal `prizes.tudominio.com`, KYC y pagos 24–48 h. |
| `sprint-06/` | Semanas 10–11 (2 sem) | Pendiente | Hardening WAF, estrés con 3,000 bots, simulacro DR (PITR) y Release Candidate Fase 1 ($\ge 90\%$). |
