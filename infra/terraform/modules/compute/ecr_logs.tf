resource "aws_ecr_repository" "webapi_gateway" {
  name                 = "${var.name_prefix}-webapi-gateway"
  image_tag_mutability = "IMMUTABLE"

  image_scanning_configuration {
    scan_on_push = true
  }

  encryption_configuration {
    encryption_type = "KMS"
    kms_key         = var.kms_key_arn
  }

  tags = {
    Name = "${var.name_prefix}-webapi-gateway"
  }
}

resource "aws_ecr_repository" "gameserver_host" {
  name                 = "${var.name_prefix}-gameserver-host"
  image_tag_mutability = "IMMUTABLE"

  image_scanning_configuration {
    scan_on_push = true
  }

  encryption_configuration {
    encryption_type = "KMS"
    kms_key         = var.kms_key_arn
  }

  tags = {
    Name = "${var.name_prefix}-gameserver-host"
  }
}

resource "aws_ecr_lifecycle_policy" "repositories" {
  for_each = {
    webapi     = aws_ecr_repository.webapi_gateway.name
    gameserver = aws_ecr_repository.gameserver_host.name
  }

  repository = each.value

  policy = jsonencode({
    rules = [
      {
        rulePriority = 1
        description  = "Retain last 15 immutable images"
        selection = {
          tagStatus   = "any"
          countType   = "imageCountMoreThan"
          countNumber = 15
        }
        action = {
          type = "expire"
        }
      }
    ]
  })
}

resource "aws_cloudwatch_log_group" "webapi_gateway" {
  name              = "/ecs/${var.name_prefix}-webapi-gateway"
  retention_in_days = var.log_retention_days
  kms_key_id        = var.kms_key_arn
}

resource "aws_cloudwatch_log_group" "gameserver_host" {
  name              = "/gamelift/${var.name_prefix}-gameserver-host"
  retention_in_days = var.log_retention_days
  kms_key_id        = var.kms_key_arn
}
