#!/usr/bin/env bash

set -Eeuo pipefail
umask 077

export TZ=Europe/Berlin

BUCKET="BACKUP_BUCKET"
REGION="eu-central-1"

DB_NAME="vnblog"
SERVICE="weblog"

APP_DATA="/var/www/orchard/shared/App_Data"

STAMP="$(date +%Y-%m-%d_%H-%M-%S)"
DAY="$(date +%d)"
MONTH="$(date +%Y-%m)"

AWS="/usr/local/bin/aws"

wait_for_health() {
    local attempt

    for attempt in $(seq 1 24); do
        if systemctl is-active --quiet "$SERVICE" &&
           curl --fail --silent \
                --max-time 5 \
                http://127.0.0.1:5000/ \
                --output /dev/null; then

            echo "Weblog is healthy."
            return 0
        fi

        echo "Waiting for Weblog ($attempt/24)..."
        sleep 5
    done

    echo "ERROR: Weblog failed its health check."
    return 1
}

# Use the same lock as our deployment script.
exec 9>/run/lock/weblog-deploy.lock
flock -w 300 9

WORK_DIR="$(mktemp -d)"
SERVICE_STOPPED=false

cleanup() {
    local status=$?

    if [[ "$SERVICE_STOPPED" == true ]]; then
        systemctl start "$SERVICE" || status=1
    fi

    rm -rf "$WORK_DIR"

    if [[ "$status" -ne 0 ]]; then
        echo "ERROR: Backup failed."
    fi

    exit "$status"
}

trap cleanup EXIT

echo "Starting Weblog backup: $STAMP"

# Briefly stop Orchard so that the database and
# persistent files represent the same application state.
if systemctl is-active --quiet "$SERVICE"; then
    SERVICE_STOPPED=true
    systemctl stop "$SERVICE"
fi

echo "Backing up PostgreSQL..."

sudo -u postgres pg_dump \
    --dbname="$DB_NAME" \
    --format=custom \
    --no-owner \
    --no-privileges \
    > "$WORK_DIR/vnblog.dump"

echo "Backing up Orchard persistent data..."

tar -czf "$WORK_DIR/orchard-data.tar.gz" \
    --exclude='./logs' \
    -C "$APP_DATA" .

# Restart the blog before uploading to S3.
if [[ "$SERVICE_STOPPED" == true ]]; then
    echo "Restarting Weblog..."

    systemctl start "$SERVICE"

    wait_for_health

    SERVICE_STOPPED=false
fi
echo "Validating backup archives..."

pg_restore --list "$WORK_DIR/vnblog.dump" \
    > /dev/null

tar -tzf "$WORK_DIR/orchard-data.tar.gz" \
    > /dev/null

cd "$WORK_DIR"

sha256sum vnblog.dump orchard-data.tar.gz \
    > SHA256SUMS

upload_backup() {
    local prefix="$1"

    "$AWS" s3 cp vnblog.dump \
        "s3://$BUCKET/$prefix/vnblog.dump" \
        --region "$REGION" \
        --only-show-errors

    "$AWS" s3 cp orchard-data.tar.gz \
        "s3://$BUCKET/$prefix/orchard-data.tar.gz" \
        --region "$REGION" \
        --only-show-errors

    # Upload last: indicates both archives were uploaded.
    "$AWS" s3 cp SHA256SUMS \
        "s3://$BUCKET/$prefix/SHA256SUMS" \
        --region "$REGION" \
        --only-show-errors
}

echo "Uploading daily backup..."

upload_backup "daily/$STAMP"

if [[ "$DAY" == "01" ]]; then
    echo "Uploading monthly backup..."
    upload_backup "monthly/$MONTH/$STAMP"
fi

echo "Weblog backup completed successfully."
