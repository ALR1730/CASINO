# Infraestructura como Código — AWS + Cloudflare (LEGADO / OPCIONAL)

> **No usar en el MVP.** El stack vigente es gratuito (`$0`): **Vercel + Render + Neon + Supabase Storage**, definido en [`ADR-008`](../../docs/02-architecture/adrs/adr_008_stack_gratuito_vercel_render_neon_supabase.md). Este directorio se conserva solo como referencia histórica; no forma parte del camino crítico ni del despliegue actual.

Arquitectura IaC modular para **AlrPokerPlatform** en `AWS` + `Cloudflare`:
- `modules/network/`: VPC, subredes públicas/privadas en 2 AZ, NAT Gateway y Security Groups mínimos.
- `modules/security/`: AWS KMS (rotación automática), Secrets Manager (cero secretos en Git), S3 privado para avatares (`BucketOwnerEnforced` + TLS obligatorio) y rol OIDC para GitHub Actions.
- `modules/data/`: Amazon RDS PostgreSQL 17 privado (`manage_master_user_password = true`, SSL obligatorio, backups + PITR `>= 7` días) y ElastiCache Redis 7 con cifrado en tránsito y reposo.
- `modules/compute/`: ECR inmutable con escaneo al hacer push, ECS Fargate + ALB para `WebApi.Gateway` y Amazon GameLift Managed Containers para `GameServer.Host` (habilitado en PR 3 vía `enable_gamelift_fleet = true`).
- `modules/cloudflare/`: TLS `strict`, WebSockets activos, DNS proxied y WAF personalizado con *geo-fencing*.
- `environments/staging/`: Composición oficial del ambiente **Staging**.

## Ejecución Rápida (<= 5 Pasos)

1. Copiar plantillas locales (no commitear archivos reales):
   ```bash
   cd infra/terraform/environments/staging
   cp backend.hcl.example backend.hcl
   cp terraform.tfvars.example terraform.tfvars
   ```
2. Exportar credenciales temporales AWS (OIDC/SSO) y token Cloudflare sin escribirlos en disco:
   ```bash
   export TF_VAR_cloudflare_api_token="<token-cf-solo-en-sesion>"
   ```
3. Inicializar backend S3 y validar formato/sintaxis:
   ```bash
   terraform fmt -check -recursive ../../
   terraform init -backend-config=backend.hcl
   terraform validate
   ```
4. Previsualizar cambios de Staging:
   ```bash
   terraform plan -out=staging.tfplan
   ```
5. Aplicar infraestructura y poblar los valores iniciales en Secrets Manager (JWT y Stripe) desde consola/CLI segura antes del despliegue de contenedores.
