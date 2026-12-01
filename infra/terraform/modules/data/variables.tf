variable "name_prefix" {
  description = "Naming prefix applied to data-tier resources."
  type        = string
}

variable "private_subnet_ids" {
  description = "Private subnet IDs for RDS and ElastiCache."
  type        = list(string)
}

variable "rds_security_group_id" {
  description = "Security group ID attached to RDS PostgreSQL 17."
  type        = string
}

variable "redis_security_group_id" {
  description = "Security group ID attached to ElastiCache Redis 7."
  type        = string
}

variable "kms_key_arn" {
  description = "KMS CMK ARN used to encrypt RDS, Secrets Manager master password, and Redis."
  type        = string
}

variable "postgres_engine_version" {
  description = "PostgreSQL 17 engine version."
  type        = string
  default     = "17.4"
}

variable "rds_instance_class" {
  description = "RDS instance class (staging default: db.t4g.micro)."
  type        = string
  default     = "db.t4g.micro"
}

variable "rds_allocated_storage" {
  description = "Initial RDS storage in GiB."
  type        = number
  default     = 20
}

variable "rds_max_allocated_storage" {
  description = "Maximum autoscaled RDS storage in GiB."
  type        = number
  default     = 100
}

variable "db_name" {
  description = "Initial PostgreSQL database name."
  type        = string
  default     = "alr_poker"
}

variable "db_master_username" {
  description = "Master username for RDS PostgreSQL (password managed automatically by Secrets Manager)."
  type        = string
  default     = "alr_admin"
}

variable "rds_multi_az" {
  description = "Enable Multi-AZ deployment for RDS PostgreSQL."
  type        = bool
  default     = false
}

variable "rds_backup_retention_days" {
  description = "Automated backup retention period in days (enables PITR when >= 1)."
  type        = number
  default     = 7
}

variable "deletion_protection" {
  description = "Enable RDS deletion protection."
  type        = bool
  default     = false
}

variable "skip_final_snapshot" {
  description = "Skip final RDS snapshot on destroy (staging only)."
  type        = bool
  default     = true
}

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
