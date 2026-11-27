#!/usr/bin/env sh
set -eu

# Backs up PostgreSQL (custom format dump) and an immutable row/revision verification manifest
# from the EXACT SAME PostgreSQL REPEATABLE READ exported snapshot (pg_export_snapshot + pg_dump --snapshot),
# plus the DataProtection key ring from the running Docker Compose stack.
# All psql messages are redirected to stderr so stdout carries ONLY binary tar bytes;
# no shell pipeline hides producer exit codes, and incomplete backups are removed on failure.
# Usage (from deploy/): ./backup.sh [/srv/bangbang/backups]

umask 077

SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
cd "$SCRIPT_DIR"

ENV_FILE="${SCRIPT_DIR}/.env"

# Safe scalar lookup from deploy/.env for host-only backup options (never executes .env as shell).
env_fallback() {
    key="$1"
    default_val="${2:-}"
    if [ ! -f "$ENV_FILE" ]; then
        printf '%s' "$default_val"
        return 0
    fi
    val="$(awk -v k="$key" '
        /^[[:space:]]*#/ || /^[[:space:]]*$/ { next }
        {
            sub(/\r$/, "")
            idx = index($0, "=")
            if (idx == 0) next
            lhs = substr($0, 1, idx - 1)
            gsub(/^[[:space:]]+|[[:space:]]+$/, "", lhs)
            if (lhs == k) {
                rhs = substr($0, idx + 1)
                if ((substr(rhs, 1, 1) == "\"" && substr(rhs, length(rhs), 1) == "\"") ||
                    (substr(rhs, 1, 1) == "\x27" && substr(rhs, length(rhs), 1) == "\x27")) {
                    rhs = substr(rhs, 2, length(rhs) - 2)
                }
                found = 1
                result = rhs
            }
        }
        END { if (found) print result }
    ' "$ENV_FILE")"
    if [ -n "$val" ]; then
        printf '%s' "$val"
    else
        printf '%s' "$default_val"
    fi
}

PG_DB="$(docker compose exec -T postgres printenv POSTGRES_DB)"
PG_ADMIN_USER="$(docker compose exec -T postgres printenv POSTGRES_USER)"

RETENTION_DAYS="${BACKUP_RETENTION_DAYS:-$(env_fallback BACKUP_RETENTION_DAYS 14)}"
AGE_RECIPIENT="${BACKUP_AGE_RECIPIENT:-$(env_fallback BACKUP_AGE_RECIPIENT '')}"

if [ -n "$AGE_RECIPIENT" ] && ! command -v age >/dev/null 2>&1; then
    echo "ERROR: BACKUP_AGE_RECIPIENT is set, but 'age' CLI is not installed. Refusing to skip encryption." >&2
    exit 1
fi

BACKUP_ROOT="${1:-/srv/bangbang/backups}"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)"
OUT_DIR="${BACKUP_ROOT}/${STAMP}"
SNAP_TAR="${OUT_DIR}/.snapshot.tar"
BACKUP_OK=0

cleanup() {
    rc=$?
    rm -f "$SNAP_TAR"
    if [ "$BACKUP_OK" -ne 1 ] && [ -d "$OUT_DIR" ]; then
        echo "ERROR: Backup failed (exit ${rc}); removing incomplete directory ${OUT_DIR}." >&2
        rm -rf "$OUT_DIR"
    fi
    exit "$rc"
}
trap cleanup EXIT

mkdir -p "$OUT_DIR"
chmod 700 "$BACKUP_ROOT" "$OUT_DIR"

echo "[1/4] Capturing atomic PostgreSQL snapshot (manifest + pg_dump --snapshot) from '${PG_DB}'..."
# Redirect all psql output to stderr (>&2) so stdout carries ONLY raw tar archive bytes.
# Write directly to SNAP_TAR (no pipe into tar -xf) so any producer/pg_dump failure aborts under set -e.
docker compose exec -T postgres sh -eu -c '
    SNAP_DIR="$(mktemp -d /tmp/bb_backup_XXXXXX)"
    trap "rm -rf \"$SNAP_DIR\"" EXIT
    export BB_SNAP_DUMP="${SNAP_DIR}/postgres.dump"
    export BB_SNAP_MANIFEST="${SNAP_DIR}/backup-manifest.txt"
    export BB_SNAP_OK="${SNAP_DIR}/pg_dump.ok"
    export PGUSER="$POSTGRES_USER"
    export PGDATABASE="$POSTGRES_DB"

    psql -q -v ON_ERROR_STOP=1 -v snap_manifest="$BB_SNAP_MANIFEST" <<'\''EOSQL'\'' >&2
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
SELECT pg_export_snapshot() AS snap \gset
\setenv BB_SNAP :snap

\pset tuples_only on
\pset format unaligned
\pset fieldsep =
\o :snap_manifest
SELECT k, v FROM (
    SELECT '\''balance_overrides'\'' AS k, count(*)::bigint AS v FROM balance_overrides
    UNION ALL SELECT '\''game_grants'\'', count(*)::bigint FROM game_grants
    UNION ALL SELECT '\''game_profiles'\'', count(*)::bigint FROM game_profiles
    UNION ALL SELECT '\''game_receipts'\'', count(*)::bigint FROM game_receipts
    UNION ALL SELECT '\''max_player_id'\'', COALESCE(MAX(id), 0)::bigint FROM player_ids
    UNION ALL SELECT '\''max_profile_revision'\'', COALESCE(MAX(COALESCE((state_json::jsonb ->> '\''revision'\'')::bigint, (state_json::jsonb ->> '\''Revision'\'')::bigint, 0)), 0)::bigint FROM game_profiles
    UNION ALL SELECT '\''player_ids'\'', count(*)::bigint FROM player_ids
    UNION ALL SELECT '\''profiles'\'', count(*)::bigint FROM profiles
    UNION ALL SELECT '\''users'\'', count(*)::bigint FROM users
) t
ORDER BY k;
\o

\! pg_dump --snapshot="$BB_SNAP" -Fc --no-owner -f "$BB_SNAP_DUMP" >&2 && touch "$BB_SNAP_OK"
\if :SHELL_ERROR
    ROLLBACK;
    \q
\endif
COMMIT;
EOSQL

    if [ ! -f "$BB_SNAP_OK" ] || [ ! -s "$BB_SNAP_DUMP" ] || [ ! -s "$BB_SNAP_MANIFEST" ]; then
        echo "ERROR: pg_dump failed or produced empty snapshot output." >&2
        exit 1
    fi

    tar -cf - -C "$SNAP_DIR" postgres.dump backup-manifest.txt
' > "$SNAP_TAR"

if [ ! -s "$SNAP_TAR" ]; then
    echo "ERROR: Received empty snapshot archive from postgres container." >&2
    exit 1
fi

tar -xf "$SNAP_TAR" -C "$OUT_DIR"
rm -f "$SNAP_TAR"

if [ ! -s "${OUT_DIR}/postgres.dump" ] || [ ! -s "${OUT_DIR}/backup-manifest.txt" ]; then
    echo "ERROR: Extracted backup is missing postgres.dump or backup-manifest.txt." >&2
    exit 1
fi

LC_ALL=C sort -o "${OUT_DIR}/backup-manifest.txt" "${OUT_DIR}/backup-manifest.txt"

echo "[2/4] Archiving DataProtection key ring from bangbang_data volume..."
docker compose exec -T app tar -czf - -C /srv/bangbang/persistent keys > "${OUT_DIR}/keys.tar.gz"
tar -tzf "${OUT_DIR}/keys.tar.gz" >/dev/null

echo "[3/4] Writing SHA-256 checksums..."
(cd "$OUT_DIR" && sha256sum postgres.dump keys.tar.gz backup-manifest.txt > backup.sha256)

echo "[4/4] Handling optional off-host encryption & retention (${RETENTION_DAYS}d)..."
if [ -n "$AGE_RECIPIENT" ]; then
    age -r "$AGE_RECIPIENT" -o "${OUT_DIR}/postgres.dump.age" "${OUT_DIR}/postgres.dump"
    age -r "$AGE_RECIPIENT" -o "${OUT_DIR}/keys.tar.gz.age" "${OUT_DIR}/keys.tar.gz"
    (cd "$OUT_DIR" && sha256sum postgres.dump.age keys.tar.gz.age >> backup.sha256)
    echo "Encrypted off-host copies created (.age)."
fi

find "$BACKUP_ROOT" -mindepth 1 -maxdepth 1 -type d -mtime +"$RETENTION_DAYS" -exec rm -rf {} +

BACKUP_OK=1
echo "OK: Backup completed at ${OUT_DIR}"
ls -lh "$OUT_DIR"
