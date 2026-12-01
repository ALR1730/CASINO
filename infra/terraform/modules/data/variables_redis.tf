variable "redis_engine_version" {
  description = "ElastiCache Redis 7 engine version."
  type        = string
  default     = "7.1"
}

variable "redis_node_type" {
  description = "ElastiCache Redis node type."
  type        = string
  default     = "cache.t4g.micro"
}

variable "redis_num_cache_clusters" {
  description = "Number of cache clusters (1 for single-node staging, >= 2 for Multi-AZ)."
  type        = number
  default     = 1
}

variable "redis_multi_az" {
  description = "Enable Multi-AZ and automatic failover for Redis (requires redis_num_cache_clusters >= 2)."
  type        = bool
  default     = false
}
