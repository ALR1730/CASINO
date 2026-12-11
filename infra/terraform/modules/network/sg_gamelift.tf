resource "aws_security_group" "gamelift" {
  name        = "${var.name_prefix}-gamelift-sg"
  description = "GameLift Managed Containers for GameServer.Host"
  vpc_id      = aws_vpc.this.id

  tags = {
    Name = "${var.name_prefix}-gamelift-sg"
  }
}

resource "aws_vpc_security_group_ingress_rule" "gamelift_ws" {
  for_each = toset(var.gamelift_ingress_cidrs)

  security_group_id = aws_security_group.gamelift.id
  description       = "WebSocket TLS traffic for GameServer.Host"
  cidr_ipv4         = each.value
  from_port         = var.gamelift_port_from
  to_port           = var.gamelift_port_to
  ip_protocol       = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "gamelift_to_rds" {
  security_group_id            = aws_security_group.gamelift.id
  description                  = "PostgreSQL 17 access from GameServer.Host"
  referenced_security_group_id = aws_security_group.rds.id
  from_port                    = 5432
  to_port                      = 5432
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "gamelift_to_redis" {
  security_group_id            = aws_security_group.gamelift.id
  description                  = "Redis 7 TLS access from GameServer.Host"
  referenced_security_group_id = aws_security_group.redis.id
  from_port                    = 6379
  to_port                      = 6379
  ip_protocol                  = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "gamelift_https_out" {
  security_group_id = aws_security_group.gamelift.id
  description       = "Outbound HTTPS for GameLift SDK, ECR, CloudWatch"
  cidr_ipv4         = "0.0.0.0/0"
  from_port         = 443
  to_port           = 443
  ip_protocol       = "tcp"
}
