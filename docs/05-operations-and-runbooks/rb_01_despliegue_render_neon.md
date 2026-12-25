# Runbook: Despliegue gratuito Render + Neon

> Propiedad: Angel Luis Rosario (ALR COMPANY). Stack vigente: `ADR-008`.
> Objetivo: publicar `WebApi.Gateway` y `GameServer.Host` en Render conectados a PostgreSQL 17 en Neon con coste `$0`.

## 1. Crear el proyecto PostgreSQL en Neon

Crear un proyecto gratuito en Neon con PostgreSQL `17`, región `AWS us-east-1` (N. Virginia, alineada con Render `virginia`) y base `alr_poker`.

Verificación: el panel de Neon muestra la rama principal `main` activa y la base `alr_poker` accesible.

**Estado:** proyecto `alr-poker` (`summer-sun-70346226`) creado en PostgreSQL 17, `aws-us-east-1`, base `alr_poker` y rol `alr_poker_owner`; migraciones `000`–`002` aplicadas contra el endpoint *pooled* y `/health/ready` verificado.

## 2. Preparar la cadena pooled para Npgsql

Copiar la conexión **pooled** de Neon (host terminado en `-pooler`) y convertirla a formato `Npgsql`; no pegar la URI `postgresql://` directamente:

```text
Host=<host>-pooler.<region>.aws.neon.tech;Port=5432;Database=alr_poker;Username=<usuario>;Password=<password>;SSL Mode=VerifyFull;Channel Binding=Require;No Reset On Close=true;Max Auto Prepare=0
```

El runner `PostgresMigrationRunner` aplica `000`, `001` y `002` al arrancar el Gateway dentro de una transacción con `pg_advisory_xact_lock`, compatible con el pooler de transacciones.

Verificación: la cadena usa TLS (`VerifyFull` + `Channel Binding=Require`) y `No Reset On Close=true`; no se guarda en el repositorio.

## 3. Crear los servicios con Render Blueprint

En Render: **New → Blueprint**, conectar el repositorio `ALR1730/CASINO`, rama `main` y archivo `render.yaml`. Al sincronizar, completar el único secreto solicitado, `ConnectionStrings__Postgres`, con la cadena del paso 2.

Render crea automáticamente dos servicios gratuitos (`alr-poker-gateway` con `src/WebApi.Gateway/Dockerfile` y `alr-poker-gameserver` con `src/GameServer.Host/Dockerfile`), ambos con health check `/health/ready`, `ASPNETCORE_URLS=http://+:10000` y auto-deploy al pasar CI. El grupo `alr-poker-backend-secrets` genera y comparte `Jwt__SigningKey` y `GameLift__TicketSigningKey`; nunca se versionan.

Verificación: ambos servicios quedan en estado `Live`; si el primer arranque tarda, esperar el *cold start* del plan free.

**Estado:** Blueprint `alr-poker` (`exs-dcn5pe2vcj2c73clh7h0`) creado y aplicado con el repositorio público `ALR1730/CASINO`; `alr-poker-gateway-4dnj` (`https://alr-poker-gateway-4dnj.onrender.com`) y `alr-poker-gameserver-4dnj` (`https://alr-poker-gameserver-4dnj.onrender.com`) están `Live`, con `ConnectionStrings__Postgres` cargado y `/health/live` y `/health/ready` en `200 Healthy`.

## 4. Verificar el despliegue extremo a extremo

Si la URL pública de `alr-poker-gameserver` no es `wss://alr-poker-gameserver.onrender.com/ws/game` (por ejemplo, Render añade un sufijo), actualizar `GameLift__WebSocketEndpoint` en `alr-poker-gateway` con la URL real y redeployar.

```powershell
$gateway = "https://alr-poker-gateway-4dnj.onrender.com"
Invoke-RestMethod "$gateway/health/live"
Invoke-RestMethod "$gateway/health/ready"

$email = "deploy-$(Get-Random)@alrcompany.do"
$session = Invoke-RestMethod -Method Post -Uri "$gateway/api/v1/auth/register" -ContentType "application/json" -Body (@{
  email       = $email
  password    = "Sup3r#Pass!"
  displayName = "Deploy Check"
  birthDate   = "1992-06-15"
  countryCode = "DO"
} | ConvertTo-Json)
Invoke-RestMethod "$gateway/api/v1/wallet/balances" -Headers @{ Authorization = "Bearer $($session.accessToken)" }
```

Verificación: `/health/ready` responde `Healthy`; el registro devuelve sesión; la billetera devuelve `playChipsAvailable = 10000` y `realTokensEnabled = false`.

**Estado:** verificado el 2026-12-25 contra Render + Neon: `register`, `login`, `wallet/balances` y `wallet/transactions` correctos; el ticket de `gamelift/sessions` devuelve `wss://alr-poker-gameserver-4dnj.onrender.com/ws/game` y el WebSocket respondió `SpikePongEvent` con el `sequenceNumber` enviado.

## 5. Vincular Vercel cuando exista el cliente web

El `Flutter Web` y `web_portal/prizes_portal` aún no contienen una app construible; no se crea un proyecto Vercel vacío. Cuando exista el build estático, vincular `ALR1730/CASINO` en Vercel y configurar la URL pública del Gateway de Render.

Verificación: el despliegue de Vercel sirve el cliente y apunta al Gateway; hasta entonces, Vercel queda pendiente y no bloquea el backend.

## Riesgos a vigilar

- El plan free de Render suspende servicios inactivos: aceptar *cold start* en demo o mantener activo para partidas reales.
- Una sola instancia por servicio en el MVP; no escalar sin estado compartido (Redis/Upstash) y sin revisar locks/sesiones.
- No usar `ConnectionStrings__Postgres` sin TLS ni commitear la password de Neon; rotar credenciales si se exponen.
- `GameServer.Host` es aún el spike WebSocket/echo del Sprint 1; su despliegue valida transporte, no una mesa de póker completa.
