#!/bin/sh
# Decision: one PostgreSQL server for the demo, but each service has its own database and login.
# No service can connect to the data of another service.
set -eu

create_database() {
  psql -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" -v name="$1" -v password="$2" <<-"SQL"
	CREATE ROLE :"name" LOGIN PASSWORD :'password';
	CREATE DATABASE :"name" OWNER :"name";
	REVOKE CONNECT ON DATABASE :"name" FROM PUBLIC;
SQL
}

create_database identity "$IDENTITY_DB_PASSWORD"
create_database customer "$CUSTOMER_DB_PASSWORD"
create_database loan "$LOAN_DB_PASSWORD"
create_database scoring "$SCORING_DB_PASSWORD"
