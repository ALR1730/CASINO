resource "aws_db_subnet_group" "postgres" {
  name        = "${var.name_prefix}-pg-subnets"
  description = "Private subnets for RDS PostgreSQL 17"
  subnet_ids  = var.private_subnet_ids

  tags = {
    Name = "${var.name_prefix}-pg-subnets"
  }
}

resource "aws_db_parameter_group" "postgres17" {
  name        = "${var.name_prefix}-pg17-params"
  family      = "postgres17"
  description = "PostgreSQL 17 security parameters enforcing TLS"

  parameter {
    name  = "rds.force_ssl"
    value = "1"
  }

  tags = {
    Name = "${var.name_prefix}-pg17-params"
  }
}

resource "aws_db_instance" "postgres" {
  identifier = "${var.name_prefix}-postgres"

  engine         = "postgres"
  engine_version = var.postgres_engine_version
  instance_class = var.rds_instance_class

  allocated_storage     = var.rds_allocated_storage
  max_allocated_storage = var.rds_max_allocated_storage
  storage_type          = "gp3"
  storage_encrypted     = true
  kms_key_id            = var.kms_key_arn

  db_name                       = var.db_name
  username                      = var.db_master_username
  manage_master_user_password   = true
  master_user_secret_kms_key_id = var.kms_key_arn

  db_subnet_group_name   = aws_db_subnet_group.postgres.name
  vpc_security_group_ids = [var.rds_security_group_id]
  parameter_group_name   = aws_db_parameter_group.postgres17.name
  publicly_accessible    = false
  multi_az               = var.rds_multi_az

  backup_retention_period    = var.rds_backup_retention_days
  backup_window              = "07:00-08:00"
  maintenance_window         = "sun:08:30-sun:09:30"
  copy_tags_to_snapshot      = true
  auto_minor_version_upgrade = true
  deletion_protection        = var.deletion_protection
  skip_final_snapshot        = var.skip_final_snapshot
  final_snapshot_identifier  = var.skip_final_snapshot ? null : "${var.name_prefix}-postgres-final"

  tags = {
    Name = "${var.name_prefix}-postgres"
  }
}
