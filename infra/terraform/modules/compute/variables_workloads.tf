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
