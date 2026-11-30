#!/usr/bin/env bash
# Internal loopback admin helper for BA-002 Phase 1 Mailbox (POST /api/admin/mail/send).
# Usage:
#   BANGBANG_ADMIN_KEY=... ./deploy/send-mail.sh <request_id> <username> <subject> <body> [rewards_json]
# Example:
#   ./deploy/send-mail.sh beta-gift-001 player1 "Quà thử nghiệm" "Cảm ơn bạn tham gia beta!" '[{"kind":"currency","id":"cash","quantity":5000}]'
set -euo pipefail

if [ "$#" -lt 4 ] || [ "$#" -gt 5 ]; then
  echo "Usage: $0 <request_id> <username> <subject> <body> [rewards_json]" >&2
  exit 2
fi

REQUEST_ID="$1"
USERNAME="$2"
SUBJECT="$3"
BODY="$4"
REWARDS_JSON="${5:-[]}"
BASE_URL="${BANGBANG_LOCAL_URL:-http://127.0.0.1:5091}"
ADMIN_KEY="${BANGBANG_ADMIN_KEY:-}"

if [ -z "$ADMIN_KEY" ]; then
  echo "Error: set BANGBANG_ADMIN_KEY (>= 16 chars) in environment." >&2
  exit 2
fi

PAYLOAD=$(python3 - "$REQUEST_ID" "$USERNAME" "$SUBJECT" "$BODY" "$REWARDS_JSON" <<'PY'
import json, sys
req_id, user, subj, body, rw_raw = sys.argv[1:6]
rewards = json.loads(rw_raw)
print(json.dumps({
    "requestId": req_id,
    "username": user,
    "subject": subj,
    "body": body,
    "rewards": rewards
}, ensure_ascii=False))
PY
)

curl -fsS -X POST "${BASE_URL}/api/admin/mail/send" \
  -H "Content-Type: application/json" \
  -H "X-Admin-Key: ${ADMIN_KEY}" \
  -d "${PAYLOAD}"
echo
