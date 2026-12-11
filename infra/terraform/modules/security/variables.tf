variable "name_prefix" {
  description = "Naming prefix applied to security resources."
  type        = string
}

variable "kms_deletion_window_days" {
  description = "Waiting period before scheduled KMS key deletion."
  type        = number
  default     = 30
}

variable "create_github_oidc_provider" {
  description = "Create the GitHub Actions OIDC identity provider if it does not already exist in the AWS account."
  type        = bool
  default     = false
}

variable "enable_github_oidc_role" {
  description = "Create an IAM role assumable via GitHub Actions OIDC for staging deployments."
  type        = bool
  default     = true
}

variable "github_repository" {
  description = "GitHub repository slug allowed to assume the OIDC deploy role (owner/repo)."
  type        = string
  default     = "ALR1730/CASINO"
}
