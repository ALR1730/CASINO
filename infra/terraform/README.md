# Infraestructura como Código — AWS + Cloudflare (Propiedad: Angel)

Directorio base para módulos de **Terraform** del Sprint 1:
- `network/`: VPC, subredes privadas/públicas, Security Groups.
- `data/`: Amazon RDS PostgreSQL (Multi-AZ + PITR) y Amazon ElastiCache Redis.
- `compute/`: Amazon ECS Fargate (`WebApi.Gateway`) y Amazon GameLift Managed Containers (`GameServer.Host`).
- `security/`: AWS KMS, Secrets Manager, S3 (buckets privados para avatares con Presigned URLs <= 15 min) y Cloudflare WAF / Geo-Fencing.
