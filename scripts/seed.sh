#!/bin/sh
# Adds the demo data to the running services. It is safe to run again: it never changes or deletes a row.
set -e
cd "$(dirname "$0")/.."
for service in Identity Customer Loan; do
  name="$(echo "$service" | tr '[:upper:]' '[:lower:]')-service"
  printf '%s: ' "$name"
  docker compose exec -T -e Logging__LogLevel__Microsoft.EntityFrameworkCore=Warning "$name" dotnet "$service.Api.dll" seed
done
