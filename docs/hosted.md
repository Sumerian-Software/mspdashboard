# Hosted app deploy path

This is the path for the shared hosted app at `https://portal.mspdashboard.io`. It runs the same host as a self-hosted install. It does not create DNS records, provision a machine, or configure billing.

A host such as Linode can run the published image or this compose overlay in front of a TLS reverse proxy.

## What the host needs

- PostgreSQL. Redis is optional; without a Redis connection string the host uses an in-memory cache.
- A JWT signing secret of at least 32 characters in `JwtSettings__Secret`.
- TLS terminated in front of the app. The container listens on HTTP port 8080.
- `ForwardedHeaders__Enabled=true` so `X-Forwarded-Proto` and `X-Forwarded-For` are honored.
- A persisted Data Protection key directory. The image uses `/var/mspdashboard/keys`. Without that volume, stored vendor secrets cannot be read after the container is replaced.
- Outbound HTTPS so tenant admins can check and sync connected tools, and so the host can call the Postmark API.
- A Postmark server token and verified from-address when the hosted portal should send invite and password-reset mail.

## Production settings

`ASPNETCORE_ENVIRONMENT=Production` loads `appsettings.Production.json`.

| Setting | Hosted value | Notes |
| --- | --- | --- |
| `JwtSettings__Secret` | random, 32+ characters | Required. The host will not start without it. |
| `ConnectionStrings__DefaultConnection` | PostgreSQL | Required. |
| `ConnectionStrings__Redis` | Redis, or unset | Optional. |
| `Setup__AllowFirstRun` | `false` | Keep public first-run closed. Create the first organization on loopback, not through the public site. |
| `ForwardedHeaders__Enabled` | `true` | Only when a reverse proxy is the public entry. |
| `DataProtection__KeysPath` | `/var/mspdashboard/keys` | Persist this directory. |
| `AllowedHosts` | `portal.mspdashboard.io;localhost;127.0.0.1` | Optional tightening for the shared host. |
| `Postmark__ServerToken` | Postmark server API token | Required for hosted invite and password-reset mail. Secret only. `POSTMARK_SERVER_TOKEN` is also read. |
| `Postmark__FromEmail` | verified sender, for example `noreply@mspdashboard.io` | Required when the token is set. `Postmark__From`, `POSTMARK_FROM_EMAIL`, and `POSTMARK_FROM` are also read. |
| `Postmark__FromName` | `MSP Dashboard` | Optional. |
| `App__PublicBaseUrl` | `https://portal.mspdashboard.io` | Used in invite mail and the reset-page link. Reset codes stay in the message body. |

The shared hosted portal should set the token and from-address. If Postmark is unset, the host logs recipient and subject only, and forgot password reports that reset mail is not configured. This repository does not create the Postmark account, verify the domain, or store the live secret.

Self-host Production keeps `AllowedHosts` as `*` and leaves forwarded headers off unless that install also sits behind a proxy.

## Health and migrations

- Liveness: `GET /api/health`
- Readiness: `GET /api/health/ready` returns 503 when PostgreSQL cannot be reached
- On startup the host applies Core, Identity, and Integrations EF Core migrations, then seeds RBAC roles and maps existing users. A migration failure stops Production startup.

## Docker on a host

From the repository root, after the reverse proxy is pointed at port 8080:

```bash
export JWT_SECRET="$(openssl rand -base64 32)"
docker compose -f docker-compose.yml -f docker-compose.hosted.yml up -d --build
```

The same overlay lives under `src`:

```bash
docker compose -f src/docker-compose.yml -f src/docker-compose.hosted.yml up -d --build
```

Confirm readiness:

```bash
curl -fsS http://127.0.0.1:8080/api/health/ready
```

The hosted overlay keeps `Setup__AllowFirstRun` false so the public site cannot create the first organization.

Point public DNS for `portal.mspdashboard.io` at the host only when the owner asks. This document does not create that record.

## Kubernetes

The self-host manifests in [`deploy/kubernetes`](../deploy/kubernetes/README.md) also run this app. For the shared hosted name, put an Ingress or load balancer in front, enable forwarded headers, and keep the Data Protection volume. Those manifests do not create cloud DNS.

## What this path does not include

Self-host single-process, Docker, and Kubernetes stay documented in the README. Hosted billing stays outside this repository.
