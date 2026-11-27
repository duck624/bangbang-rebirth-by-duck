#!/usr/bin/env bash
set -euo pipefail

# Provisions a closed-beta player account via the internal loopback-only POST /api/admin/accounts endpoint.
# Security guarantees:
# - Prompts for password silently (stty -echo) with confirmation; NEVER accepts password or admin key via CLI args.
# - Inspects raw stdin bytes via od BEFORE shell `read` so NUL (0x00) bytes are explicitly rejected (never silently stripped).
# - Rejects all ASCII control characters (0x00-0x1F, 0x7F — including NUL, CR, backspace, tab, ESC, DEL).
# - Reads BangBang__AdminKey directly inside the app container environment (never passed on host argv).
# - Never writes secrets to temp files, stdout, stderr, or logs.
#
# Usage (from deploy/ over SSH):
#   ./create-account.sh

SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
cd "$SCRIPT_DIR"

if [ "${#}" -ne 0 ]; then
    echo "ERROR: Do not pass username or password as command-line arguments (prevents shell history / ps leaks)." >&2
    echo "Usage: $0" >&2
    exit 1
fi

restore_tty() {
    if [ -t 0 ]; then
        stty echo 2>/dev/null || true
    fi
}
trap restore_tty EXIT INT TERM

if [ "${CREATE_ACCOUNT_FROM_STDIN:-0}" = "1" ]; then
    RAW_HOST_HEX="$(od -An -tx1 -v)"
    if printf '%s\n' "$RAW_HOST_HEX" | tr -s ' \t\n' '\n' | grep -qx '00'; then
        echo "ERROR: Input contains unsupported NUL (0x00) byte." >&2
        exit 1
    fi
    HOST_ESCAPED="$(printf '%s\n' "$RAW_HOST_HEX" | awk '{for(i=1;i<=NF;i++) printf "\\x%s", $i}')"
    unset RAW_HOST_HEX
    # Parse 3 lines (username, password, confirm) from verified NUL-free byte stream.
    HOST_PARSED="$(printf '%b\n__BB_EOF__' "$HOST_ESCAPED")"
    unset HOST_ESCAPED
    USERNAME="${HOST_PARSED%%
*}"
    REST="${HOST_PARSED#*
}"
    if [ "$REST" = "$HOST_PARSED" ]; then echo "ERROR: Missing password on stdin." >&2; exit 1; fi
    PASSWORD="${REST%%
*}"
    REST2="${REST#*
}"
    if [ "$REST2" = "$REST" ]; then echo "ERROR: Missing password confirmation on stdin." >&2; exit 1; fi
    CONFIRM="${REST2%%
*}"
    unset HOST_PARSED REST REST2
else
    if [ ! -t 0 ]; then
        echo "ERROR: Interactive TTY required for hidden password prompt (or set CREATE_ACCOUNT_FROM_STDIN=1 for automated tests)." >&2
        exit 1
    fi
    printf 'Username (3-32 chars, letters/digits/._-): ' >&2
    IFS= read -r USERNAME
    stty -echo
    printf 'Password (>= 8 chars): ' >&2
    IFS= read -r PASSWORD
    printf '\nConfirm password: ' >&2
    IFS= read -r CONFIRM
    stty echo
    printf '\n' >&2
fi

if [ -z "$USERNAME" ]; then
    echo "ERROR: Username cannot be empty." >&2
    exit 1
fi
if [ -z "$PASSWORD" ]; then
    echo "ERROR: Password cannot be empty." >&2
    exit 1
fi
if [ "$PASSWORD" != "$CONFIRM" ]; then
    echo "ERROR: Passwords do not match." >&2
    exit 1
fi
if [ "${#PASSWORD}" -lt 8 ]; then
    echo "ERROR: Password must be at least 8 characters." >&2
    exit 1
fi

# Reject ASCII control characters (0x00-0x1F, 0x7F — including real CR, backspace, tab, ESC, DEL) so JSON encoding is strictly RFC 8259 safe.
# Literal two-character sequences like \r or \n remain allowed and are properly escaped.
LC_ALL=C
case "$USERNAME" in
    *[[:cntrl:]]*)
        echo "ERROR: Username contains unsupported control characters." >&2
        exit 1
        ;;
esac
case "$PASSWORD" in
    *[[:cntrl:]]*)
        echo "ERROR: Password contains unsupported ASCII control characters (0x00-0x1F or 0x7F)." >&2
        exit 1
        ;;
esac

# Stream ONLY username (line 1) and password (line 2) via stdin into the running app container.
# Never place password or BangBang__AdminKey in argv or files.
printf '%s\n%s\n' "$USERNAME" "$PASSWORD" | docker compose exec -T app bash -eu -c '
    RAW_HEX="$(od -An -tx1 -v)"
    if printf "%s\n" "$RAW_HEX" | tr -s " \t\n" "\n" | grep -qx "00"; then
        echo "ERROR: Input contains unsupported NUL (0x00) byte." >&2
        exit 1
    fi
    ESCAPED="$(printf "%s\n" "$RAW_HEX" | awk "{for(i=1;i<=NF;i++) printf \"\\\\x%s\", \$i}")"
    unset RAW_HEX

    {
        IFS= read -r U || { echo "ERROR: Missing username." >&2; exit 1; }
        IFS= read -r P || { echo "ERROR: Missing password." >&2; exit 1; }
    } < <(printf "%b" "$ESCAPED")
    unset ESCAPED

    if [ -z "${BangBang__AdminKey:-}" ] || [ "${#BangBang__AdminKey}" -lt 16 ]; then
        echo "ERROR: BangBang__AdminKey (>= 16 chars) is not configured inside app container." >&2
        exit 1
    fi

    LC_ALL=C
    case "$U$P" in
        *[[:cntrl:]]*)
            echo "ERROR: Input contains unsupported ASCII control characters." >&2
            exit 1
            ;;
    esac

    json_escape() {
        local s="$1"
        s="${s//\\/\\\\}"
        s="${s//\"/\\\"}"
        printf "%s" "$s"
    }

    U_ESC="$(json_escape "$U")"
    P_ESC="$(json_escape "$P")"
    BODY="{\"username\":\"${U_ESC}\",\"password\":\"${P_ESC}\"}"
    unset P P_ESC

    LC_ALL=C
    BODY_LEN="${#BODY}"

    exec 3<>/dev/tcp/127.0.0.1/5091
    printf "POST /api/admin/accounts HTTP/1.1\r\nHost: localhost\r\nX-Admin-Key: %s\r\nContent-Type: application/json\r\nContent-Length: %d\r\nConnection: close\r\n\r\n%s" \
        "$BangBang__AdminKey" "$BODY_LEN" "$BODY" >&3
    unset BODY

    IFS= read -r STATUS_LINE <&3 || true
    STATUS_CODE="$(printf "%s" "$STATUS_LINE" | awk "{print \$2}")"
    while IFS= read -r HDR <&3; do
        HDR="${HDR%$'\''\r'\''}"
        [ -z "$HDR" ] && break
    done
    RESP_BODY="$(cat <&3 || true)"
    exec 3<&-
    exec 3>&-

    case "$STATUS_CODE" in
        200|201)
            echo "OK: Account created (HTTP ${STATUS_CODE})."
            ;;
        409)
            echo "ERROR: Account already exists (HTTP 409)." >&2
            exit 1
            ;;
        400)
            echo "ERROR: Invalid username or password format (HTTP 400)." >&2
            exit 1
            ;;
        401|403)
            echo "ERROR: Admin authorization or loopback check rejected (HTTP ${STATUS_CODE})." >&2
            exit 1
            ;;
        *)
            echo "ERROR: Unexpected server response (HTTP ${STATUS_CODE:-none})." >&2
            exit 1
            ;;
    esac
'
