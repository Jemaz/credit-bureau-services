#!/bin/sh
# Creates a database migration for one service.
# Example: ./scripts/add-migration.sh Loan AddLoanPurpose
set -e
[ $# -eq 2 ] || { echo "Use: $0 <Identity|Customer|Loan|Scoring> <MigrationName>"; exit 1; }
cd "$(dirname "$0")/.."
[ -d "src/$1.Api" ] || { echo "There is no service src/$1.Api"; exit 1; }
dotnet tool restore > /dev/null
dotnet restore "src/$1.Api" -v q
dotnet ef migrations add "$2" --project "src/$1.Api"
