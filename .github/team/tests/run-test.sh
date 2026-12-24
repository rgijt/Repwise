#!/usr/bin/env bash
# Tests for .github/team/run.sh. Run: bash .github/team/tests/run-test.sh
set -uo pipefail

RUN_SH="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/run.sh"
TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
cd "$TMP" && git init -q

# shellcheck source=../run.sh
source "$RUN_SH"
set +e

FAILS=0
check() { # name, expected, actual
  if [ "$2" == "$3" ]; then echo "ok   $1"
  else echo "FAIL $1"; diff <(printf '%s\n' "$2") <(printf '%s\n' "$3") | head -20; FAILS=$((FAILS + 1)); fi
}

# ---------- description helpers ----------

cat > orig.md <<'EOF'
**Currently**
Weights round to `0.25`.

| Weight | Shown |
| - | - |
| 91,2 | 91,25 |
EOF
printf '## 1. Completeness check\nAll there.\n' > spec1.md
printf '## 1. Completeness check\nRevised.\n' > spec2.md

check "original_request: plain body unchanged" "$(cat orig.md)" "$(original_request orig.md)"

spec_body spec1.md orig.md 1 > body1.md
check "spec_body v1: first line" "<!-- team-spec v1 -->" "$(head -n 1 body1.md)"
check "original_request: survives v1" "$(cat orig.md)" "$(original_request body1.md)"

original_request body1.md > orig-again.md
spec_body spec2.md orig-again.md 2 > body2.md
check "original_request: survives v2" "$(cat orig.md)" "$(original_request body2.md)"
check "spec_body v2: one original block" "1" "$(grep -c -- "$ORIG_START" body2.md)"
check "spec_body v2: spec included" "Revised." "$(grep -x Revised. body2.md)"

printf 'no newline at end' > orig-nonl.md
spec_body spec1.md orig-nonl.md 1 > body-nonl.md
check "original_request: no trailing newline" "no newline at end" "$(original_request body-nonl.md)"

check "spec_version: plain body" "0" "$(spec_version orig.md)"
check "spec_version: v2 body" "2" "$(spec_version body2.md)"

echo
if [ "$FAILS" -eq 0 ]; then echo "All tests passed"; else echo "$FAILS failed"; exit 1; fi
