#!/bin/bash
# Fresh Ubuntu 26.04 amd64 recovery host only.
set -Eeuo pipefail
umask 027
[[ $EUID == 0 ]] || { echo 'Run with sudo'; exit 1; }
. /etc/os-release
[[ $ID == ubuntu && $VERSION_ID == 26.04 && $(dpkg --print-architecture) == amd64 ]] || { echo 'Ubuntu 26.04 amd64 required'; exit 1; }
ROOT=/var/www/orchard
[[ ! -e $ROOT/current && ! -L $ROOT/current ]] || { echo 'Existing release detected; refusing'; exit 1; }
if [[ -d $ROOT/shared/App_Data && -n $(find "$ROOT/shared/App_Data" -mindepth 1 -print -quit) ]]; then echo 'Existing App_Data detected; refusing'; exit 1; fi
OPS=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
for f in systemd/weblog.service systemd/weblog-backup.service systemd/weblog-backup.timer systemd/weblog-notify@.service scripts/backup.sh scripts/notify-failure.sh scripts/reload-nginx.sh; do
  [[ -f $OPS/$f ]] || { echo "Missing $OPS/$f"; exit 1; }
done
# Never use this script on a running production installation.
if systemctl is-active --quiet weblog.service || systemctl is-active --quiet weblog-backup.timer; then echo 'Existing active units detected; refusing'; exit 1; fi
export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install -y nginx postgresql-18 postgresql-client-18 aspnetcore-runtime-10.0 certbot curl ca-certificates unzip git jq unattended-upgrades
systemctl enable --now postgresql
if [[ $(runuser -u postgres -- psql -XAt -c "SELECT 1 FROM pg_database WHERE datname='weblog'") == 1 ]]; then
  if [[ $(runuser -u postgres -- psql -XAt -d weblog -c "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname NOT IN ('pg_catalog','information_schema') AND n.nspname NOT LIKE 'pg_toast%' AND c.relkind IN ('r','p','v','m','S')") != 0 ]]; then echo 'Existing database objects detected; refusing'; exit 1; fi
fi
getent group weblog >/dev/null || groupadd --system weblog
id weblog >/dev/null 2>&1 || useradd --system --gid weblog --home-dir /nonexistent --shell /usr/sbin/nologin weblog
install -d -o root -g weblog -m 750 "$ROOT" "$ROOT/releases" "$ROOT/shared"
install -d -o weblog -g weblog -m 700 "$ROOT/shared/App_Data"
install -d -o weblog -g weblog -m 750 "$ROOT/shared/sm-cache"
install -d -o root -g root -m 755 /opt/weblog/scripts /var/www/letsencrypt/.well-known/acme-challenge
# AWS CLI installation is deliberately manual: verify the official installer signature.
if [[ ! -x /usr/local/bin/aws ]]; then echo 'Install verified AWS CLI v2 at /usr/local/bin/aws before restoring backups.'; fi
# Create restricted role and empty database only when absent. Set password separately.
if [[ $(runuser -u postgres -- psql -XAt -c "SELECT 1 FROM pg_roles WHERE rolname='weblog_app'") != 1 ]]; then
  runuser -u postgres -- createuser --no-superuser --no-createdb --no-createrole --login weblog_app
fi
if [[ $(runuser -u postgres -- psql -XAt -c "SELECT 1 FROM pg_database WHERE datname='weblog'") != 1 ]]; then
  runuser -u postgres -- createdb --owner=weblog_app weblog
fi
# Install reviewed operational files. Do not start application or backup timer.
for unit in weblog.service weblog-backup.service weblog-backup.timer weblog-notify@.service; do
  install -m 644 "$OPS/systemd/$unit" "/etc/systemd/system/$unit"
done
for unit in weblog.service weblog-backup.service; do
  for file in "$OPS/systemd/$unit.d/"*.conf; do
    [[ -f $file ]] || continue
    install -D -m 644 "$file" "/etc/systemd/system/$unit.d/$(basename "$file")"
  done
done
for script in backup.sh notify-failure.sh; do
  bash -n "$OPS/scripts/$script"
  install -m 700 "$OPS/scripts/$script" "/opt/weblog/scripts/$script"
done
install -D -m 755 "$OPS/scripts/reload-nginx.sh" /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
printf 'Unattended-Upgrade::Automatic-Reboot "false";\n' > /etc/apt/apt.conf.d/52weblog-unattended-upgrades
# Recovery-only HTTP configuration; production TLS config requires certificates first.
cat > /etc/nginx/sites-available/weblog <<'NGINX'
server {
    listen 80 default_server;
    listen [::]:80 default_server;
    server_name vahidnaderi.com www.vahidnaderi.com;
    client_max_body_size 50M;
    location ^~ /.well-known/acme-challenge/ {
        root /var/www/letsencrypt;
        try_files $uri =404;
    }
    location / {
        allow 127.0.0.1;
        allow ::1;
        deny all;
        proxy_pass http://127.0.0.1:5000;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $remote_addr;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
}
NGINX
rm -f /etc/nginx/sites-enabled/default
ln -sfn /etc/nginx/sites-available/weblog /etc/nginx/sites-enabled/weblog
nginx -t
systemctl enable --now nginx
systemctl reload nginx
systemctl daemon-reload
systemctl enable weblog.service
# Do not enable the backup timer until restoration and validation are complete.
pg_lsclusters
dotnet --list-runtimes
printf '\nBootstrap complete. Set database password via sudo -u postgres psql, then \\password weblog_app. Restore data and deploy matching release before starting Orchard.\n'
