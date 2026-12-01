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

variable "redis_num_cache_clusters" {
  description = "Number of Redis cache nodes."
  type        = number
  default     = 1
}

variable "redis_multi_az" {
  description = "Enable Multi-AZ and automatic failover for Redis 7."
  type        = bool
  default     = false
}

variable "acm_certificate_arn" {
  description = "Optional ACM certificate ARN for HTTPS on the ALB."
  type        = string
  default     = null
}

variable "api_desired_count" {
  description = "Desired ECS tasks for WebApi.Gateway (0 until PR 3 pushes container image)."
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
  description = "Enable GameLift Managed Containers fleet (set true in PR 3 once gameserver-host image exists in ECR)."
  type        = bool
  default     = false
}

variable "gamelift_instance_type" {
  description = "EC2 instance type for GameLift Managed Containers."
  type        = string
  default     = "c6i.large"
}

variable "enable_cloudflare" {
  description = "Enable Cloudflare DNS, TLS Strict, and WAF geo-fencing rules."
  type        = bool
  default     = false
}

variable "cloudflare_api_token" {
  description = "Cloudflare API token (provide via TF_VAR_cloudflare_api_token or CLOUDFLARE_API_TOKEN env var)."
  type        = string
  default     = null
  sensitive   = true
}

variable "cloudflare_zone_id" {
  description = "Cloudflare Zone ID."
  type        = string
  default     = ""
}

variable "cloudflare_domain_name" {
  description = "Root domain managed in Cloudflare."
  type        = string
  default     = "example.com"
}

variable "blocked_country_codes" {
  description = "ISO-3166 alpha-2 country codes blocked at Cloudflare WAF edge."
  type        = list(string)
  default     = ["CU", "IR", "KP", "SY"]
}
