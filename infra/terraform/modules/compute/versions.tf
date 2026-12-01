terraform {
  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = ">= 5.80"
    }
    awscc = {
      source  = "hashicorp/awscc"
      version = ">= 1.25"
    }
  }
}
