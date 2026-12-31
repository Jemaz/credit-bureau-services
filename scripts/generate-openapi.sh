#!/bin/sh
# Writes docs/openapi/*.json from the code. It needs the .NET SDK, but no database and no running service.
set -e
cd "$(dirname "$0")/.."
dotnet build LoanCredit.slnx --no-incremental -v q
ls docs/openapi
