#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ ! -f .env ]]; then echo "Missing .env. Copy .env.example to .env and configure secrets/domain first." >&2; exit 1; fi
docker compose pull
docker compose up -d --build
docker compose ps