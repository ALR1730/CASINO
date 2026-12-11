# Contrato de Ejecución ALPHA — Sprint 1 / PR 2: Identity JWT API (Auth 18+)

| Campo | Valor |
| :--- | :--- |
| **ID Especificación** | `s1-angel-identity-jwt-api` |
| **Serie de Ramas (Stacked PRs `<= 1,000` lín.)** | `feat/s1-angel-identity-application` → `feat/s1-angel-identity-app-tests` → `feat/s1-angel-identity-gateway-api` |
| **Líder / Propietario** | Angel Luis Rosario (ALR COMPANY) |
| **Protocolos Activos** | `ALPHA` · `BETA` · `DELTA` · `EPSILON` · `ZETA` · `QA & TDD` |

---

## 1. Capas y Archivos Afectados

> Frontera anti-colisión: solo `src/Modules/Identity.Kyc/Identity.Kyc.Application/**`, `src/WebApi.Gateway/**`, `tests/Identity.Kyc.Application.Tests/**` y `tests/WebApi.Gateway.Tests/**`.

- **PR 1 (`feat/s1-angel-identity-application`):** `IdentityPorts.cs` (incluye `UpdateAsync` y `RevokeFamilyAsync`), `AuthContracts.cs`, `AuthSessionFactory.cs`, `RegisterUserHandler.cs`, `LoginUserHandler.cs`, `RefreshSessionHandler.cs` y fachada `AuthService.cs`.
- **PR 2 (`feat/s1-angel-identity-app-tests`):** Suite TDD en `tests/Identity.Kyc.Application.Tests/**` (registro 18+, rollback ante fallo de billetera, login sin enumeración, rotación con persistencia `UpdateAsync` y revocación familiar ante reuso).
- **PR 3 (`feat/s1-angel-identity-gateway-api`):** `Argon2PasswordHasher`, `Sha256RefreshTokenProtector`, `JwtAccessTokenIssuer` (`ContractConstants.AccessTokenLifetimeMinutes`), adaptadores `InMemory` (solo `Development`, default *fail-closed* `Postgres`), `AuthEndpoints`, `appsettings.Development.json` sin secretos y `tests/WebApi.Gateway.Tests/**`.

---

## 2. Criterios de Aceptación (`GIVEN / WHEN / THEN`)

1. **GIVEN** `RegisterUserCommand` con usuario `< 18` años **WHEN** se ejecuta `RegisterAsync` **THEN** retorna `400 UNDERAGE_NOT_ALLOWED` antes de ejecutar `Argon2id` o tocar BD/billetera.
2. **GIVEN** usuario adulto válido `>= 18` con país habilitado **WHEN** se ejecuta `RegisterAsync` **THEN** persiste `User` (`UUIDv7`), invoca `IWelcomeWalletProvisioner.ProvisionAsync("welcome-bonus:{userId}")` y persiste `RefreshToken` (hash SHA-256) atómicamente en `IIdentityUnitOfWork`, devolviendo JWT (`<= 15 min`).
3. **GIVEN** contraseña incorrecta, usuario inexistente o cuenta inactiva **WHEN** se ejecuta `LoginAsync` **THEN** retorna `401 INVALID_CREDENTIALS` con mensaje idéntico sin filtrar existencia de cuenta.
4. **GIVEN** un `RefreshToken` activo **WHEN** se ejecuta `RefreshAsync` **THEN** rota el token, persiste la revocación del anterior (`UpdateAsync`) y el nuevo (`AddAsync`) en la misma `token_family_id` dentro de `IIdentityUnitOfWork`.
5. **GIVEN** un `RefreshToken` ya revocado **WHEN** se reutiliza en `RefreshAsync` **THEN** revoca toda la familia (`RevokeFamilyAsync`) y responde `401 REFRESH_TOKEN_REUSE_DETECTED`.
6. **GIVEN** `WebApi.Gateway` fuera de `Development` sin adaptadores `Postgres` **WHEN** intenta arrancar **THEN** falla rápido (*fail-closed*), sin persistencia falsa y sin claves JWT hardcodeadas en configuración.
