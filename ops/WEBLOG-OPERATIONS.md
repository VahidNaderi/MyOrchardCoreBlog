# Weblog — milestone & operations quick reference

**Milestone: 2026-12-06** | [vahidnaderi.com](https://vahidnaderi.com) | [Source repository](https://github.com/VahidNaderi/MyOrchardCoreBlog)

## What we achieved

- Migrated Orchard Core 2.1.7 on Windows/IIS/SQL Server to Orchard Core 3.0.1, .NET 10, Ubuntu and PostgreSQL 16; imported existing articles, blogs, taxonomies and media while preserving URLs.
- Built `VahidBlogTheme` (responsive layout, social links, RSS and branding) and `Vnblog.Commenting` (moderation, input protection, per-IP rate limiting and SES email notifications through Orchard Workflows).
- Established AWS hosting, HTTPS, GitHub Actions CI/CD with OIDC, versioned releases, health checks, rollback and release cleanup.
- Implemented S3 database/media backups, systemd scheduling, monitoring and alerting; prepared recovery documentation, configuration export and server bootstrap scripts.
- Configured SEO, sitemap, RSS and social previews; reviewed performance and security. Google Analytics 4 selected; consent-aware integration and privacy policy prepared, live tracking not confirmed.

## Stack & locations

| Tool / component | Purpose / location |
|---|---|
| Orchard Core / ASP.NET Core | `Cms.Web/Cms.Web.csproj`, `Cms.Web.dll` |
| Liquid / Razor / YesSql | Theme, content rendering and comment persistence |
| PostgreSQL 16 | Local Docker Compose (`postgres`); production native service, `weblog` DB, `weblog_app` role |
| AWS EC2 / EBS / Elastic IP | Frankfurt (`eu-central-1`), Ubuntu 24.04 x64, t3.small, encrypted 30 GiB gp3 (original design) |
| AWS SSM / IAM / OIDC | Session Manager (no public SSH); `WeblogEc2Role`, `WeblogGitHubDeploymentRole` |
| GitHub Actions / S3 | `.github/workflows/ci.yml`, `cd.yml`, `scripts/deploy.sh`; deployment bucket `releases/` |
| systemd / Kestrel | `weblog.service`, user `weblog`, HTTP `127.0.0.1:5000` |
| Nginx / Certbot | `/etc/nginx/sites-available/weblog`, `/etc/nginx/nginx.conf`; public 80/443; ACME webroot `/var/www/letsencrypt` |
| S3 / pg_dump / tar | Private backup bucket, `daily/`, `monthly/`; SHA-256 checksums |
| CloudWatch / SNS / UptimeRobot | Resource metrics, failure alerts and public uptime monitoring |
| Amazon SES | Frankfurt SMTP, port 587 STARTTLS; Orchard email/workflow |
| Search Console / GA4 | Search indexing and consent-based audience analytics |

## External tools
https://securityheaders.com/
https://pagespeed.web.dev/
https://www.bing.com/webmasters
https://www.linkedin.com/post-inspector

## Production layout

```text
/var/www/orchard/
  current -> releases/<commit>-<run>-<attempt>
  releases/                     # read-only to weblog; retain five + protected releases
  shared/App_Data/              # persistent tenant settings, media and keys
  shared/sm-cache/              # generated sitemap cache (writable)
# Each release: wwwroot/Default/sm-cache -> shared/sm-cache
/opt/weblog/scripts/            # backup.sh, notify-failure.sh, export-ops.sh
/etc/systemd/system/            # weblog.service, weblog-backup.service/.timer, weblog-notify@.service
/var/log/nginx/                 # weblog-access.log, weblog-error.log
```

Keep actual AWS resource IDs, bucket names, credentials and recovery access details in a private inventory; do not commit secrets or production data to the public repository.

## Debugging & maintenance commands

Run Linux commands through AWS Session Manager unless stated otherwise.

| Task | Command |
|---|---|
| Application status | `sudo systemctl status weblog --no-pager -l` |
| Application logs | `sudo journalctl -u weblog -n 100 --no-pager` or `sudo journalctl -u weblog -f` |
| Restart application | `sudo systemctl restart weblog` (wait for health check) |
| Kestrel health | `curl -fsS --max-time 10 http://127.0.0.1:5000/ -o /dev/null` |
| Local HTTPS proxy | `curl -I --resolve vahidnaderi.com:443:127.0.0.1 https://vahidnaderi.com/` |
| Public HTTP/TLS | `curl -I https://vahidnaderi.com/` |
| Nginx config / reload | `sudo nginx -t && sudo systemctl reload nginx` |
| Nginx errors | `sudo tail -n 100 /var/log/nginx/weblog-error.log` |
| PostgreSQL | `pg_lsclusters`; `sudo -u postgres pg_isready`; `psql -h 127.0.0.1 -U weblog_app -d weblog -W` |
| Ports / resources | `sudo ss -lntp`; `df -h /`; `free -h` |
| Active release | `readlink -f /var/www/orchard/current` |
| Release sizes | `sudo du -sh /var/www/orchard/releases/*` |
| Cache permissions | `sudo -u weblog test -w /var/www/orchard/current/wwwroot/Default/sm-cache && echo Writable` |
| Backup now | `sudo systemctl start weblog-backup.service` |
| Backup logs | `sudo journalctl -u weblog-backup.service -n 50 --no-pager` |
| Scheduled jobs | `systemctl list-timers --all` |
| Failed units | `systemctl --failed` |
| TLS renewal | `sudo certbot certificates`; `sudo certbot renew --dry-run` |
| DNS | `dig +short vahidnaderi.com A`; `dig +short www.vahidnaderi.com A` |
| CloudWatch agent | `sudo systemctl status amazon-cloudwatch-agent` |
| SMTP connectivity | `openssl s_client -starttls smtp -connect email-smtp.eu-central-1.amazonaws.com:587 -servername email-smtp.eu-central-1.amazonaws.com` |
| AWS identity | `aws sts get-caller-identity` |
| OS / runtime | `sudo apt update`; `apt list --upgradable`; `dotnet --list-runtimes` |

## Common failures

| Symptom | First action |
|---|---|
| 502 / port 5000 refused | Check weblog logs, startup readiness, DB connection and disk space. |
| S3 AccessDenied | Check caller role, exact bucket ARN/prefix and required IAM action. Multipart upload requires `s3:PutObject`. |
| Sitemap access denied | Verify tenant cache symlink and ownership; never make the entire release writable. |
| `[[: not found` | Ensure shebang is first line; execute scripts with `/bin/bash`, not `sh`. |
| Nginx certificate errors | Check semicolons, certificate paths and `nginx -t` before reload. |
| Email failure | Check SES identity/recipient verification, region-specific SMTP credentials, STARTTLS and workflow logs. |
| Missing analytics | Check consent, measurement ID, script loading and GA4 Realtime; never bypass consent. |
| Bad deployment | Inspect GitHub Actions / SSM output; use known-good release only if DB schema is compatible. |

## Upgrading, recovery & moving

- **Upgrade:** On development machine run `dotnet package list Cms.Web.sln --vulnerable --include-transitive` and `dotnet package list Cms.Web.sln --outdated`. Upgrade Orchard packages together; test with an isolated restored DB, back up production, then push to `main`. CI publishes the artifact; CD uploads to S3, invokes SSM and checks health. Code rollback does not undo schema migrations.
- **Backups:** Daily 03:00 Europe/Berlin; daily retention 30 days, monthly 365 days (plus noncurrent versions). Backup briefly stops Orchard and shares the deployment lock. Complete sets contain `weblog.dump`, `orchard-data.tar.gz`, `RELEASE.txt` (newer sets) and `SHA256SUMS` uploaded last. Verify with `sha256sum -c SHA256SUMS`; test restoration separately.
- **Move/rebuild:** Follow [DISASTER-RECOVERY.md](DISASTER-RECOVERY.md). Provision fresh Ubuntu EC2 with SSM, run `sudo /bin/bash ops/bootstrap.sh` from a reviewed checkout **on the new host only**, restore PostgreSQL and App_Data, set new DB credentials, deploy the matching commit, validate privately, then reassociate Elastic IP or update DNS, configure TLS and enable timers. Update GitHub `EC2_INSTANCE_ID`, IAM SendCommand resource, monitoring and private inventory. Never allow a recovery drill to send production email or overwrite production backups.
- **Routine:** Daily automated backups/uptime; weekly dependency checks; monthly costs, disk, pending reboots and independent encrypted backup; quarterly recovery drill. Re-export sanitized `ops/` configuration after infrastructure changes.

See `ops/DISASTER-RECOVERY.md` and `ops/bootstrap.sh` for detailed restoration and provisioning; confirm current settings before executing changes.
