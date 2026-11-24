# Swatantra Telangana News Portal — .NET 10 + MySQL / SQL Server + DevOps

This project packages the supplied Swatantra Telangana HTML/banner design with an ASP.NET Core API, database-backed news workflow, JWT authentication, role checks, reporter submissions, editorial review, district/category seed data, image upload endpoint, and container/CI deployment files.

## Technology

- ASP.NET Core / C# on .NET 10
- Entity Framework Core 10
- MySQL 8.4 (Pomelo provider) **or** Microsoft SQL Server 2022 (EF Core SQL Server provider)
- HTML/CSS/JavaScript frontend served by ASP.NET Core
- JWT authentication; Admin, Editor and Reporter roles
- Docker, Docker Compose, Caddy reverse proxy with automatic HTTPS
- GitHub Actions CI build/publish/container-image validation

## Included workflow

1. Reader submits a news tip; it is saved as Pending.
2. Reporter signs in and submits district/category/headline/story/source notes.
3. Reporter can list their own submissions and see status.
4. Admin/Editor reviews a submission and approves or rejects it.
5. Approval creates a published article visible from the public news API.
6. Admin/Editor can create and edit articles; Admin can create reporter accounts and delete articles/submissions.

The current supplied front-end is retained and connected to the API. API endpoints are listed below. The existing lightweight UI covers public listing, reader tips, reporter submission and editorial review. For production newsroom operations, expand the dashboard for article editing, scheduled publication, reporter self-profile/password reset and detailed audit history before a high-volume launch.

## Choose your database

Set `Database:Provider` to `MySql` or `SqlServer` (environment variable forms: `Database__Provider`). Configure the matching connection string:

- MySQL: `ConnectionStrings__MySql`
- SQL Server: `ConnectionStrings__SqlServer`

Both providers are compiled into the project. The API uses EF Core `EnsureCreated` for first-run table creation. This is suitable for initial evaluation, not a long-term migration strategy. Before production schema evolution, create and apply EF Core migrations and replace `EnsureCreated` with `Migrate`.

## Local development

Requirements: .NET 10 SDK and either MySQL 8+ or SQL Server 2022 Developer/Standard.

1. Create a database named `swatantra_telangana` (MySQL) or `SwatantraTelangana` (SQL Server).
2. Set environment variables before starting the API:

```bash
# MySQL example
export Database__Provider=MySql
export ConnectionStrings__MySql='server=localhost;port=3306;database=swatantra_telangana;user=stn_user;password=YOUR_PASSWORD;CharSet=utf8mb4;'
export Jwt__Key='GENERATE_A_RANDOM_SECRET_AT_LEAST_32_CHARACTERS_LONG'
export Admin__Email='admin@yourdomain.com'
export Admin__Password='A-unique-password-at-least-12-chars'
export Admin__Name='Swatantra Telangana Admin'
```

For SQL Server set `Database__Provider=SqlServer` and `ConnectionStrings__SqlServer` instead. Run:

```bash
cd backend/SwatantraTelangana.Api
dotnet restore
dotnet run
```

Open the URL printed by `dotnet run`. In Development, Swagger is available at `/swagger`.

## Docker deployment (recommended for a Linux VPS)

1. Point your domain's DNS A record to the VPS public IPv4 address. Allow inbound TCP 80 and 443.
2. Install Docker Engine and the Docker Compose plugin.
3. Copy `.env.example` to `.env`, set the domain and replace every sample password/key with unique secrets. Never commit `.env`.
4. Start the default MySQL stack:

```bash
docker compose up -d --build
docker compose ps
```

Caddy obtains and renews HTTPS certificates automatically after DNS points to this server and ports 80/443 are reachable. Public website: `https://YOUR_DOMAIN`. Health endpoint: `https://YOUR_DOMAIN/api/health`.

### Use SQL Server instead

Set `SQLSERVER_SA_PASSWORD` in `.env`, then start the alternative stack:

```bash
docker compose -f docker-compose.sqlserver.yml up -d --build
```

This uses SQL Server 2022 Developer edition for development/testing. For commercial production use, choose a properly licensed SQL Server edition or an appropriately licensed managed SQL Server service. The SQL Server container initializes the database catalog through the application connection; the SQL Server database must exist. Run `database/sqlserver-create-database.sql` once using an administrator if required by your SQL Server environment.

## cPanel / shared hosting note

This is a .NET application, not PHP. Standard shared cPanel hosting often does not support long-running ASP.NET Core applications or Docker. Confirm that your provider explicitly supports ASP.NET Core 10 hosting and the selected database before purchasing. A Linux VPS, Azure App Service, AWS, or Windows IIS host is a more predictable deployment target. Do not upload this project to ordinary PHP-only shared hosting and expect it to run.

## API routes

| Method | Route | Role | Purpose |
|---|---|---|---|
| GET | `/api/health` | Public | Health check |
| GET | `/api/news` | Public | Published news; `q`, `district`, `category`, `page`, `pageSize` filters |
| GET | `/api/news/{slug}` | Public | Story detail |
| GET | `/api/districts` | Public | District list |
| GET | `/api/categories` | Public | Category list |
| POST | `/api/tips` | Public | Reader news tip |
| POST | `/api/auth/login` | Public | Login and JWT token |
| POST | `/api/reporter/submissions` | Reporter/Editor/Admin | Submit daily story |
| GET | `/api/reporter/submissions` | Reporter/Editor/Admin | View own submissions |
| GET | `/api/admin/submissions` | Admin/Editor | Editorial queue |
| PUT | `/api/admin/submissions/{id}/review` | Admin/Editor | Approve/publish or reject |
| DELETE | `/api/admin/submissions/{id}` | Admin | Delete submission |
| GET | `/api/admin/news` | Admin/Editor | List all articles |
| POST | `/api/admin/news` | Admin/Editor | Create article |
| PUT | `/api/admin/news/{id}` | Admin/Editor | Edit article |
| DELETE | `/api/admin/news/{id}` | Admin | Delete article |
| POST | `/api/admin/reporters` | Admin | Create reporter account |
| POST | `/api/admin/upload` | Admin/Editor | Upload JPG/PNG/WebP image up to 5 MB |

Protected requests require `Authorization: Bearer <token>`. Login tokens expire after 8 hours.

## DevOps files

- `Dockerfile`: multi-stage .NET build and slim runtime image, non-root runtime user.
- `docker-compose.yml`: MySQL + web API + Caddy HTTPS proxy + persistent volumes.
- `docker-compose.sqlserver.yml`: SQL Server alternative.
- `.github/workflows/ci.yml`: restore, build, publish and Docker build on push/PR.
- `deploy/Caddyfile`: reverse proxy and basic security headers.
- `deploy/deploy.sh`: pull/rebuild/restart helper.

## Production security checklist — complete before public launch

- Replace every example secret; store secrets in the host's secret manager or protected environment variables.
- Enable HTTPS and verify redirect behavior behind your chosen reverse proxy/IIS.
- Use EF Core migrations and a controlled deployment process instead of `EnsureCreated` for future schema changes.
- Add rate limiting/CAPTCHA to public news tips and login; add account lockout, password reset and MFA for administrators.
- Add CSRF protection if switching to cookie auth; keep JWT tokens protected and avoid XSS in rich-text story rendering.
- Harden uploads with MIME/content inspection, image re-encoding, size limits and malware scanning; back up uploaded media.
- Add editorial audit logs, retention policy, privacy/terms/corrections pages, database backups and tested restores, uptime monitoring and log aggregation.
- Verify all reporting and publication workflows with real accounts before enabling public registration.

## Validation status

The archive contains the source and deployment configuration. This environment did not have the .NET SDK or Docker available, so a successful `dotnet restore/build`, container start, database integration test and live-domain deployment could not be performed here. Run the CI workflow or `dotnet build` on a .NET 10 runner before production deployment.
