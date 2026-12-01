variable "name_prefix" {
  description = "Naming prefix applied to all network resources."
  type        = string
}

variable "vpc_cidr" {
  description = "CIDR block for the staging/production VPC."
  type        = string
  default     = "10.40.0.0/16"
}

variable "single_nat_gateway" {
  description = "When true, creates a single NAT Gateway (cost-optimized for staging)."
  type        = bool
  default     = true
}

variable "alb_ingress_cidrs" {
  description = "CIDR ranges allowed to reach the public ALB on HTTP/HTTPS (Cloudflare IPs recommended in prod)."
  type        = list(string)
  default     = ["0.0.0.0/0"]
}

variable "gamelift_ingress_cidrs" {
  description = "CIDR ranges allowed to reach GameLift managed container ports."
  type        = list(string)
  default     = ["0.0.0.0/0"]
}

variable "gamelift_port_from" {
  description = "Start of TCP/WebSocket port range exposed by GameServer.Host containers."
  type        = number
  default     = 7777
}

variable "gamelift_port_to" {
  description = "End of TCP/WebSocket port range exposed by GameServer.Host containers."
  type        = number
  default     = 7877
}
