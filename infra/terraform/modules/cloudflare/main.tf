locals {
  blocked_countries_expr = join(" ", [for c in var.blocked_country_codes : "\"${upper(c)}\""])

  geo_block_rules = length(var.blocked_country_codes) > 0 ? [
    {
      description = "Geo-fencing: block restricted jurisdictions"
      expression  = "(ip.geoip.country in {${local.blocked_countries_expr}})"
      action      = "block"
      enabled     = true
    }
  ] : []

  waf_rules = concat(local.geo_block_rules, [
    {
      description = "Challenge high threat score requests targeting auth endpoints"
      expression  = "(http.request.uri.path contains \"/api/v1/auth/\" and cf.threat_score gt 20)"
      action      = "managed_challenge"
      enabled     = true
    }
  ])
}

resource "cloudflare_zone_settings_override" "this" {
  count = var.enable_cloudflare ? 1 : 0

  zone_id = var.zone_id

  settings {
    ssl                      = "strict"
    always_use_https         = "on"
    min_tls_version          = "1.2"
    automatic_https_rewrites = "on"
    websockets               = "on"
    tls_1_3                  = "on"
  }
}

resource "cloudflare_record" "api" {
  count = var.enable_cloudflare ? 1 : 0

  zone_id = var.zone_id
  name    = var.api_subdomain
  content = var.api_origin_hostname
  type    = "CNAME"
  proxied = true
  ttl     = 1
}

resource "cloudflare_record" "prizes" {
  count = var.enable_cloudflare && var.prizes_origin_hostname != "" ? 1 : 0

  zone_id = var.zone_id
  name    = var.prizes_subdomain
  content = var.prizes_origin_hostname
  type    = "CNAME"
  proxied = true
  ttl     = 1
}

resource "cloudflare_ruleset" "waf_custom" {
  count = var.enable_cloudflare ? 1 : 0

  zone_id     = var.zone_id
  name        = "${var.name_prefix}-waf-custom"
  description = "Custom WAF ruleset for geo-fencing and auth endpoint protection"
  kind        = "zone"
  phase       = "http_request_firewall_custom"

  dynamic "rules" {
    for_each = local.waf_rules

    content {
      description = rules.value.description
      expression  = rules.value.expression
      action      = rules.value.action
      enabled     = rules.value.enabled
    }
  }
}
