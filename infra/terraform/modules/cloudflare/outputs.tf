output "api_fqdn" {
  description = "Public HTTPS FQDN served by Cloudflare for WebApi.Gateway."
  value       = var.enable_cloudflare ? "${var.api_subdomain}.${var.domain_name}" : null
}

output "waf_ruleset_id" {
  description = "Cloudflare custom WAF ruleset ID."
  value       = var.enable_cloudflare ? cloudflare_ruleset.waf_custom[0].id : null
}
