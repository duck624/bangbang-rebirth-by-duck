#!/usr/bin/env sh
set -eu

# Restores a PostgreSQL backup into a SEPARATE temporary verification database (never touches live beta DB),
# asserts schema tables, JSON profile revisions, exact sorted counts against backup-manifest.txt,
# SCRAM-SHA-256 TCP password authentication (both wrong-password rejection and valid-password login/write + sequence),
# then drops the temporary database cleanly (reporting any cleanup failure).
# Usage (from deploy/): ./restore-test.sh /srv/bangbang/backups/<stamp>/postgres.dump [backup-manifest.txt]

SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
cd "$SCRIPT_DIR"

DUMP_FILE="${1:-}"
if [ -z "$DUMP_FILE" ] || [ ! -f "$DUMP_FILE" ]; then
    echo "ERROR: Provide a valid postgres.dump file: $0 /srv/bangbang/backups/<stamp>/postgres.dump [backup-manifest.txt]" >&2
    exit 1
fi

MANIFEST_FILE="${2:-$(dirname -- "$DUMP_FILE")/backup-manifest.txt}"
if [ ! -f "$MANIFEST_FILE" ]; then
    echo "ERROR: Expected backup-manifest.txt not found at '${MANIFEST_FILE}'." >&2
    exit 1
fi

# Read exact credentials parsed by Docker Compose directly from the running postgres container (zero .env parser drift).
ADMIN_USER="$(docker compose exec -T postgres printenv POSTGRES_USER)"
APP_USER="$(docker compose exec -T postgres printenv POSTGRES_APP_USER)"
APP_PASS="$(docker compose exec -T postgres printenv POSTGRES_APP_PASSWORD)"

if [ -z "$APP_USER" ] || [ -z "$APP_PASS" ]; then
    echo "ERROR: POSTGRES_APP_USER or POSTGRES_APP_PASSWORD is missing in postgres container." >&2
    exit 1
fi

TEST_DB="bb_restore_verify_$(date -u +%Y%m%d%H%M%S)"
EXPECTED_SORTED="$(mktemp)"
RESTORED_SORTED="$(mktemp)"
DB_CREATED=0

cleanup() {
    main_rc=$?
    rm -f "$EXPECTED_SORTED" "$RESTORED_SORTED"
    if [ "$DB_CREATED" -eq 1 ]; then
        if ! docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U "$ADMIN_USER" -d postgres \
            -v test_db="$TEST_DB" <<'EOSQL' >/dev/null
DROP DATABASE IF EXISTS :"test_db" WITH (FORCE);
EOSQL
        then
            echo "ERROR: Failed to drop temporary verification database '${TEST_DB}'!" >&2
            if [ "$main_rc" -eq 0 ]; then
                exit 1
            fi
        fi
    fi
    exit "$main_rc"
}
trap cleanup EXIT

echo "[1/5] Creating temporary verification database '${TEST_DB}' (standalone SQL outside DO/tx)..."
docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U "$ADMIN_USER" -d postgres \
    -v test_db="$TEST_DB" -v app_user="$APP_USER" <<'EOSQL'
CREATE DATABASE :"test_db";
GRANT CONNECT ON DATABASE :"test_db" TO :"app_user";
EOSQL
DB_CREATED=1

echo "[2/5] Restoring '${DUMP_FILE}' into '${TEST_DB}'..."
docker compose exec -T postgres pg_restore \
    -U "$ADMIN_USER" \
    -d "$TEST_DB" \
    --no-owner \
    --exit-on-error < "$DUMP_FILE"

echo "[3/5] Granting runtime role privileges and asserting schema + JSON revisions + SCRAM TCP rules..."
docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U "$ADMIN_USER" -d "$TEST_DB" \
    -v app_user="$APP_USER" <<'EOSQL'
\o /dev/null
SELECT set_config('bb.app_user', :'app_user', false) IS NOT NULL;
\o
DO $$
DECLARE
    v_user text := current_setting('bb.app_user');
    v_tables int;
    v_schema_ver int;
    v_bad_json int;
    v_tcp_trust int;
BEGIN
    EXECUTE format('GRANT USAGE, CREATE ON SCHEMA public TO %I', v_user);
    EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO %I', v_user);
    EXECUTE format('GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO %I', v_user);

    SELECT count(*) INTO v_tables
    FROM information_schema.tables
    WHERE table_schema = 'public'
      AND table_name IN (
        'users', 'profiles', 'player_ids', 'game_profiles',
        'game_receipts', 'game_grants', 'balance_overrides',
        'bb_schema', 'bb_migrations'
      );
    IF v_tables <> 9 THEN
        RAISE EXCEPTION 'Expected 9 core tables after restore, found %', v_tables;
    END IF;

    SELECT version INTO v_schema_ver FROM bb_schema WHERE id = 1;
    IF v_schema_ver IS DISTINCT FROM 1 THEN
        RAISE EXCEPTION 'Expected bb_schema.version = 1, found %', v_schema_ver;
    END IF;

    SELECT count(*) INTO v_bad_json
    FROM game_profiles
    WHERE state_json IS NULL
       OR COALESCE((state_json::jsonb ->> 'revision')::bigint, (state_json::jsonb ->> 'Revision')::bigint, -1) < 0;
    IF v_bad_json > 0 THEN
        RAISE EXCEPTION 'Found % game_profiles rows with invalid state_json/revision', v_bad_json;
    END IF;

    SELECT count(*) INTO v_tcp_trust
    FROM pg_hba_file_rules
    WHERE type = 'host' AND auth_method = 'trust';
    IF v_tcp_trust > 0 THEN
        RAISE EXCEPTION 'pg_hba.conf allows TCP trust (% rules); expected scram-sha-256 for host connections', v_tcp_trust;
    END IF;
END
$$;
EOSQL

echo "[4/5] Verifying exact sorted restored counts & revisions against '${MANIFEST_FILE}'..."
LC_ALL=C sort "$MANIFEST_FILE" > "$EXPECTED_SORTED"

docker compose exec -T postgres psql -At -F '=' -v ON_ERROR_STOP=1 -U "$ADMIN_USER" -d "$TEST_DB" <<'EOSQL' | LC_ALL=C sort > "$RESTORED_SORTED"
SELECT k, v FROM (
    SELECT 'balance_overrides' AS k, count(*)::bigint AS v FROM balance_overrides
    UNION ALL SELECT 'game_grants', count(*)::bigint FROM game_grants
    UNION ALL SELECT 'game_profiles', count(*)::bigint FROM game_profiles
    UNION ALL SELECT 'game_receipts', count(*)::bigint FROM game_receipts
    UNION ALL SELECT 'max_player_id', COALESCE(MAX(id), 0)::bigint FROM player_ids
    UNION ALL SELECT 'max_profile_revision', COALESCE(MAX(COALESCE((state_json::jsonb ->> 'revision')::bigint, (state_json::jsonb ->> 'Revision')::bigint, 0)), 0)::bigint FROM game_profiles
    UNION ALL SELECT 'player_ids', count(*)::bigint FROM player_ids
    UNION ALL SELECT 'profiles', count(*)::bigint FROM profiles
    UNION ALL SELECT 'users', count(*)::bigint FROM users
) t
ORDER BY k;
EOSQL

if ! diff -u "$EXPECTED_SORTED" "$RESTORED_SORTED"; then
    echo "ERROR: Restored database metrics do not match backup-manifest.txt!" >&2
    exit 1
fi
cat "$RESTORED_SORTED"

echo "[5/5] Verifying SCRAM-SHA-256 TCP auth (-h 127.0.0.1) for '${APP_USER}': reject wrong password, allow valid read/write + sequence..."
if docker compose exec -T -e PGPASSWORD="${APP_PASS}_WRONG_PROBE" postgres \
    psql -h 127.0.0.1 -v ON_ERROR_STOP=1 -U "$APP_USER" -d "$TEST_DB" -c "SELECT 1;" >/dev/null 2>&1; then
    echo "ERROR: PostgreSQL accepted an invalid password over TCP (-h 127.0.0.1)!" >&2
    exit 1
fi

docker compose exec -T -e PGPASSWORD="$APP_PASS" postgres \
    psql -h 127.0.0.1 -v ON_ERROR_STOP=1 -U "$APP_USER" -d "$TEST_DB" <<'EOSQL'
BEGIN;
DO $$
DECLARE
    v_max_id bigint;
    v_new_id bigint;
    v_probe_user text := '__restore_verify_probe__';
BEGIN
    SELECT COALESCE(MAX(id), 0) INTO v_max_id FROM player_ids;

    INSERT INTO users(username, password_hash, created_utc)
    VALUES (v_probe_user, 'probe-hash', CURRENT_TIMESTAMP::text);

    INSERT INTO profiles(username, selected_tank, completed_matches)
    VALUES (v_probe_user, 10000077, 0);

    INSERT INTO player_ids(username)
    VALUES (v_probe_user)
    RETURNING id INTO v_new_id;

    IF v_new_id <= v_max_id THEN
        RAISE EXCEPTION 'player_ids sequence regression: allocated id % <= previous max %', v_new_id, v_max_id;
    END IF;

    INSERT INTO game_profiles(username, state_json)
    VALUES (v_probe_user, '{"revision":1}');

    PERFORM 1 FROM profiles WHERE username = v_probe_user FOR UPDATE;
END
$$;
ROLLBACK;
EOSQL

echo "OK: Restore verification PASSED on temporary database '${TEST_DB}' (dropping temp DB on exit)."
