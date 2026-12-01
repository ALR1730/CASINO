variable "enable_cloudflare" {
  description = "Enable Cloudflare DNS, TLS, and WAF resources (requires Cloudflare Zone ID and API token)."
  type        = bool
  default     = false
}

variable "name_prefix" {
  description = "Naming prefix applied to Cloudflare rulesets."
  type        = string
}

variable "zone_id" {
  description = "Cloudflare Zone ID for the target domain."
  type        = string
  default     = ""
}

variable "domain_name" {
  description = "Root Cloudflare domain name (used for informational outputs)."
  type        = string
  default     = "example.com"
}

variable "api_subdomain" {
  description = "Subdomain record for WebApi.Gateway (e.g., api-staging)."
  type        = string
  default     = "api-staging"
}

variable "api_origin_hostname" {
  description = "AWS ALB DNS name acting as Cloudflare origin for the API."
  type        = string
}

variable "prizes_subdomain" {
  description = "Subdomain record for the decoupled prizes web portal (e.g., prizes-staging)."
  type        = string
  default     = "prizes-staging"
}

variable "prizes_origin_hostname" {
  description = "Optional origin hostname for the prizes web portal."
  type        = string
  default     = ""
}

variable "blocked_country_codes" {
  description = "ISO-3166 alpha-2 country codes blocked at the Cloudflare edge (Geo-Fencing)."
  type        = list(string)
  default     = ["CU", "IR", "KP", "SY"]
}
