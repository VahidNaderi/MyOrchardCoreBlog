# Weblog — Disaster recovery and operations runbook

Revision: 2026-12-05 | Status: draft, pending full recovery drill

## 1. Scope and recovery objectives

Recover vahidnaderi.com after a bad deployment, database corruption, or complete EC2 loss. The strategy is rebuild and restore, not high availability. Target RPO: 24 hours if daily backups succeed; target RTO: 2–4 hours (planning estimate, not measured). No point-in-time database recovery is configured. A regional outage or AWS account compromise is not covered by the current same-region, same-account backups.

## 2. Infrastructure inventory

| Component | Configuration |
|---|---|
| Repository | https://github.com/VahidNaderi/MyOrchardCoreBlog |
| Application | Orchard Core 3.0.1, ASP.NET Core 10, Cms.Web.dll; VahidBlogTheme and Vnblog.Commenting |
| AWS | eu-central-1; Ubuntu 24.04 x86_64; t3.small; 30 GiB encrypted gp3 (original design) |
| Access | Systems Manager Session Manager; public TCP 80/443 only |
| Instance role | WeblogEc2Role |
| Deployment role | WeblogGitHubDeploymentRole (GitHub OIDC, production environment) |
| Database | PostgreSQL 16, weblog, owner weblog_app, loopback only |
| Application service | weblog.service; user/group weblog; 127.0.0.1:5000 |
| Releases | /var/www/orchard/releases; current symlink |
| Persistent data | /var/www/orchard/shared/App_Data |
| Sitemap cache | /var/www/orchard/shared/sm-cache, linked from wwwroot/Default/sm-cache |
| Deployment S3 | vnblog-deployments-090536882731/releases/ |
| Backup S3 | vnblog-backups-090536882731/daily/ and monthly/ |
| TLS | Nginx, Certbot webroot /var/www/letsencrypt |
| Alerts | SNS weblog-production-alerts; CloudWatch; external uptime monitor |
| Email | SES Frankfurt; verification/workflow status to be confirmed |

Record privately: instance ID, Elastic IP allocation ID and address, VPC/subnet/security group IDs, DNS provider account, AWS account recovery/MFA information, backup timestamps, last known-good Git commit, database password location and SES credential location. Do not commit credentials, private keys, tenant settings or database dumps to GitHub.

## 3. Incident triage

1. Record incident start time; pause deployment workflow and backup timer if they could interfere with recovery. Wait for in-flight jobs to finish or safely stop them. Preserve evidence and the existing EBS volume if possible.
2. Check external site, AWS status, instance status and SSM access. If reachable:

```bash
sudo systemctl status weblog nginx postgresql --no-pager
sudo journalctl -u weblog -n 100 --no-pager
sudo tail -n 50 /var/log/nginx/weblog-error.log
df -h /; free -h
sudo ss -lntp
curl -fsS http://127.0.0.1:5000/ -o /dev/null
```

3. If only application code failed, use section 4. If data is corrupt, use section 6 on an isolated replacement database or instance. If instance is lost, use sections 5–9. For suspected compromise, isolate the server, preserve evidence, rotate credentials and rebuild from trusted code and a known-clean backup; do not blindly restore compromised configuration.

## 4. Application-only rollback

Use SSM. Ensure no deployment or backup is running. Select a known-good release, verify all three assemblies exist and the sitemap cache link is correct. Code rollback does not reverse database migrations; confirm schema compatibility first.

```bash
sudo bash
set -e
exec 9>/run/lock/weblog-deploy.lock
flock -n 9
ROOT=/var/www/orchard
readlink -f "$ROOT/current"
ls -lt "$ROOT/releases"
# Replace with the verified previous release ID:
TARGET="$ROOT/releases/REPLACE_WITH_RELEASE_ID"
test -f "$TARGET/Cms.Web.dll"
test -f "$TARGET/Vnblog.Commenting.dll"
test -f "$TARGET/VahidBlogTheme.dll"
ln -sfn "$TARGET" "$ROOT/current.next"
mv -Tf "$ROOT/current.next" "$ROOT/current"
systemctl restart weblog
for i in $(seq 1 24); do
  if curl -fsS --max-time 5 http://127.0.0.1:5000/ -o /dev/null; then break; fi
  sleep 5
done
curl -fsS http://127.0.0.1:5000/ -o /dev/null
exit
```

Verify public content and logs. Fix or revert the faulty Git commit before resuming CD.

## 5. Rebuild EC2

Launch replacement Ubuntu 24.04 x86_64 in Frankfurt, with sufficient encrypted gp3 storage, outbound internet or appropriate endpoints, WeblogEc2Role instance profile, and SSM connectivity. Initially restrict public access; do not move the production Elastic IP until validation. Preserve the old instance/volume when possible. Install PostgreSQL 16, Nginx, Certbot, AWS CLI v2, and ASP.NET Core 10 runtime using supported Ubuntu/Microsoft repositories and official AWS installation instructions. Confirm versions using `psql --version`, `dotnet --list-runtimes`, `aws --version`, `nginx -v`. Ensure SSM Agent is running.

```bash
sudo groupadd --system weblog # only if group absent
sudo useradd --system --gid weblog --no-create-home --shell /usr/sbin/nologin weblog # only if user absent
sudo install -d -o root -g weblog -m 750 /var/www/orchard /var/www/orchard/releases /var/www/orchard/shared
sudo install -d -o weblog -g weblog -m 700 /var/www/orchard/shared/App_Data
sudo install -d -o weblog -g weblog -m 750 /var/www/orchard/shared/sm-cache
sudo install -d -o root -g root -m 755 /opt/weblog/scripts
sudo -u postgres psql
```

In psql (fresh instance only):

```sql
CREATE ROLE weblog_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE;
\password weblog_app
CREATE DATABASE weblog OWNER weblog_app;
\q
```

Use a new strong password stored securely. Confirm local password authentication and loopback binding.

Create `/etc/systemd/system/weblog.service`:

```ini
[Unit]
Description=Weblog Orchard Core
After=network.target postgresql.service
[Service]
Type=simple
User=weblog
Group=weblog
WorkingDirectory=/var/www/orchard/current
ExecStart=/usr/bin/dotnet /var/www/orchard/current/Cms.Web.dll
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=http://127.0.0.1:5000
Environment=ORCHARD_APP_DATA=/var/www/orchard/shared/App_Data
Environment=DOTNET_CLI_TELEMETRY_OPTOUT=1
Restart=on-failure
RestartSec=5
TimeoutStopSec=30
KillSignal=SIGINT
NoNewPrivileges=true
PrivateTmp=true
ProtectSystem=full
ProtectHome=true
UMask=0027
[Install]
WantedBy=multi-user.target
```

`sudo systemctl daemon-reload && sudo systemctl enable weblog` (do not start yet).

## 6. Restore data

Choose a known-good complete backup prefix in S3 containing `weblog.dump`, `orchard-data.tar.gz`, `SHA256SUMS`. Use all three from the same timestamp. If corruption occurred earlier, choose an older recovery point. Use a privileged operator to download, or temporarily grant the replacement EC2 role `s3:GetObject` on only the selected backup prefix (and `s3:GetObjectVersion` if restoring specific historical versions). The regular backup role is intentionally write-only. Revoke temporary access after recovery.

```bash
mkdir -m 700 "$HOME/weblog-recovery"
cd "$HOME/weblog-recovery"
umask 077
PREFIX='daily/REPLACE_WITH_BACKUP_TIMESTAMP'
for f in weblog.dump orchard-data.tar.gz SHA256SUMS; do
  aws s3 cp "s3://vnblog-backups-090536882731/$PREFIX/$f" "$f" --region eu-central-1 || break
done
sha256sum -c SHA256SUMS
pg_restore --list weblog.dump
tar -tzf orchard-data.tar.gz
```

Stop if any download, checksum or archive inspection fails. Inspect tar paths for unexpected absolute paths or traversal. Restore only trusted archives. Stop Orchard, disable backup scheduling and ensure no deployment can start it. The following assumes an empty replacement database and empty App_Data; do not run against existing live data.

```bash
sudo systemctl stop weblog
psql -h 127.0.0.1 -U weblog_app -d weblog -W -c '\dt'
pg_restore -h 127.0.0.1 -U weblog_app -d weblog -W \
  --no-owner --no-privileges --single-transaction --exit-on-error weblog.dump
sudo tar -xzf orchard-data.tar.gz -C /var/www/orchard/shared/App_Data \
  --no-same-owner --no-same-permissions
sudo chown -R weblog:weblog /var/www/orchard/shared/App_Data
sudo find /var/www/orchard/shared/App_Data -type d -exec chmod 700 {} +
sudo find /var/www/orchard/shared/App_Data -type f -exec chmod 600 {} +
```

Edit the existing tenant connection string in App_Data/Sites/Default/appsettings.json (or its actual configured location) to use Host=127.0.0.1;Port=5432;Database=weblog;Username=weblog_app;Password=NEW_PASSWORD. Preserve provider, prefix, schema and other settings. Preserve data protection keys; verify they are usable. Recheck file ownership/mode after editing. Disable outbound email in isolated drills to avoid sending real notifications.

## 7. Restore application release and CD

Select a release compatible with the restored database. Use the retained S3 deployment archive and corresponding trusted deploy script, or build the matching Git revision with .NET 10 (`dotnet publish Cms.Web/Cms.Web.csproj -c Release -o publish`). Verify all three DLLs and exclude App_Data. The existing deploy.sh expects release ID `<40-hex-commit>-<run-id>-<attempt>` and an archive path. Run as root only after reviewing the script and restoring data:

```bash
sudo /bin/bash /path/to/verified-deploy.sh RELEASE_ID /path/to/release.tar.gz
```

The script must create the tenant sitemap cache link, apply root:weblog read-only release permissions, activate current, start the service and check health. If old S3 artifacts expired (30-day policy), rebuild from the corresponding Git commit. Preserve exact deployed commit information for future backups.

Update GitHub production environment variable `EC2_INSTANCE_ID` and the instance ARN in WeblogGitHubDeploymentRole's `ssm:SendCommand` policy. Preserve the GitHub OIDC trust restricted to the production environment, main branch protection and S3 deployment prefix permissions. Keep CD paused until the replacement is validated. Do not allow old and replacement instances to accept concurrent writes.

## 8. Restore Nginx and TLS

Restore the saved production Nginx configuration (see section 10). Before TLS exists use a temporary HTTP server with localhost-only proxy access and public ACME challenge location. Disable default site if necessary. Verify `nginx -t` and reload. Preview via SSM port forwarding to port 80. Check real blog rather than setup screen.

For final cutover, reassociate the existing Elastic IP to the replacement instance (same region/network border group); if IP changes, update apex A and www records, remove stale AAAA records, preserve unrelated MX/DKIM records. Keep public app restricted while issuing TLS. Use saved TLS files only if securely preserved and trusted; otherwise issue a new certificate:

```bash
sudo mkdir -p /var/www/letsencrypt/.well-known/acme-challenge
sudo certbot certonly --webroot -w /var/www/letsencrypt -d vahidnaderi.com -d www.vahidnaderi.com
```

Both hostnames must resolve to this server for HTTP-01. Install final Nginx config using actual certificate paths, HTTP to HTTPS and www to apex redirects, proxy to 127.0.0.1:5000, overwrite forwarded IP/proto headers, preserve security headers, /rss redirect and ACME exception. Use HTTP/2 syntax compatible with installed Nginx. Remove temporary access restrictions only when ready.

```bash
sudo nginx -t && sudo systemctl reload nginx
sudo systemctl enable --now certbot.timer
sudo certbot renew --dry-run
```

Restore Certbot deploy hook that validates Nginx config and reloads Nginx after renewal. Do not repeatedly request certificates during practice drills; use isolated hostnames or staging validation.

## 9. Restore operations and acceptance tests

Restore reviewed backup.sh (Bash, health check, deployment lock), backup service and timer (03:00 Europe/Berlin), notification script/template and OnFailure drop-in, CloudWatch Agent config, security update settings, and Certbot deploy hook. Restore root ownership/executable modes for scripts. Update CloudWatch alarms to new instance ID and metric dimensions. Confirm SNS subscription and external monitoring. Recheck SES settings if enabled. Confirm a fresh complete backup and test restoration before retiring old resources.

- [ ] Homepage and representative English/Persian posts render over HTTPS.
- [ ] HTTP and www redirects, TLS certificate and renewal work.
- [ ] Administrator login, media, theme, favicon and social image work.
- [ ] Comment creation/moderation, antiforgery and rate limiter work.
- [ ] Sitemap, robots.txt and RSS return valid content; no stale URLs.
- [ ] PostgreSQL and Kestrel are loopback-only; SSM works; no public SSH.
- [ ] CI/CD works against the new instance; rollback tested with compatible code.
- [ ] Backup timer, fresh checksum manifest, restore test and alert delivery verified.
- [ ] Remove temporary restore permissions and sensitive staging files.
- [ ] Resume traffic/deployments and record recovery duration and data loss.

## 10. Critical gap: preserve infrastructure configuration now

Current daily backups contain the database and App_Data, not the complete operating system or configuration. Save sanitized copies of the following into a repository `ops/` directory, or encrypted private storage if sensitive. Compare with the actual server, not just historical examples.

- `/etc/nginx/sites-available/weblog`, relevant nginx.conf changes and RSS route.
- `/etc/systemd/system/weblog.service`, weblog-backup.service, weblog-backup.timer, weblog-notify@.service and backup service drop-ins.
- `/opt/weblog/scripts/backup.sh`, notify-failure.sh.
- `/etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh` (not private keys).
- `/opt/aws/amazon-cloudwatch-agent/etc/weblog-config.json`, PostgreSQL configuration overrides, unattended-upgrade overrides.
- IAM policies, OIDC trust, S3 lifecycle settings, security group rules, alarm definitions, DNS record inventory and GitHub environment variable names.

Record deployed commit in each new backup manifest or metadata file. Consider an encrypted AMI/EBS snapshot as an additional faster recovery option, not a substitute for application-consistent backups. Consider separate-account/off-region immutable backups if account compromise or regional failure needs coverage. Existing versioning alone does not provide immutability.

## 11. Recovery drill

Perform first drill on an isolated replacement or local Docker PostgreSQL and separate Orchard App_Data. Validate checksums, restore both archives and run matching application code. Prevent public traffic, real email and writes to production. Never move production EIP in a drill. Record backup timestamp, commit, start/end times, errors, checks passed, measured RTO and RPO. Repeat quarterly and after major platform changes. A successful pg_restore alone is not a full application recovery test.

## References

- AWS instance recovery: https://docs.aws.amazon.com/AWSEC2/latest/UserGuide/ec2-instance-recover.html
- AWS CLI installation: https://docs.aws.amazon.com/cli/latest/userguide/getting-started-install.html
- PostgreSQL restore: https://www.postgresql.org/docs/16/app-pgrestore.html
- Certbot: https://certbot.eff.org/instructions

## Verification status

Prepared from the project conversation and known deployment design, not a live inspection of AWS, GitHub or EC2. Actual service files, DNS, versions, IAM resources, current backup success and full restore results must be confirmed. RTO is untested. No credentials are included. Keep this document updated after infrastructure changes.
