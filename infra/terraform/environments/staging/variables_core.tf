variable "aws_region" {
  description = "Primary AWS region for Staging."
  type        = string
  default     = "us-east-1"
}

variable "environment" {
  description = "Deployment environment name."
  type        = string
  default     = "staging"
}

variable "project_slug" {
  description = "Short lowercase project slug used for resource naming."
  type        = string
  default     = "alr-poker"
}

variable "vpc_cidr" {
  description = "VPC CIDR block for Staging."
  type        = string
  default     = "10.40.0.0/16"
}

variable "alb_ingress_cidrs" {
  description = "Allowed CIDRs for ALB ingress (restrict to Cloudflare IP ranges before public exposure)."
  type        = list(string)
  default     = ["0.0.0.0/0"]
}

variable "gamelift_ingress_cidrs" {
  description = "Allowed CIDRs for GameLift Managed Container WebSocket ports."
  type        = list(string)
  default     = ["0.0.0.0/0"]
}

variable "create_github_oidc_provider" {
  description = "Set true once per AWS account if token.actions.githubusercontent.com OIDC provider does not exist."
  type        = bool
  default     = false
}

variable "enable_github_oidc_role" {
  description = "Create GitHub Actions OIDC IAM role for CI/CD deployments."
  type        = bool
  default     = true
}

variable "github_repository" {
  description = "GitHub repository allowed to assume the OIDC deploy role."
  type        = string
  default     = "ALR1730/CASINO"
}

variable "rds_instance_class" {
  description = "RDS PostgreSQL 17 instance class for Staging."
  type        = string
  default     = "db.t4g.micro"
}

variable "rds_multi_az" {
  description = "Enable Multi-AZ for RDS PostgreSQL 17."
  type        = bool
  default     = false
}

variable "rds_backup_retention_days" {
  description = "Automated backup retention period (days) enabling PITR."
  type        = number
  default     = 7
}

variable "redis_node_type" {
  description = "ElastiCache Redis 7 node type for Staging."
  type        = string
  default     = "cache.t4g.micro"
}
