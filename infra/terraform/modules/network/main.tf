data "aws_availability_zones" "available" {
  state = "available"
}

locals {
  azs       = slice(data.aws_availability_zones.available.names, 0, 2)
  nat_count = var.single_nat_gateway ? 1 : 2
}

resource "aws_vpc" "this" {
  cidr_block           = var.vpc_cidr
  enable_dns_support   = true
  enable_dns_hostnames = true

  tags = {
    Name = "${var.name_prefix}-vpc"
  }
}

resource "aws_internet_gateway" "this" {
  vpc_id = aws_vpc.this.id

  tags = {
    Name = "${var.name_prefix}-igw"
  }
}

resource "aws_subnet" "public" {
  count = 2

  vpc_id                  = aws_vpc.this.id
  cidr_block              = cidrsubnet(var.vpc_cidr, 4, count.index)
  availability_zone       = local.azs[count.index]
  map_public_ip_on_launch = true

  tags = {
    Name = "${var.name_prefix}-public-${local.azs[count.index]}"
    Tier = "public"
  }
}

resource "aws_subnet" "private" {
  count = 2

  vpc_id                  = aws_vpc.this.id
  cidr_block              = cidrsubnet(var.vpc_cidr, 4, count.index + 8)
  availability_zone       = local.azs[count.index]
  map_public_ip_on_launch = false

  tags = {
    Name = "${var.name_prefix}-private-${local.azs[count.index]}"
    Tier = "private"
  }
}

resource "aws_route_table" "public" {
  vpc_id = aws_vpc.this.id

  route {
    cidr_block = "0.0.0.0/0"
    gateway_id = aws_internet_gateway.this.id
  }

  tags = {
    Name = "${var.name_prefix}-public-rt"
  }
}

resource "aws_route_table_association" "public" {
  count = 2

  subnet_id      = aws_subnet.public[count.index].id
  route_table_id = aws_route_table.public.id
}

resource "aws_eip" "nat" {
  count = local.nat_count

  domain = "vpc"

  tags = {
    Name = "${var.name_prefix}-nat-eip-${count.index + 1}"
  }

  depends_on = [aws_internet_gateway.this]
}

resource "aws_nat_gateway" "this" {
  count = local.nat_count

  allocation_id = aws_eip.nat[count.index].id
  subnet_id     = aws_subnet.public[count.index].id

  tags = {
    Name = "${var.name_prefix}-nat-${count.index + 1}"
  }

  depends_on = [aws_internet_gateway.this]
}

resource "aws_route_table" "private" {
  count = local.nat_count

  vpc_id = aws_vpc.this.id

  route {
    cidr_block     = "0.0.0.0/0"
    nat_gateway_id = aws_nat_gateway.this[count.index].id
  }

  tags = {
    Name = "${var.name_prefix}-private-rt-${count.index + 1}"
  }
}

resource "aws_route_table_association" "private" {
  count = 2

  subnet_id      = aws_subnet.private[count.index].id
  route_table_id = aws_route_table.private[var.single_nat_gateway ? 0 : count.index].id
}

resource "aws_security_group" "alb" {
  name        = "${var.name_prefix}-alb-sg"
  description = "Ingress HTTPS/HTTP to WebApi.Gateway ALB"
  vpc_id      = aws_vpc.this.id

  tags = {
    Name = "${var.name_prefix}-alb-sg"
  }
}

resource "aws_vpc_security_group_ingress_rule" "alb_https" {
  for_each = toset(var.alb_ingress_cidrs)

  security_group_id = aws_security_group.alb.id
  description       = "HTTPS ingress"
  cidr_ipv4         = each.value
  from_port         = 443
  to_port           = 443
  ip_protocol       = "tcp"
}

resource "aws_vpc_security_group_ingress_rule" "alb_http" {
  for_each = toset(var.alb_ingress_cidrs)

  security_group_id = aws_security_group.alb.id
  description       = "HTTP ingress for TLS redirect or origin validation"
  cidr_ipv4         = each.value
  from_port         = 80
  to_port           = 80
  ip_protocol       = "tcp"
}

resource "aws_vpc_security_group_egress_rule" "alb_to_ecs_api" {
  security_group_id            = aws_security_group.alb.id
  description                  = "Forward traffic to WebApi.Gateway ECS tasks"
  referenced_security_group_id = aws_security_group.ecs_api.id
  from_port                    = 8080
  to_port                      = 8080
  ip_protocol                  = "tcp"
}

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
