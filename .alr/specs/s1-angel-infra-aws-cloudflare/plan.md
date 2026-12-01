# Contrato de Ejecución ALPHA — Sprint 1 / PR 1: Infraestructura AWS Staging + Cloudflare + CI/CD

| Campo | Valor |
| :--- | :--- |
| **ID Especificación** | `s1-angel-infra-aws-cloudflare` |
| **Rama Git** | `feat/s1-angel-infra-aws-cloudflare` (PR hacia `main`) |
| **Líder / Propietario** | Angel Luis Rosario (ALR COMPANY) |
| **Protocolos Activos** | `ALPHA` · `DELTA` · `EPSILON` · `ZETA` |

---

## 1. Capas y Archivos Afectados

- **Especificación (`ALPHA`):**
  - `.alr/specs/s1-angel-infra-aws-cloudflare/plan.md`
- **Infraestructura como Código (`infra/terraform/`):**
  - `infra/terraform/README.md`
  - `infra/terraform/modules/network/` (`variables.tf`, `main.tf`, `outputs.tf`)
  - `infra/terraform/modules/security/` (`variables.tf`, `main.tf`, `outputs.tf`)
  - `infra/terraform/modules/data/` (`variables.tf`, `main.tf`, `outputs.tf`)
  - `infra/terraform/modules/compute/` (`versions.tf`, `variables.tf`, `main.tf`, `outputs.tf`)
  - `infra/terraform/modules/cloudflare/` (`versions.tf`, `variables.tf`, `main.tf`, `outputs.tf`)
  - `infra/terraform/environments/staging/` (`versions.tf`, `providers.tf`, `backend.tf`, `backend.hcl.example`, `variables.tf`, `terraform.tfvars.example`, `main.tf`, `outputs.tf`)
- **CI/CD (`.github/workflows/`):**
  - `.github/workflows/infra-terraform.yml`
  - `.github/workflows/deploy-staging.yml`

*(Frontera anti-colisión: cero modificaciones a `.cs`, `.csproj`, `migrations/**`, `lib/**` ni `.github/workflows/ci.yml`.)*

---

## 2. Criterios de Aceptación (`GIVEN / WHEN / THEN`)

- **GIVEN** los módulos Terraform bajo `infra/terraform/**`
  **WHEN** GitHub Actions ejecuta `terraform fmt -check -recursive -diff infra/terraform` y `terraform -chdir=infra/terraform/environments/staging validate`
  **THEN** ambos checks terminan en verde sin errores de formato ni esquema.

- **GIVEN** el módulo `data` en subredes privadas (`publicly_accessible = false`)
  **WHEN** se provisionan Amazon RDS PostgreSQL 17 y Amazon ElastiCache Redis 7
  **THEN** RDS usa `manage_master_user_password = true`, cifrado KMS, `rds.force_ssl = "1"` y `backup_retention_period >= 7` (PITR activo); Redis habilita cifrado en tránsito y reposo con KMS.

- **GIVEN** el módulo `security`
  **WHEN** se crean el bucket S3 de avatares, la llave KMS y los secretos en Secrets Manager
  **THEN** S3 bloquea todo acceso público (`BucketOwnerEnforced` + `PublicAccessBlock` + denegación de HTTP sin TLS), KMS tiene rotación automática activa y no existe ningún secreto en texto plano en código o variables.

- **GIVEN** el módulo `cloudflare` habilitado (`enable_cloudflare = true`)
  **WHEN** se aplica la configuración de zona y ruleset WAF
  **THEN** SSL opera en modo `strict`, `websockets = "on"`, TLS mínimo `1.2`, y la regla `http_request_firewall_custom` bloquea países restringidos por GeoIP y aplica `managed_challenge` a tráfico sospechoso hacia `/api/v1/auth/`.

- **GIVEN** el módulo `compute` y los workflows OIDC (`.github/workflows/infra-terraform.yml` y `.github/workflows/deploy-staging.yml`)
  **WHEN** se ejecuta el despliegue hacia AWS Staging
  **THEN** la autenticación contra AWS usa OIDC (`id-token: write`, cero credenciales estáticas), ECR almacena imágenes inmutables escaneadas al hacer push, ECS Fargate protege `WebApi.Gateway` tras ALB y Amazon GameLift Managed Containers queda listo para habilitar la flota en el PR 3 (`enable_gamelift_fleet`).

---

## 3. Riesgos y Guardarraíles (`DELTA`)

- **Cero secretos en Git:** Jamás commitear `.env`, `terraform.tfvars` reales, tokens de Cloudflare ni llaves AWS. Solo `.example` con valores vacíos o marcadores no sensibles.
- **Compuerta de GameLift y ECS antes de imágenes Docker:** `enable_gamelift_fleet = false` y `api_desired_count = 0` por defecto en Staging hasta que el PR 3 (`feat/s1-angel-gamelift-spike`) construya y suba las imágenes de `WebApi.Gateway` y `GameServer.Host` a ECR.
- **Estado remoto S3 sin secretos en código:** `backend.tf` declara `backend "s3" {}` y recibe bucket/clave/región vía `backend.hcl` local o variables/inputs de CI.
