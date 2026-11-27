#!/usr/bin/env sh
set -eu

# Verifies immutable beta asset bundle on Linux:
# 1) Exact Linux case-sensitive required files & non-empty rez/
# 2) Release Git SHA matches the release being deployed (when EXPECTED_GIT_SHA or 2nd arg is provided)
# 3) No leaked secret/database files inside the asset bundle
# 4) EVERY file listed in client/import-manifest.json (both html5/ and rez/) exists and matches its SHA-256
# 5) Full release-checksums.sha256 verification via sha256sum -c
#
# Usage: ./verify-assets.sh /srv/bangbang/assets/current [expected_git_sha]

ASSETS_ROOT="${1:-${BANGBANG_ASSETS_ROOT:-}}"
EXPECTED_SHA="${2:-${EXPECTED_GIT_SHA:-${GIT_SHA:-}}}"

if [ -z "$ASSETS_ROOT" ] || [ ! -d "$ASSETS_ROOT" ]; then
    echo "ERROR: Provide a valid assets directory: $0 /srv/bangbang/assets/current [expected_git_sha]" >&2
    exit 1
fi

REQUIRED_FILES="
client/www/html5/index.html
client/www/html5/m81314_assets_catalog.json
client/www/html5/m8_garage_catalog.json
client/www/html5/m8_account_catalog.json
client/www/html5/m81331_locale_catalog.json
client/www/html5/m81333_lac_skin_catalog.json
client/import-manifest.json
content/catalog.json
content/skin-effects.json
content/maps/source-map-catalog.json
content/maps/world-boss-40002.json
release-manifest.json
release-checksums.sha256
"

for rel in $REQUIRED_FILES; do
    if [ ! -f "$ASSETS_ROOT/$rel" ]; then
        echo "ERROR: Missing required file (check exact Linux case): $ASSETS_ROOT/$rel" >&2
        exit 1
    fi
done

for dir in client/www/html5 client/www/rez content/templates content/public content/maps; do
    if [ ! -d "$ASSETS_ROOT/$dir" ]; then
        echo "ERROR: Missing required directory: $ASSETS_ROOT/$dir" >&2
        exit 1
    fi
done

if [ -z "$(find "$ASSETS_ROOT/client/www/rez" -type f -print -quit 2>/dev/null || true)" ]; then
    echo "ERROR: client/www/rez is empty; cannot deploy without game art/audio assets." >&2
    exit 1
fi

# Verify release Git SHA matches expected deploy commit when supplied.
BUNDLE_SHA="$(awk -F'"' '/"gitSha"[[:space:]]*:/ { print $4; exit }' "$ASSETS_ROOT/release-manifest.json")"
if [ -z "$BUNDLE_SHA" ] || [ "$BUNDLE_SHA" = "unknown" ]; then
    echo "ERROR: release-manifest.json is missing a valid gitSha." >&2
    exit 1
fi
if [ -n "$EXPECTED_SHA" ] && [ "$EXPECTED_SHA" != "CHANGE_ME_COMMIT_SHA" ]; then
    case "$BUNDLE_SHA" in
        "$EXPECTED_SHA"*) ;;
        *)
            echo "ERROR: Asset bundle gitSha ($BUNDLE_SHA) does not match expected release SHA ($EXPECTED_SHA)." >&2
            exit 1
            ;;
    esac
fi

# Ensure no private/secret/DB files accidentally leaked into the asset bundle.
LEAKED="$(find "$ASSETS_ROOT" -type f \( -name '.env' -o -name '.env.*' -o -name '*.sqlite*' -o -name '*.db' -o -name '*.key' -o -name '*.pem' -o -name '*.pfx' \) | head -n 5 || true)"
if [ -n "$LEAKED" ]; then
    echo "ERROR: Forbidden secret/database file found inside asset bundle:" >&2
    echo "$LEAKED" >&2
    exit 1
fi

# Parse every (path, sha256) pair from client/import-manifest.json and verify every single file exists & matches SHA-256.
MANIFEST_TMP="$(mktemp)"
trap 'rm -f "$MANIFEST_TMP"' EXIT

awk '
    /"path"[[:space:]]*:/ {
        line = $0
        sub(/^.*"path"[[:space:]]*:[[:space:]]*"/, "", line)
        sub(/".*$/, "", line)
        p = line
    }
    /"sha256"[[:space:]]*:/ {
        line = $0
        sub(/^.*"sha256"[[:space:]]*:[[:space:]]*"/, "", line)
        sub(/".*$/, "", line)
        if (p != "" && line != "") {
            printf "%s  client/www/%s\n", tolower(line), p
            p = ""
        }
    }
' "$ASSETS_ROOT/client/import-manifest.json" > "$MANIFEST_TMP"

MANIFEST_COUNT="$(wc -l < "$MANIFEST_TMP" | tr -d '[:space:]')"
if [ "${MANIFEST_COUNT:-0}" -eq 0 ]; then
    echo "ERROR: No asset entries parsed from client/import-manifest.json." >&2
    exit 1
fi

echo "Verifying all ${MANIFEST_COUNT} client assets from client/import-manifest.json..."
(cd "$ASSETS_ROOT" && sha256sum -c --quiet "$MANIFEST_TMP")

echo "Verifying release-checksums.sha256..."
(cd "$ASSETS_ROOT" && sha256sum -c --quiet release-checksums.sha256)

echo "OK: Asset bundle verified at $ASSETS_ROOT (gitSha=${BUNDLE_SHA}, clientAssets=${MANIFEST_COUNT})"
cat "$ASSETS_ROOT/release-manifest.json"
