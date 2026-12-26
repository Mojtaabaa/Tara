#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/docs/API/management-openapi.v1.json"
PORT=5055
BASE="http://127.0.0.1:$PORT"

export ASPNETCORE_ENVIRONMENT=Development
export TARA_SANDBOX_ROOT="$ROOT/sandbox"
export Tara__UseInMemoryDatabase=true
export Tara__Pilot__SeedDefaults=false
export Tara__Integrations__RabbitMq__Enabled=false

dotnet build "$ROOT/src/ControlPlane/TARA.Management.API/TARA.Management.API.csproj" -c Release

dotnet run --project "$ROOT/src/ControlPlane/TARA.Management.API" -c Release --no-build --urls "$BASE" &
PID=$!
cleanup() { kill "$PID" 2>/dev/null || true; }
trap cleanup EXIT

for _ in $(seq 1 60); do
  if curl -sf "$BASE/health/live" >/dev/null; then
    break
  fi
  sleep 1
done

if ! curl -sf "$BASE/health/live" >/dev/null; then
  echo "Management API did not become live." >&2
  exit 1
fi

mkdir -p "$(dirname "$OUT")"
curl -sf "$BASE/openapi/v1.json" -o "$OUT"
echo "Wrote $OUT"