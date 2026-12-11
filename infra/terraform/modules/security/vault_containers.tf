resource "aws_secretsmanager_secret" "jwt_signing_key" {
  name        = "${var.name_prefix}/jwt-signing-key"
  description = "JWT signing secret for WebApi.Gateway (populate via Secrets Manager / CLI, never in Git)"
  kms_key_id  = aws_kms_key.platform.arn

  tags = {
    Name = "${var.name_prefix}-jwt-signing-key"
  }
}

resource "aws_secretsmanager_secret" "stripe_webhook_secret" {
  name        = "${var.name_prefix}/stripe-webhook-secret"
  description = "Stripe Sandbox/Prod webhook signing secret (populate via Secrets Manager / CLI)"
  kms_key_id  = aws_kms_key.platform.arn

  tags = {
    Name = "${var.name_prefix}-stripe-webhook-secret"
  }
}

resource "aws_secretsmanager_secret" "redis_auth_token" {
  name        = "${var.name_prefix}/redis-auth-token"
  description = "Redis AUTH token container for ElastiCache"
  kms_key_id  = aws_kms_key.platform.arn

  tags = {
    Name = "${var.name_prefix}-redis-auth-token"
  }
}
