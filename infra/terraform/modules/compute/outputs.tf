output "alb_dns_name" {
  description = "Public DNS name of the WebApi.Gateway ALB."
  value       = aws_lb.webapi.dns_name
}

output "alb_zone_id" {
  description = "Hosted zone ID of the WebApi.Gateway ALB."
  value       = aws_lb.webapi.zone_id
}

output "ecs_cluster_name" {
  description = "Name of the ECS Fargate cluster."
  value       = aws_ecs_cluster.this.name
}

output "ecs_service_name" {
  description = "Name of the WebApi.Gateway ECS service."
  value       = aws_ecs_service.webapi.name
}

output "webapi_ecr_repository_url" {
  description = "ECR repository URL for WebApi.Gateway."
  value       = aws_ecr_repository.webapi_gateway.repository_url
}

output "gameserver_ecr_repository_url" {
  description = "ECR repository URL for GameServer.Host."
  value       = aws_ecr_repository.gameserver_host.repository_url
}

output "gamelift_fleet_role_arn" {
  description = "IAM role ARN used by GameLift Managed Containers."
  value       = aws_iam_role.gamelift_fleet.arn
}

output "gamelift_fleet_id" {
  description = "GameLift Container Fleet ID when enable_gamelift_fleet is true."
  value       = var.enable_gamelift_fleet ? awscc_gamelift_container_fleet.gameserver[0].fleet_id : null
}
