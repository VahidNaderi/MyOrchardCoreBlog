# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Personal bilingual (English/Persian) blog at vahidnaderi.com, built on Orchard Core 3.0.1 / .NET 10.

## Commands

```bash
dotnet build Cms.Web.sln
dotnet run --project Cms.Web --launch-profile https   # https://localhost:7014, http://localhost:5257
docker compose up -d                                  # local PostgreSQL 18; needs POSTGRES_PASSWORD in .env
dotnet publish Cms.Web/Cms.Web.csproj -c Release -o ./artifacts/publish
dotnet package list Cms.Web.sln --vulnerable --include-transitive
```

There are no test projects and no linter. CI only builds, publishes and checks that the three assemblies exist, so verify behavior by running the site. `Vnblog.Theme/README.md` has a manual smoke-test list. The build currently emits many NU190x vulnerability warnings from Orchard's transitive packages; these are not caused by your change.

### Local site data

Content, tenant settings and the DB connection live in a gitignored App_Data folder, not in the repo. The default is `Cms.Web/App_Data`; the `ORCHARD_APP_DATA` environment variable points Orchard at another one. The maintainer's machine has two: `Cms.Web/App_Data` (SQL Server) and `Cms.Web/App_Data_Postgres` (PostgreSQL, like production). These hold real credentials and content; don't print or delete them.

## Architecture

- `Cms.Web`: thin host. `Program.cs` calls `AddOrchardCms()` and trusts forwarded headers from loopback only (Nginx). `HomeController` and `ErrorViewModel` are leftover MVC template code with no route or views; features belong in modules.
- `Vnblog.Commenting`: Orchard module for comments. Its markup is styled by the theme's `site.css`.
- `Vnblog.Theme/VahidBlogTheme.csproj`: Liquid theme. The folder and project names differ; asset URLs (`~/VahidBlogTheme/...`) and the CI/CD checks use the **project** name.

Content types such as `Blog` and `BlogPost`, the `main-menu` alias, workflows (including the comment notification email via SES) and the home route come from the Blog recipe and the admin UI, so they exist only in the database. Templates created in the admin UI can override theme files.

Upgrade all `OrchardCore.*` packages together; the version is repeated in all three csproj files.

### Comment flow

Two similarly named parts: `CommentPart` holds a single comment's data on the `Comment` content type; `CommentsPart` is attached to `BlogPost` and displays the list and form.

1. The form in `Views/CommentsPart.cshtml` posts to `/comments/submit`. `CommentRateLimitFilter` allows 3 per minute per IP, in memory, and depends on the forwarded-header setup for the real client IP.
2. `CommentController` checks that the target is a published `BlogPost` with `CommentsPart`, then creates the comment as an unapproved **draft**.
3. `AdminCommentController.Approve` sets `IsApproved` and publishes.
4. `CommentsPartDisplayDriver` queries the YesSql `CommentIndex` and shows only comments that are both approved and published.

`Migrations.cs` has already run in production. Change content definitions or index tables by adding the next `UpdateFromNAsync`, never by editing existing steps. If you add a field to `CommentIndex`, update its migration and `CommentIndexProvider` together.

### Theme

- `Content-BlogPost.liquid` renders shapes by name (`Model.Content.CommentsPart`, `MarkdownBodyPart`, ...) instead of the whole content zone. A new part attached to `BlogPost` won't appear until it is added there.
- `site.js` sets RTL on `[data-auto-direction]` elements when the title contains Persian characters. Check layout changes in both directions and in light and dark mode.
- `analytics.js` loads GA4 only after consent, and exits early unless the hostname is `vahidnaderi.com`, so neither the banner nor tracking works locally. Never bypass consent.

## Deployment

**A push to `main` deploys to production**, unless it touches only `ops/**` or `*.md` files. CI (`ci.yml`) builds the artifact, then `cd.yml` uploads it to S3 and runs `scripts/deploy.sh` on EC2 through SSM. That script switches the `current` symlink, health-checks the site and rolls back on failure. Rollback does not undo database migrations.

- App_Data must never be in the artifact; both CD and `deploy.sh` reject it. Production uses `/var/www/orchard/shared/App_Data`.
- Release directories are read-only to the app. Anything written at runtime must go under `shared/`, as the sitemap cache does through a symlink.
- The assembly names `Cms.Web.dll`, `Vnblog.Commenting.dll` and `VahidBlogTheme.dll` are hardcoded in `ci.yml`, `cd.yml` and `deploy.sh`.

`ops/` contains reference copies of server configuration plus recovery tooling; editing it does not change the server. Start with `ops/WEBLOG-OPERATIONS.md` for production debugging and `ops/DISASTER-RECOVERY.md` for restores. Both still mention PostgreSQL 16 and Ubuntu 24.04, but `ops/inventory/` and `ops/bootstrap.sh` show PostgreSQL 18 and Ubuntu 26.04.

`.gitattributes` forces LF for `.sh`, `.service`, `.timer` and `.conf` files; keep it that way, since they run on Linux.
