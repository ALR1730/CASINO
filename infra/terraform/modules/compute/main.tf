locals {
  secret_arns = concat(
    [
      var.jwt_secret_arn,
      var.stripe_webhook_secret_arn,
      var.redis_auth_secret_arn
    ],
    var.rds_master_user_secret_arn != null && var.rds_master_user_secret_arn != "" ? [var.rds_master_user_secret_arn] : []
  )

  container_secrets = concat(
    [
      {
        name      = "Jwt__SigningKey"
        valueFrom = var.jwt_secret_arn
      },
      {
        name      = "Stripe__WebhookSecret"
        valueFrom = var.stripe_webhook_secret_arn
      }
    ],
    var.rds_master_user_secret_arn != null && var.rds_master_user_secret_arn != "" ? [
      {
        name      = "Database__MasterSecret"
        valueFrom = var.rds_master_user_secret_arn
      }
    ] : []
  )
}

resource "aws_ecr_repository" "webapi_gateway" {
  name                 = "${var.name_prefix}-webapi-gateway"
  image_tag_mutability = "IMMUTABLE"

  image_scanning_configuration {
    scan_on_push = true
  }

  encryption_configuration {
    encryption_type = "KMS"
    kms_key         = var.kms_key_arn
  }

  tags = {
    Name = "${var.name_prefix}-webapi-gateway"
  }
}

resource "aws_ecr_repository" "gameserver_host" {
  name                 = "${var.name_prefix}-gameserver-host"
  image_tag_mutability = "IMMUTABLE"

  image_scanning_configuration {
    scan_on_push = true
  }

  encryption_configuration {
    encryption_type = "KMS"
    kms_key         = var.kms_key_arn
  }

  tags = {
    Name = "${var.name_prefix}-gameserver-host"
  }
}

resource "aws_ecr_lifecycle_policy" "repositories" {
  for_each = {
    webapi     = aws_ecr_repository.webapi_gateway.name
    gameserver = aws_ecr_repository.gameserver_host.name
  }

  repository = each.value

  policy = jsonencode({
    rules = [
      {
        rulePriority = 1
        description  = "Retain last 15 immutable images"
        selection = {
          tagStatus   = "any"
          countType   = "imageCountMoreThan"
          countNumber = 15
        }
        action = {
          type = "expire"
        }
      }
    ]
  })
}

resource "aws_cloudwatch_log_group" "webapi_gateway" {
  name              = "/ecs/${var.name_prefix}-webapi-gateway"
  retention_in_days = var.log_retention_days
  kms_key_id        = var.kms_key_arn
}

resource "aws_cloudwatch_log_group" "gameserver_host" {
  name              = "/gamelift/${var.name_prefix}-gameserver-host"
  retention_in_days = var.log_retention_days
  kms_key_id        = var.kms_key_arn
}

resource "aws_ecs_cluster" "this" {
  name = "${var.name_prefix}-cluster"

  setting {
    name  = "containerInsights"
    value = "enabled"
  }

  tags = {
    Name = "${var.name_prefix}-cluster"
  }
}

data "aws_iam_policy_document" "ecs_assume" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["ecs-tasks.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "ecs_task_execution" {
  name               = "${var.name_prefix}-ecs-exec-role"
  assume_role_policy = data.aws_iam_policy_document.ecs_assume.json
}

resource "aws_iam_role_policy_attachment" "ecs_task_execution_base" {
  role       = aws_iam_role.ecs_task_execution.name
  policy_arn = "arn:aws:iam::aws:policy/service-role/AmazonECSTaskExecutionRolePolicy"
}

data "aws_iam_policy_document" "ecs_secrets_access" {
  statement {
    sid       = "ReadPlatformSecrets"
    effect    = "Allow"
    actions   = ["secretsmanager:GetSecretValue"]
    resources = local.secret_arns
  }

  statement {
    sid       = "DecryptPlatformKms"
    effect    = "Allow"
    actions   = ["kms:Decrypt"]
    resources = [var.kms_key_arn]
  }
}

resource "aws_iam_role_policy" "ecs_task_execution_secrets" {
  name   = "${var.name_prefix}-ecs-secrets-policy"
  role   = aws_iam_role.ecs_task_execution.id
  policy = data.aws_iam_policy_document.ecs_secrets_access.json
}

resource "aws_iam_role" "ecs_task" {
  name               = "${var.name_prefix}-ecs-task-role"
  assume_role_policy = data.aws_iam_policy_document.ecs_assume.json
}

data "aws_iam_policy_document" "ecs_task_runtime" {
  statement {
    sid     = "AvatarsBucketAccess"
    effect  = "Allow"
    actions = [
      "s3:GetObject",
      "s3:PutObject",
      "s3:DeleteObject"
    ]
    resources = ["${var.avatars_bucket_arn}/*"]
  }

  statement {
    sid     = "GameLiftSessionOrchestration"
    effect  = "Allow"
    actions = [
      "gamelift:CreateGameSession",
      "gamelift:CreatePlayerSession",
      "gamelift:DescribeGameSessions",
      "gamelift:SearchGameSessions"
    ]
    resources = ["*"]
  }
}

resource "aws_iam_role_policy" "ecs_task_runtime" {
  name   = "${var.name_prefix}-ecs-task-runtime-policy"
  role   = aws_iam_role.ecs_task.id
  policy = data.aws_iam_policy_document.ecs_task_runtime.json
}

resource "aws_lb" "webapi" {
  name                       = "${var.name_prefix}-api-alb"
  internal                   = false
  load_balancer_type         = "application"
  security_groups            = [var.alb_security_group_id]
  subnets                    = var.public_subnet_ids
  drop_invalid_header_fields = true

  tags = {
    Name = "${var.name_prefix}-api-alb"
  }
}

resource "aws_lb_target_group" "webapi" {
  name        = "${var.name_prefix}-api-tg"
  port        = 8080
  protocol    = "HTTP"
  target_type = "ip"
  vpc_id      = var.vpc_id

  health_check {
    enabled             = true
    path                = "/health/live"
    healthy_threshold   = 2
    unhealthy_threshold = 3
    interval            = 30
    timeout             = 5
    matcher             = "200"
  }

  tags = {
    Name = "${var.name_prefix}-api-tg"
  }
}

resource "aws_lb_listener" "http_forward" {
  count = var.acm_certificate_arn == null ? 1 : 0

  load_balancer_arn = aws_lb.webapi.arn
  port              = 80
  protocol          = "HTTP"

  default_action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.webapi.arn
  }
}

resource "aws_lb_listener" "http_redirect" {
  count = var.acm_certificate_arn != null ? 1 : 0

  load_balancer_arn = aws_lb.webapi.arn
  port              = 80
  protocol          = "HTTP"

  default_action {
    type = "redirect"

    redirect {
      port        = "443"
      protocol    = "HTTPS"
      status_code = "HTTP_301"
    }
  }
}

resource "aws_lb_listener" "https" {
  count = var.acm_certificate_arn != null ? 1 : 0

  load_balancer_arn = aws_lb.webapi.arn
  port              = 443
  protocol          = "HTTPS"
  ssl_policy        = "ELBSecurityPolicy-TLS13-1-2-2021-06"
  certificate_arn   = var.acm_certificate_arn

  default_action {
    type             = "forward"
    target_group_arn = aws_lb_target_group.webapi.arn
  }
}

resource "aws_ecs_task_definition" "webapi" {
  family                   = "${var.name_prefix}-webapi-gateway"
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = tostring(var.api_cpu)
  memory                   = tostring(var.api_memory)
  execution_role_arn       = aws_iam_role.ecs_task_execution.arn
  task_role_arn            = aws_iam_role.ecs_task.arn

  container_definitions = jsonencode([
    {
      name         = "webapi-gateway"
      image        = "${aws_ecr_repository.webapi_gateway.repository_url}:${var.webapi_image_tag}"
      essential    = true
      portMappings = [
        {
          containerPort = 8080
          hostPort      = 8080
          protocol      = "tcp"
        }
      ]
      environment = [
        {
          name  = "ASPNETCORE_ENVIRONMENT"
          value = "Staging"
        },
        {
          name  = "ASPNETCORE_URLS"
          value = "http://+:8080"
        },
        {
          name  = "Database__Endpoint"
          value = var.rds_endpoint
        },
        {
          name  = "Redis__Endpoint"
          value = var.redis_endpoint
        }
      ]
      secrets          = local.container_secrets
      logConfiguration = {
        logDriver = "awslogs"
        options = {
          "awslogs-group"         = aws_cloudwatch_log_group.webapi_gateway.name
          "awslogs-region"        = var.aws_region
          "awslogs-stream-prefix" = "ecs"
        }
      }
    }
  ])

  tags = {
    Name = "${var.name_prefix}-webapi-gateway"
  }
}

resource "aws_ecs_service" "webapi" {
  name            = "${var.name_prefix}-webapi-service"
  cluster         = aws_ecs_cluster.this.id
  task_definition = aws_ecs_task_definition.webapi.arn
  desired_count   = var.api_desired_count
  launch_type     = "FARGATE"

  network_configuration {
    subnets          = var.private_subnet_ids
    security_groups  = [var.ecs_api_security_group_id]
    assign_public_ip = false
  }

  load_balancer {
    target_group_arn = aws_lb_target_group.webapi.arn
    container_name   = "webapi-gateway"
    container_port   = 8080
  }

  lifecycle {
    ignore_changes = [desired_count]
  }
}

data "aws_iam_policy_document" "gamelift_assume" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["gamelift.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "gamelift_fleet" {
  name               = "${var.name_prefix}-gamelift-fleet-role"
  assume_role_policy = data.aws_iam_policy_document.gamelift_assume.json
}

data "aws_iam_policy_document" "gamelift_fleet" {
  statement {
    sid       = "EcrAuth"
    effect    = "Allow"
    actions   = ["ecr:GetAuthorizationToken"]
    resources = ["*"]
  }

  statement {
    sid     = "EcrPullGameServer"
    effect  = "Allow"
    actions = [
      "ecr:BatchCheckLayerAvailability",
      "ecr:GetDownloadUrlForLayer",
      "ecr:BatchGetImage"
    ]
    resources = [aws_ecr_repository.gameserver_host.arn]
  }

  statement {
    sid     = "CloudWatchLogsWrite"
    effect  = "Allow"
    actions = [
      "logs:CreateLogGroup",
      "logs:CreateLogStream",
      "logs:PutLogEvents",
      "logs:DescribeLogStreams"
    ]
    resources = ["${aws_cloudwatch_log_group.gameserver_host.arn}:*"]
  }
}

resource "aws_iam_role_policy" "gamelift_fleet" {
  name   = "${var.name_prefix}-gamelift-fleet-policy"
  role   = aws_iam_role.gamelift_fleet.id
  policy = data.aws_iam_policy_document.gamelift_fleet.json
}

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
