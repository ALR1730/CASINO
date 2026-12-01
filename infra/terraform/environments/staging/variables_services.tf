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
