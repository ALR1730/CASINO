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
