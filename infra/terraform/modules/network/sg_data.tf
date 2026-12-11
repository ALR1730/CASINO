resource "aws_security_group" "rds" {
  name        = "${var.name_prefix}-rds-sg"
  description = "Private RDS PostgreSQL 17 security group"
  vpc_id      = aws_vpc.this.id

  tags = {
    Name = "${var.name_prefix}-rds-sg"
  }
}

resource "aws_vpc_security_group_ingress_rule" "rds_from_ecs_api" {
  security_group_id            = aws_security_group.rds.id
  description                  = "PostgreSQL from WebApi.Gateway"
  referenced_security_group_id = aws_security_group.ecs_api.id
  from_port                    = 5432
  to_port                      = 5432
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_ingress_rule" "rds_from_gamelift" {
  security_group_id            = aws_security_group.rds.id
  description                  = "PostgreSQL from GameServer.Host"
  referenced_security_group_id = aws_security_group.gamelift.id
  from_port                    = 5432
  to_port                      = 5432
  ip_protocol                  = "tcp"
}

resource "aws_security_group" "redis" {
  name        = "${var.name_prefix}-redis-sg"
  description = "Private ElastiCache Redis 7 security group"
  vpc_id      = aws_vpc.this.id

  tags = {
    Name = "${var.name_prefix}-redis-sg"
  }
}

resource "aws_vpc_security_group_ingress_rule" "redis_from_ecs_api" {
  security_group_id            = aws_security_group.redis.id
  description                  = "Redis TLS from WebApi.Gateway"
  referenced_security_group_id = aws_security_group.ecs_api.id
  from_port                    = 6379
  to_port                      = 6379
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_ingress_rule" "redis_from_gamelift" {
  security_group_id            = aws_security_group.redis.id
  description                  = "Redis TLS from GameServer.Host"
  referenced_security_group_id = aws_security_group.gamelift.id
  from_port                    = 6379
  to_port                      = 6379
  ip_protocol                  = "tcp"
}
