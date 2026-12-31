#!/usr/bin/env bash
# Single-process run: one host process. PostgreSQL is required and stays external.
# Redis is optional at runtime (the host falls back to an in-memory cache).
# This script starts PostgreSQL and Redis when they are not already reachable,
# then runs the ASP.NET host with `dotnet run`.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
COMPOSE_FILE="$ROOT/src/docker-compose.yml"
HOST_PROJECT="$ROOT/src/Host/mspdashboard.Host/mspdashboard.Host.csproj"
ENVIRONMENT_NAME="${ASPNETCORE_ENVIRONMENT:-Development}"

tcp_open() {
  local host="$1"
  local port="$2"
  timeout 1 bash -c "echo >/dev/tcp/${host}/${port}" >/dev/null 2>&1
}

wait_for_port() {
  local host="$1"
  local port="$2"
  local name="$3"
  local i
  for i in $(seq 1 40); do
    if tcp_open "$host" "$port"; then
      return 0
    fi
    sleep 1
  done
  echo "Timed out waiting for ${name} on ${host}:${port}." >&2
  return 1
}

need_postgres=0
need_redis=0
if ! tcp_open 127.0.0.1 5432; then
  need_postgres=1
fi
if ! tcp_open 127.0.0.1 6379; then
  need_redis=1
fi

if [[ "$need_postgres" -eq 1 || "$need_redis" -eq 1 ]]; then
  if ! command -v docker >/dev/null 2>&1 || ! docker compose version >/dev/null 2>&1; then
    echo "PostgreSQL must be reachable on localhost:5432." >&2
    echo "Redis on localhost:6379 is optional; without it the host uses an in-memory cache." >&2
    echo "Start those services, or install Docker Compose so this script can start them." >&2
    exit 1
  fi

  services=()
  if [[ "$need_postgres" -eq 1 ]]; then
    services+=(postgres)
  fi
  if [[ "$need_redis" -eq 1 ]]; then
    services+=(redis)
  fi
  echo "Starting external services: ${services[*]}"
  docker compose -f "$COMPOSE_FILE" up -d "${services[@]}"
fi

wait_for_port 127.0.0.1 5432 PostgreSQL
if tcp_open 127.0.0.1 6379; then
  echo "Redis is reachable on localhost:6379."
else
  echo "Redis is not reachable; the host will use an in-memory cache."
fi

if [[ "$ENVIRONMENT_NAME" != "Development" && -z "${JwtSettings__Secret:-}" ]]; then
  echo "JwtSettings__Secret is required outside Development (at least 32 characters)." >&2
  exit 1
fi

if [[ "$ENVIRONMENT_NAME" != "Development" && -z "${DataProtection__KeysPath:-}" ]]; then
  export DataProtection__KeysPath="$ROOT/keys"
fi

export ASPNETCORE_ENVIRONMENT="$ENVIRONMENT_NAME"
export ASPNETCORE_URLS="${ASPNETCORE_URLS:-http://localhost:5000}"

echo "Starting the host process on ${ASPNETCORE_URLS}"
exec dotnet run --project "$HOST_PROJECT" --environment "$ENVIRONMENT_NAME"
