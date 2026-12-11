locals {
  name_prefix = "${var.project_slug}-${var.environment}"
}

module "network" {
  source = "../../modules/network"

  name_prefix            = local.name_prefix
  vpc_cidr               = var.vpc_cidr
  single_nat_gateway     = true
  alb_ingress_cidrs      = var.alb_ingress_cidrs
  gamelift_ingress_cidrs = var.gamelift_ingress_cidrs
}

module "security" {
  source = "../../modules/security"

  name_prefix                 = local.name_prefix
  create_github_oidc_provider = var.create_github_oidc_provider
  enable_github_oidc_role     = var.enable_github_oidc_role
  github_repository           = var.github_repository
}

module "data" {
  source = "../../modules/data"

  name_prefix               = local.name_prefix
  private_subnet_ids        = module.network.private_subnet_ids
  rds_security_group_id     = module.network.rds_security_group_id
  redis_security_group_id   = module.network.redis_security_group_id
  kms_key_arn               = module.security.kms_key_arn
  rds_instance_class        = var.rds_instance_class
  rds_multi_az              = var.rds_multi_az
  rds_backup_retention_days = var.rds_backup_retention_days
  redis_node_type           = var.redis_node_type
  redis_num_cache_clusters  = var.redis_num_cache_clusters
  redis_multi_az            = var.redis_multi_az
}

module "compute" {
  source = "../../modules/compute"

  name_prefix                = local.name_prefix
  aws_region                 = var.aws_region
  vpc_id                     = module.network.vpc_id
  public_subnet_ids          = module.network.public_subnet_ids
  private_subnet_ids         = module.network.private_subnet_ids
  alb_security_group_id      = module.network.alb_security_group_id
  ecs_api_security_group_id  = module.network.ecs_api_security_group_id
  kms_key_arn                = module.security.kms_key_arn
  avatars_bucket_arn         = module.security.avatars_bucket_arn
  jwt_secret_arn             = module.security.jwt_secret_arn
  stripe_webhook_secret_arn  = module.security.stripe_webhook_secret_arn
  redis_auth_secret_arn      = module.security.redis_auth_secret_arn
  rds_master_user_secret_arn = module.data.rds_master_user_secret_arn
  rds_endpoint               = module.data.rds_endpoint
  redis_endpoint             = module.data.redis_primary_endpoint_address
  acm_certificate_arn        = var.acm_certificate_arn
  api_desired_count          = var.api_desired_count
  webapi_image_tag           = var.webapi_image_tag
  gameserver_image_tag       = var.gameserver_image_tag
  enable_gamelift_fleet      = var.enable_gamelift_fleet
  gamelift_instance_type     = var.gamelift_instance_type
}

module "cloudflare" {
  source = "../../modules/cloudflare"

  enable_cloudflare     = var.enable_cloudflare
  name_prefix           = local.name_prefix
  zone_id               = var.cloudflare_zone_id
  domain_name           = var.cloudflare_domain_name
  api_origin_hostname   = module.compute.alb_dns_name
  blocked_country_codes = var.blocked_country_codes
}
