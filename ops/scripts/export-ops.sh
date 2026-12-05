#!/bin/bash

set -Eeuo pipefail
umask 077

BUCKET="BACKUP_BUCKET"
REGION="eu-central-1"

STAMP="$(date -u +%Y-%m-%d_%H-%M-%S)"
WORK_DIR="$(mktemp -d)"
OPS="$WORK_DIR/ops"

ARCHIVE="weblog-ops-$STAMP.tar.gz"

trap 'rm -rf -- "$WORK_DIR"' EXIT

mkdir -p "$OPS"/{nginx,systemd,scripts,cloudwatch,security,inventory}

copy_config() {
    local source="$1"
    local destination="$2"

    if [[ -f "$source" ]]; then
        install -D -m 600 "$source" "$destination"
        echo "Exported: $source"
    else
        echo "WARNING: Not found: $source"
    fi
}

echo "Exporting Nginx configuration..."

copy_config \
    /etc/nginx/sites-available/weblog \
    "$OPS/nginx/weblog.conf"

copy_config \
    /etc/nginx/nginx.conf \
    "$OPS/nginx/nginx.conf"

echo "Exporting systemd configuration..."

for unit in \
    weblog.service \
    weblog-backup.service \
    weblog-backup.timer \
    weblog-notify@.service
do
    copy_config \
        "/etc/systemd/system/$unit" \
        "$OPS/systemd/$unit"
done

echo "Exporting systemd overrides..."

for unit in weblog.service weblog-backup.service; do
    for config in /etc/systemd/system/"$unit".d/*.conf; do
        if [[ -f "$config" ]]; then
            copy_config \
                "$config" \
                "$OPS/systemd/$unit.d/$(basename "$config")"
        fi
    done
done

echo "Exporting operational scripts..."

for script in backup.sh notify-failure.sh export-ops.sh; do
    copy_config \
        "/opt/weblog/scripts/$script" \
        "$OPS/scripts/$script"
done

copy_config \
    /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh \
    "$OPS/scripts/reload-nginx.sh"

echo "Exporting CloudWatch configuration..."

copy_config \
    /opt/aws/amazon-cloudwatch-agent/etc/weblog-config.json \
    "$OPS/cloudwatch/weblog-config.json"

echo "Exporting security configuration..."

copy_config \
    /etc/apt/apt.conf.d/52weblog-unattended-upgrades \
    "$OPS/security/52weblog-unattended-upgrades"

copy_config \
    /etc/apt/apt.conf.d/20auto-upgrades \
    "$OPS/security/20auto-upgrades"

echo "Generating infrastructure inventory..."

cp /etc/os-release "$OPS/inventory/os-release.txt"

dotnet --list-runtimes \
    > "$OPS/inventory/dotnet-runtimes.txt"

dpkg-query -W \
    -f='${Package}\t${Version}\n' \
    > "$OPS/inventory/installed-packages.txt"

readlink -f /var/www/orchard/current \
    > "$OPS/inventory/active-release.txt"

systemctl list-timers --all --no-pager \
    > "$OPS/inventory/systemd-timers.txt"

echo "Creating archive..."

tar -czf "$WORK_DIR/$ARCHIVE" \
    -C "$WORK_DIR" ops

echo "Archive contents:"

tar -tzf "$WORK_DIR/$ARCHIVE"

echo "Uploading to private S3 storage..."

/usr/local/bin/aws s3 cp \
    "$WORK_DIR/$ARCHIVE" \
    "s3://$BUCKET/ops-export/$ARCHIVE" \
    --region "$REGION" \
    --only-show-errors

echo "Infrastructure export completed."
echo "S3 object: ops-export/$ARCHIVE"
