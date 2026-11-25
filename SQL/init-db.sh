#!/bin/bash
# Creates or updates the local database. Every script is idempotent, so this is
# safe to re-run: `docker compose run --rm db-init`.
# Order: database -> tables -> lookup seed -> procs -> (optional) sample data.
set -euo pipefail

SQLCMD=/opt/mssql-tools18/bin/sqlcmd
HOST="${SQL_HOST:-sqlserver}"
DB="${DB_NAME:-RoofingClaims}"

run() {
    local db="$1" file="$2"
    echo ">> $file"
    # -b: fail on error, -C: trust the dev cert, -I: QUOTED_IDENTIFIER ON
    "$SQLCMD" -S "$HOST" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -I -d "$db" -v DbName="$DB" -i "$file"
}

run master /sql/00_CreateDatabase.sql

for f in /sql/Tables/*.sql;  do run "$DB" "$f"; done
run "$DB" /sql/Seed/dbo.Lookups_Seed.sql
for f in /sql/Procs/*.sql;   do run "$DB" "$f"; done

if [ "${SEED_SAMPLE_DATA:-false}" = "true" ]; then
    run "$DB" /sql/Seed/dbo.SampleData_Seed.sql
fi

echo "Database $DB is ready."
