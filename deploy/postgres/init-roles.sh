#!/bin/sh
set -eu

# Runs once on fresh PostgreSQL volume initialization.
# Separates superuser admin role (POSTGRES_USER) from non-superuser application role (POSTGRES_APP_USER).
# Uses psql variable quoting (:'var') + format(%I/%L) with output suppressed (\o /dev/null) and boolean-only SELECT
# so passwords containing quotes/symbols are safely escaped and NEVER printed to stdout or container logs.

psql -q -v ON_ERROR_STOP=1 \
    --username "$POSTGRES_USER" \
    --dbname "$POSTGRES_DB" \
    -v app_user="$POSTGRES_APP_USER" \
    -v app_pass="$POSTGRES_APP_PASSWORD" \
    -v app_db="$POSTGRES_DB" <<'EOSQL'
\o /dev/null
SELECT set_config('bb.app_user', :'app_user', false) IS NOT NULL;
SELECT set_config('bb.app_pass', :'app_pass', false) IS NOT NULL;
SELECT set_config('bb.app_db', :'app_db', false) IS NOT NULL;
\o

DO $$
DECLARE
    v_user text := current_setting('bb.app_user');
    v_pass text := current_setting('bb.app_pass');
    v_db   text := current_setting('bb.app_db');
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_user) THEN
        EXECUTE format(
            'CREATE ROLE %I WITH LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD %L',
            v_user,
            v_pass
        );
    END IF;

    REVOKE CREATE ON SCHEMA public FROM PUBLIC;
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO %I', v_db, v_user);
    EXECUTE format('GRANT USAGE, CREATE ON SCHEMA public TO %I', v_user);
    EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO %I', v_user);
    EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO %I', v_user);
END
$$;

\o /dev/null
SELECT set_config('bb.app_pass', '', false) IS NOT NULL;
\o
EOSQL
