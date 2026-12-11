output "rds_endpoint" {
  description = "Connection endpoint (host:port) for RDS PostgreSQL 17."
  value       = aws_db_instance.postgres.endpoint
}

output "rds_address" {
  description = "Hostname for RDS PostgreSQL 17."
  value       = aws_db_instance.postgres.address
}

output "rds_port" {
  description = "Port for RDS PostgreSQL 17."
  value       = aws_db_instance.postgres.port
}

output "rds_master_user_secret_arn" {
  description = "Secrets Manager ARN containing the auto-managed RDS master credentials."
  value       = try(aws_db_instance.postgres.master_user_secret[0].secret_arn, null)
}

output "redis_primary_endpoint_address" {
  description = "Primary endpoint hostname for ElastiCache Redis 7."
  value       = aws_elasticache_replication_group.redis.primary_endpoint_address
}

output "redis_port" {
  description = "Port for ElastiCache Redis 7."
  value       = aws_elasticache_replication_group.redis.port
}
