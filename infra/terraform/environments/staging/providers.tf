provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project     = "AlrPokerPlatform"
      Environment = var.environment
      ManagedBy   = "Terraform"
      Owner       = "AngelLuisRosario"
    }
  }
}

provider "awscc" {
  region = var.aws_region
}

provider "cloudflare" {
  api_token = var.cloudflare_api_token
}
