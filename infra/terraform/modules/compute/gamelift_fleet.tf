resource "awscc_gamelift_container_group_definition" "gameserver" {
  count = var.enable_gamelift_fleet ? 1 : 0

  name                         = "${var.name_prefix}-gameserver-group"
  container_group_type         = "GAME_SERVER"
  operating_system             = "AMAZON_LINUX_2023"
  total_vcpu_limit             = 1
  total_memory_limit_mebibytes = 2048

  game_server_container_definition = {
    container_name     = "gameserver-host"
    image_uri          = "${aws_ecr_repository.gameserver_host.repository_url}:${var.gameserver_image_tag}"
    server_sdk_version = "5.2.0"

    port_configuration = {
      container_port_ranges = [
        {
          from_port = var.gamelift_port_from
          to_port   = var.gamelift_port_from
          protocol  = "TCP"
        }
      ]
    }
  }
}

resource "awscc_gamelift_container_fleet" "gameserver" {
  count = var.enable_gamelift_fleet ? 1 : 0

  description                                 = "GameLift Managed Containers fleet for ${var.name_prefix}"
  fleet_role_arn                              = aws_iam_role.gamelift_fleet.arn
  game_server_container_group_definition_name = awscc_gamelift_container_group_definition.gameserver[0].name
  game_server_container_groups_per_instance   = 1
  instance_type                               = var.gamelift_instance_type
  billing_type                                = "ON_DEMAND"

  instance_connection_port_range = {
    from_port = var.gamelift_port_from
    to_port   = var.gamelift_port_to
  }

  instance_inbound_permissions = [
    {
      from_port = var.gamelift_port_from
      to_port   = var.gamelift_port_to
      ip_range  = "0.0.0.0/0"
      protocol  = "TCP"
    }
  ]
}
