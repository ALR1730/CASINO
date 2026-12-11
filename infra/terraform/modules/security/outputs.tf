output "kms_key_arn" {
  description = "ARN of the platform KMS key."
  value       = aws_kms_key.platform.arn
}

output "kms_key_id" {
  description = "ID of the platform KMS key."
  value       = aws_kms_key.platform.key_id
}

output "avatars_bucket_name" {
  description = "Name of the private S3 avatars bucket."
  value       = aws_s3_bucket.avatars.id
}

output "avatars_bucket_arn" {
  description = "ARN of the private S3 avatars bucket."
  value       = aws_s3_bucket.avatars.arn
}

output "jwt_secret_arn" {
  description = "Secrets Manager ARN for JWT signing key."
  value       = aws_secretsmanager_secret.jwt_signing_key.arn
}

output "stripe_webhook_secret_arn" {
  description = "Secrets Manager ARN for Stripe webhook secret."
  value       = aws_secretsmanager_secret.stripe_webhook_secret.arn
}

output "redis_auth_secret_arn" {
  description = "Secrets Manager ARN for Redis auth token."
  value       = aws_secretsmanager_secret.redis_auth_token.arn
}

output "github_deploy_role_arn" {
  description = "ARN of the GitHub Actions OIDC deploy role (if enabled)."
  value       = var.enable_github_oidc_role ? aws_iam_role.github_deploy[0].arn : null
}
