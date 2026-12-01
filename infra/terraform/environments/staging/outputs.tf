output "vpc_id" {
  description = "Staging VPC ID."
  value       = module.network.vpc_id
}

output "alb_dns_name" {
  description = "Public ALB DNS name for WebApi.Gateway."
  value       = module.compute.alb_dns_name
}

output "api_fqdn" {
  description = "Cloudflare HTTPS FQDN for WebApi.Gateway (when Cloudflare is enabled)."
  value       = module.cloudflare.api_fqdn
}

output "rds_endpoint" {
  description = "Private RDS PostgreSQL 17 endpoint."
  value       = module.data.rds_endpoint
}

output "rds_master_user_secret_arn" {
  description = "Secrets Manager ARN for auto-managed RDS master credentials."
  value       = module.data.rds_master_user_secret_arn
}

output "redis_primary_endpoint" {
  description = "Private ElastiCache Redis 7 primary endpoint."
  value       = module.data.redis_primary_endpoint_address
}

output "avatars_bucket_name" {
  description = "Private S3 bucket for user avatars."
  value       = module.security.avatars_bucket_name
}

output "kms_key_arn" {
  description = "Platform KMS CMK ARN."
  value       = module.security.kms_key_arn
}

output "webapi_ecr_repository_url" {
  description = "ECR repository URL for WebApi.Gateway."
  value       = module.compute.webapi_ecr_repository_url
}

output "gameserver_ecr_repository_url" {
  description = "ECR repository URL for GameServer.Host."
  value       = module.compute.gameserver_ecr_repository_url
}

output "gamelift_fleet_id" {
  description = "Amazon GameLift Container Fleet ID (when enabled)."
  value       = module.compute.gamelift_fleet_id
}

output "github_deploy_role_arn" {
  description = "IAM role ARN for GitHub Actions OIDC deployments."
  value       = module.security.github_deploy_role_arn
}
