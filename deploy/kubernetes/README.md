# Self-hosted Kubernetes

These manifests run a self-contained MSPDashboard install: the app, PostgreSQL, and Redis. They are for an MSP cluster. They are not the hosted service.

Do not apply the placeholder Secret as-is. Replace the values in `secret.yaml` first. The JWT secret must be at least 32 characters. Keep the PostgreSQL password in `postgres-password` and in `connection-string` the same.

Build and load the app image so the cluster can see `mspdashboard:local`:

```bash
docker build -t mspdashboard:local src
```

Then apply:

```bash
kubectl apply -k deploy/kubernetes
```

Liveness uses `GET /api/health`. Readiness uses `GET /api/health/ready`, which checks PostgreSQL. Data Protection keys persist on the `dataprotection-keys` volume so stored vendor secrets survive a pod restart.

Postmark is optional. Without `postmark-server-token` and `postmark-from-email` on the Secret, the app logs recipient and subject only and does not send mail. Forgot password then reports that reset mail is not configured. Add those keys, and `public-base-url` for links in the messages, only when this install should send through Postmark.

The app Service is ClusterIP. Reach it with a port-forward or your own Ingress:

```bash
kubectl -n mspdashboard port-forward svc/mspdashboard 8080:80
```

First-run setup is enabled (`Setup__AllowFirstRun=true`). After the first organization exists, set that value to `false` and roll the app Deployment.

This directory does not deploy anything by itself.
