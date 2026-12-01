output "vpc_id" {
  description = "ID of the provisioned VPC."
  value       = aws_vpc.this.id
}

output "public_subnet_ids" {
  description = "IDs of the public subnets."
  value       = aws_subnet.public[*].id
}

output "private_subnet_ids" {
  description = "IDs of the private subnets."
  value       = aws_subnet.private[*].id
}

output "alb_security_group_id" {
  description = "Security group ID for the ALB."
  value       = aws_security_group.alb.id
}

output "ecs_api_security_group_id" {
  description = "Security group ID for WebApi.Gateway ECS tasks."
  value       = aws_security_group.ecs_api.id
}

output "gamelift_security_group_id" {
  description = "Security group ID for GameServer.Host containers."
  value       = aws_security_group.gamelift.id
}

output "rds_security_group_id" {
  description = "Security group ID for RDS PostgreSQL 17."
  value       = aws_security_group.rds.id
}

output "redis_security_group_id" {
  description = "Security group ID for ElastiCache Redis 7."
  value       = aws_security_group.redis.id
}
