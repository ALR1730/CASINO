resource "aws_security_group" "ecs_api" {
  name        = "${var.name_prefix}-ecs-api-sg"
  description = "ECS Fargate tasks for WebApi.Gateway"
  vpc_id      = aws_vpc.this.id

  tags = {
    Name = "${var.name_prefix}-ecs-api-sg"
  }
}

resource "aws_vpc_security_group_ingress_rule" "ecs_api_from_alb" {
  security_group_id            = aws_security_group.ecs_api.id
  description                  = "HTTP from ALB only"
  referenced_security_group_id = aws_security_group.alb.id
  from_port                    = 8080
  to_port                      = 8080
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "ecs_api_to_rds" {
  security_group_id            = aws_security_group.ecs_api.id
  description                  = "PostgreSQL 17 access"
  referenced_security_group_id = aws_security_group.rds.id
  from_port                    = 5432
  to_port                      = 5432
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "ecs_api_to_redis" {
  security_group_id            = aws_security_group.ecs_api.id
  description                  = "Redis 7 TLS access"
  referenced_security_group_id = aws_security_group.redis.id
  from_port                    = 6379
  to_port                      = 6379
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "ecs_api_https_out" {
  security_group_id = aws_security_group.ecs_api.id
  description       = "Outbound HTTPS for AWS APIs, ECR, Secrets Manager, Stripe/KYC"
  cidr_ipv4         = "0.0.0.0/0"
  from_port         = 443
  to_port           = 443
  ip_protocol       = "tcp"
}
