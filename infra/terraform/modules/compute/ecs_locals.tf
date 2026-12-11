locals {
  secret_arns = concat(
    [
      var.jwt_secret_arn,
      var.stripe_webhook_secret_arn,
      var.redis_auth_secret_arn
    ],
    var.rds_master_user_secret_arn != null && var.rds_master_user_secret_arn != "" ? [var.rds_master_user_secret_arn] : []
  )

  container_secrets = concat(
    [
      {
        name      = "Jwt__SigningKey"
        valueFrom = var.jwt_secret_arn
      },
      {
        name      = "Stripe__WebhookSecret"
        valueFrom = var.stripe_webhook_secret_arn
      }
    ],
    var.rds_master_user_secret_arn != null && var.rds_master_user_secret_arn != "" ? [
      {
        name      = "Database__MasterSecret"
        valueFrom = var.rds_master_user_secret_arn
      }
    ] : []
  )
}

resource "aws_ecs_cluster" "this" {
  name = "${var.name_prefix}-cluster"

  setting {
    name  = "containerInsights"
    value = "enabled"
  }

  tags = {
    Name = "${var.name_prefix}-cluster"
  }
}
