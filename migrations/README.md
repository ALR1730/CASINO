# Migraciones PostgreSQL — AlrPokerPlatform (Propiedad: Cristian & Ray)

## Reglas Operativas (Protocolos `ALPHA` y `DELTA`)
1. **Inmutabilidad del Libro Mayor:** `ledger_transactions` y `ledger_entries` bloquean cualquier `UPDATE` o `DELETE` mediante trigger. Toda corrección contable se ejecuta con asiento inverso trazable.
2. **Prevención de Deadlocks:** Al actualizar `ledger_accounts.cached_balance`, seleccionar siempre en orden ascendente de `id`:
   ```sql
   SELECT id, cached_balance, version
     FROM ledger_accounts
    WHERE id = ANY(@orderedAccountIds)
    ORDER BY id ASC
      FOR UPDATE;
   ```
3. **Prerrequisito de Registro (`country_feature_flags`):** Antes de habilitar altas de usuarios en cualquier ambiente, poblar los países autorizados por *Legal Opinion* con `real_money_enabled = FALSE`.
4. **Prohibido `SELECT *`:** Proyectar siempre columnas explícitas con consultas 100% parametrizadas.
