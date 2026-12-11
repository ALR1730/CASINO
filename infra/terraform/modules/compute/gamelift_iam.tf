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
    sid    = "EcrPullGameServer"
    effect = "Allow"
    actions = [
      "ecr:BatchCheckLayerAvailability",
      "ecr:GetDownloadUrlForLayer",
      "ecr:BatchGetImage"
    ]
    resources = [aws_ecr_repository.gameserver_host.arn]
  }

  statement {
    sid    = "CloudWatchLogsWrite"
    effect = "Allow"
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
