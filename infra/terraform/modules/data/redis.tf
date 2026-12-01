resource "aws_elasticache_subnet_group" "redis" {
  name        = "${var.name_prefix}-redis-subnets"
  description = "Private subnets for ElastiCache Redis 7"
  subnet_ids  = var.private_subnet_ids
}

resource "aws_elasticache_replication_group" "redis" {
  replication_group_id = "${var.name_prefix}-redis"
  description          = "Redis 7 cache, lobby presence, and distributed locks"

  engine             = "redis"
  engine_version     = var.redis_engine_version
  node_type          = var.redis_node_type
  port               = 6379
  num_cache_clusters = var.redis_num_cache_clusters

  automatic_failover_enabled = var.redis_multi_az
  multi_az_enabled           = var.redis_multi_az

  transit_encryption_enabled = true
  at_rest_encryption_enabled = true
  kms_key_id                 = var.kms_key_arn

  subnet_group_name  = aws_elasticache_subnet_group.redis.name
  security_group_ids = [var.redis_security_group_id]

  tags = {
    Name = "${var.name_prefix}-redis"
  }
}
