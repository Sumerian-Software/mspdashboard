# MSP Dashboard

A multi-tenant dashboard for managed service providers. Product site: [mspdashboard.io](https://mspdashboard.io).

See [docs/sso.md](docs/sso.md) for per-tenant SSO provider setup, login selection, and IdP redirect URIs.

The app is built on .NET 10 with:

- A Blazor WebAssembly client (MudBlazor)
- An ASP.NET Core host that serves the API and the client
- Wolverine for HTTP endpoints and messaging
- EF Core with PostgreSQL
- Redis as a distributed cache (falls back to an in-memory cache if no Redis connection string is set)

It is licensed under the [GNU Affero General Public License v3.0](LICENSE).

## Repository layout

```
src/
  Client/     Blazor WebAssembly UI
  Host/       ASP.NET Core host, authentication, and static-file hosting
  Modules/
    Core/     Tenant directory, cache, and tenant APIs
    Identity/ Login, first-run setup, SSO admin, and API keys
    Integrations/ HaloPSA and first-wave vendor connections, checks, read-only sync, estate reads, MSP client mapping, client-tenant Graph, device gaps, and public threat matching
  Shared/     Shared types used by the client and server
```

Modules talk through contracts and Wolverine integration events. A module must not reference another module's implementation or query its tables, and the app does not use raw SQL.

The solution file is `src/mspdashboard.slnx`.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (see `global.json`; currently 10.0.404, with `rollForward: latestFeature`)
- PostgreSQL. Redis is optional at runtime; without a Redis connection string the host uses an in-memory cache.
- Docker, for the Docker and Compose paths, and to start PostgreSQL and Redis for a single-process run when those services are not already installed

A self-hosted install can run as a single process, in Docker, or in Kubernetes. PostgreSQL stays a separate service in every mode. The app is not embedded in SQLite.

## Single process

The app runs as one `dotnet` host process. PostgreSQL and Redis are external. Default connection strings in `src/Host/mspdashboard.Host/appsettings.json` are:

- PostgreSQL: `Host=localhost;Database=mspdashboard;Username=postgres;Password=postgres`
- Redis: `localhost:6379`

One command starts PostgreSQL and Redis when they are not already listening, then starts the host:

```bash
./scripts/run-single.sh
```

That script runs the host in Development at [http://localhost:5000](http://localhost:5000). Development seeding creates a demo tenant admin at `admin@demo.local` with password `DevAdmin!234`. That account is seeded only when `ASPNETCORE_ENVIRONMENT` is `Development` (disable it with `SeedDemoData=false` if you do not want it).

If PostgreSQL and Redis are already running, the same host process can be started on its own:

```bash
dotnet run --project src/Host/mspdashboard.Host --environment Development
```

Without a `launchSettings.json`, Kestrel listens on port 5000. Set `ASPNETCORE_URLS` if you want a different URL. On startup the host applies EF Core migrations when it is using PostgreSQL.

In Development, first-run setup is allowed (`Setup:AllowFirstRun` in `appsettings.Development.json`). If no organization exists yet, the setup page can create the first one. After the demo seeder has run, a tenant already exists, so setup is no longer required and you can sign in as `admin@demo.local`.

For a Production-like single-process run, set a JWT secret and the environment first:

```bash
export ASPNETCORE_ENVIRONMENT=Production
export JwtSettings__Secret="$(openssl rand -base64 32)"
export Setup__AllowFirstRun=true
./scripts/run-single.sh
```

## Docker

`src/Dockerfile` builds the host image. Compose starts PostgreSQL, Redis, and that image.

From the repository root:

```bash
docker compose up --build
```

The same stack can be started from `src`:

```bash
docker compose up --build
```

This runs the host in Development at [http://localhost:8080](http://localhost:8080).

## Self-hosting with Docker

Use the self-host overlay, which runs the host in Production. A JWT signing secret of at least 32 characters is required (see below). No demo user is seeded.

From the repository root:

```bash
export JWT_SECRET="$(openssl rand -base64 32)"
docker compose -f docker-compose.yml -f docker-compose.selfhost.yml up -d --build
```

The same overlay is available under `src`:

```bash
docker compose -f src/docker-compose.yml -f src/docker-compose.selfhost.yml up -d --build
```

The overlay sets `Setup__AllowFirstRun=true` so the first visit can create one organization. After that, remove `Setup__AllowFirstRun` (or set it to `false`) and recreate the host service. In Production, first-run setup is off unless you enable it this way.

## Kubernetes

Self-contained manifests for the app, PostgreSQL, and Redis are in [`deploy/kubernetes`](deploy/kubernetes/README.md). Replace the placeholder Secret values before applying. These files are for an MSP cluster. They do not change the hosted service.

```bash
docker build -t mspdashboard:local src
kubectl apply -k deploy/kubernetes
```

## Hosted app

The shared hosted app is meant to run at [https://portal.mspdashboard.io](https://portal.mspdashboard.io). This repository contains the app and a deploy path a host can run. It does not create DNS, stand up a virtual machine, or include billing.

See [docs/hosted.md](docs/hosted.md) for production settings, health checks, migrations, and the compose commands a host such as Linode can run. Terminate TLS in front of the app and set `ForwardedHeaders__Enabled=true` so the host sees the public HTTPS request.

A self-hosted install stays on the single-process, Docker, and Kubernetes paths above. Those paths do not require hosted billing or a separate management site.

`GET /api/health` is liveness. `GET /api/health/ready` is readiness and checks PostgreSQL. On startup the host applies EF Core migrations for the Core, Identity, and Integrations stores. Original Identity tables are still created by the Core migrations. Identity then applies RBAC tables.

## Transactional email

Postmark sends invite mail when a tenant admin creates a user, and password-reset mail from Forgot password on the sign-in page. The server token is a secret. Do not put it in source or committed config.

| Setting | Environment variable | Notes |
| --- | --- | --- |
| `Postmark:ServerToken` | `Postmark__ServerToken` or `POSTMARK_SERVER_TOKEN` | Required to send. Leave unset for local and self-host. |
| `Postmark:FromEmail` | `Postmark__FromEmail`, `Postmark__From`, `POSTMARK_FROM_EMAIL`, or `POSTMARK_FROM` | Required when a token is set. Use a verified Postmark sender. |
| `Postmark:FromName` | `Postmark__FromName` | Optional. Defaults to `MSP Dashboard`. |
| `Postmark:MessageStream` | `Postmark__MessageStream` | Optional. Defaults to `outbound`. |
| `App:PublicBaseUrl` | `App__PublicBaseUrl` or `PUBLIC_BASE_URL` | Optional public origin for links in mail. Hosted should set `https://portal.mspdashboard.io`. |

When the token or from-address is missing, the host logs the recipient and subject only and keeps running. Message bodies, reset codes, and reset URLs are not written to the log. Self-hosted installs do not need Postmark. For a local Production-like run you can store the token with `dotnet user-secrets` on the host project.

Forgot password emails a one-hour reset code in the message body. The reset page is `/reset-password` with no code in the URL. Only a SHA-256 hash of the code is stored. If Postmark is unset, forgot password returns that reset mail is not configured and does not claim a code was sent.

Creating a user still requires a password so an install without outbound mail can sign the new user in. The invite email tells that user to sign in and to use Forgot password if they need a new password.

## Roles and permissions

Access is permission-based. Each tenant gets Owner, Admin, Technician, Read-only, and Billing. Custom roles are built from the permission catalog. The first setup user is Owner. Existing `TenantAdmin` users are mapped to Owner on startup. Users with no role become Read-only.

Users with `users.manage` manage people at `/admin/users`. Users with `roles.manage` manage roles at `/admin/roles`. The API enforces the same permissions; hiding a nav item is not enough.

Estate reads can be limited to mapped clients. Administration permissions such as integrations, SSO, users, and roles apply only from a tenant-wide assignment.

## JWT secret


Outside Development, `JwtSettings:Secret` is required or the app will not start. It must be at least 32 characters. Set it with the `JwtSettings__Secret` environment variable, or with `dotnet user-secrets` for a local Production-like run:

```bash
openssl rand -base64 32
```

The self-host compose files read this from `JWT_SECRET`. The same secret signs API tokens (below) and validates `Authorization: Bearer` requests. In Development the host can start without a secret, but token issuance then returns 503 until one is set.

## API tokens

The Blazor client keeps using httpOnly cookies. For scripts and integrations, issue a short-lived JWT from `POST /api/auth/token` (no refresh tokens — call the endpoint again when it expires; lifetime is `JwtSettings:ExpirationMinutes`, default 15).

With email and password (and optional tenant subdomain in the body or via `X-Tenant-Subdomain`):

```bash
curl -s -X POST http://localhost:5000/api/auth/token \
  -H "Content-Type: application/json" \
  -H "X-Tenant-Subdomain: demo" \
  -d '{"email":"admin@demo.local","password":"DevAdmin!234","tenantSubdomain":"demo"}'
```

Or exchange an existing browser cookie session (no body required; do not send `Authorization: Bearer`):

```bash
curl -s -X POST http://localhost:5000/api/auth/token \
  -H "Content-Type: application/json" \
  --cookie "mspdashboard.auth=..."
```

Use the token:

```bash
curl -s http://localhost:5000/api/auth/me \
  -H "Authorization: Bearer ACCESS_TOKEN" \
  -H "X-Tenant-Subdomain: demo"
```

The token carries `tenant_id` / `tenant_subdomain` claims, so it only works for that tenant (a mismatched `X-Tenant-Subdomain` returns 403). Bearer requests cannot mint a new token; use credentials or a cookie session instead.

## API keys

Long-lived, per-user, tenant-bound credentials for scripts and integrations. An API key has the same permissions as the user who created it (roles are read live from the database on each request, so role changes apply immediately). Keys are revocable; the plaintext secret is shown only once at creation.

Create a key with a cookie session or bearer token (not with another API key):

```bash
curl -s -X POST http://localhost:5000/api/auth/api-keys \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer ACCESS_TOKEN" \
  -H "X-Tenant-Subdomain: demo" \
  -d '{"name":"ci-bot","expiresAt":null}'
```

The response includes `key` in the form `msp_<prefix>_<secret>` — store it; it is never returned again.

Use the key:

```bash
curl -s http://localhost:5000/api/auth/me \
  -H "X-Api-Key: msp_..." \
  -H "X-Tenant-Subdomain: demo"
```

`Authorization: ApiKey msp_...` works the same way.

List metadata for the current user's keys (no secrets):

```bash
curl -s http://localhost:5000/api/auth/api-keys \
  -H "X-Api-Key: msp_..." \
  -H "X-Tenant-Subdomain: demo"
```

Revoke (soft-delete; idempotent):

```bash
curl -s -X DELETE http://localhost:5000/api/auth/api-keys/<id> \
  -H "X-Api-Key: msp_..." \
  -H "X-Tenant-Subdomain: demo"
```

Notes: a key cannot create other keys (403). Revoked or expired keys, and keys whose user is deactivated, get 401. Using a key against another tenant's host or `X-Tenant-Subdomain` returns 403.
