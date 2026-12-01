variable "name_prefix" {
  description = "Naming prefix applied to compute resources."
  type        = string
}

variable "aws_region" {
  description = "AWS region for ECS logs and regional endpoints."
  type        = string
}

variable "vpc_id" {
  description = "VPC ID where ALB and ECS target groups live."
  type        = string
}

variable "public_subnet_ids" {
  description = "Public subnet IDs for the Application Load Balancer."
  type        = list(string)
}

variable "private_subnet_ids" {
  description = "Private subnet IDs for ECS Fargate tasks."
  type        = list(string)
}

variable "alb_security_group_id" {
  description = "Security group ID for the public ALB."
  type        = string
}

variable "ecs_api_security_group_id" {
  description = "Security group ID for WebApi.Gateway ECS tasks."
  type        = string
}

variable "kms_key_arn" {
  description = "KMS CMK ARN for ECR, CloudWatch Logs, and Secrets Manager decryption."
  type        = string
}

variable "avatars_bucket_arn" {
  description = "ARN of the private S3 avatars bucket."
  type        = string
}

variable "jwt_secret_arn" {
  description = "Secrets Manager ARN for JWT signing key."
  type        = string
}

variable "stripe_webhook_secret_arn" {
  description = "Secrets Manager ARN for Stripe webhook secret."
  type        = string
}

variable "redis_auth_secret_arn" {
  description = "Secrets Manager ARN for Redis auth token."
  type        = string
}

variable "rds_master_user_secret_arn" {
  description = "Optional Secrets Manager ARN for RDS master credentials."
  type        = string
  default     = null
}

variable "rds_endpoint" {
  description = "RDS PostgreSQL endpoint (host:port)."
  type        = string
}

variable "redis_endpoint" {
  description = "ElastiCache Redis primary hostname."
  type        = string
}

variable "acm_certificate_arn" {
  description = "Optional ACM certificate ARN to enable HTTPS listener on the ALB."
  type        = string
  default     = null
}

variable "log_retention_days" {
  description = "CloudWatch Logs retention in days."
  type        = number
  default     = 30
}

variable "api_cpu" {
  description = "Fargate CPU units for WebApi.Gateway task definition."
  type        = number
  default     = 512
}

variable "api_memory" {
  description = "Fargate memory (MiB) for WebApi.Gateway task definition."
  type        = number
  default     = 1024
}

variable "api_desired_count" {
  description = "Desired ECS Fargate tasks for WebApi.Gateway (0 until PR 3 pushes image)."
  type        = number
  default     = 0
}

variable "webapi_image_tag" {
  description = "Immutable ECR image tag for WebApi.Gateway."
  type        = string
  default     = "bootstrap"
}

variable "gameserver_image_tag" {
  description = "Immutable ECR image tag for GameServer.Host."
  type        = string
  default     = "bootstrap"
}

variable "enable_gamelift_fleet" {
  description = "Enable GameLift Managed Containers fleet (set true in PR 3 after pushing gameserver-host image)."
  type        = bool
  default     = false
}

variable "gamelift_instance_type" {
  description = "EC2 instance type for GameLift Managed Containers."
  type        = string
  default     = "c6i.large"
}

variable "gamelift_port_from" {
  description = "Start of TCP/WebSocket port range exposed by GameServer.Host."
  type        = number
  default     = 7777
}

variable "gamelift_port_to" {
  description = "End of TCP/WebSocket port range exposed by GameServer.Host."
  type        = number
  default     = 7877
}
