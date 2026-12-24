# Migraciones PostgreSQL — AlrPokerPlatform (Propiedad: Cristian & Ray)

## Ejecución
- El runner de la aplicación (`PostgresMigrationRunner`) aplica en orden alfabético los archivos `migrations/*.sql` pendientes y los registra en `schema_migrations`.
- En Docker local, el directorio `./migrations` se monta en `/docker-entrypoint-initdb.d` y PostgreSQL aplica `000`, `001` y `002` al crear un volumen nuevo.
- `001` crea el esquema base y las cuentas sistema; `002` hace diferible la FK de rotación de refresh tokens y siembra `DO`, `US` y `MX` con `real_money_enabled = FALSE`.
- Si se reutiliza un volumen creado antes de existir `schema_migrations`, recrear el volumen (`docker compose down -v`) para que las migraciones se registren correctamente.
- Los tests de integración PostgreSQL (`tests/Infrastructure.Integration.Tests`) aplican estas migraciones contra una base de pruebas cuando `ALR_TEST_POSTGRES` contiene la cadena de conexión; sin esa variable no tocan la base y se omiten.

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
