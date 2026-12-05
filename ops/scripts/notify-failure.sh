#!/bin/bash

set -Eeuo pipefail

UNIT="${1:?Systemd unit is required}"
REGION="eu-central-1"

TOPIC_ARN="arn:aws:sns:eu-central-1:[ACCOUNT_ID]:weblog-production-alerts"

MESSAGE=$(cat <<EOF
A production systemd service has failed.

Host: $(hostname)
Service: $UNIT
Time: $(date --iso-8601=seconds)

Connect using AWS Session Manager and run:

sudo journalctl -u $UNIT -n 100 --no-pager
EOF
)

/usr/local/bin/aws sns publish \
    --topic-arn "$TOPIC_ARN" \
    --subject "Weblog production service failure" \
    --message "$MESSAGE" \
    --region "$REGION"
