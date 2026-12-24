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

# ---------- GitHub stub ----------
# Answers `gh api <path> --jq <filter>` from issue.json / comments.json and records posted comments.

gh() {
  local path='' filter='.' a prev=''
  if [ "$1" = issue ] && [ "$2" = comment ]; then echo "comment" >> said.log; return 0; fi
  for a in "$@"; do
    [[ "$a" == 'labels[]='* ]] && echo "${a#labels[]=}" >> labels.log
    [[ "$a" == repos/* ]] && path=$a
    [ "$prev" = --jq ] && filter=$a
    prev=$a
  done
  case "$path" in
    */comments*) jq -r "$filter" comments.json ;;
    */labels*) return 0 ;;
    repos/*/issues/*) jq -r "$filter" issue.json ;;
  esac
}
export -f gh 2>/dev/null

REPO=owner/repo; APPROVER=owner; BOT='github-actions[bot]'
issue_json() { # labels (space separated), body
  jq -n --arg l "$1" --arg b "$2" '{labels: ($l | split(" ") | map({name: .})), body: $b, title: "T"}' > issue.json
}
comments_json() { # pairs of: author, created_at, body
  local out='[]'
  while [ $# -gt 0 ]; do
    out=$(jq --arg u "$1" --arg t "$2" --arg b "$3" '. + [{user: {login: $u}, created_at: $t, body: $b}]' <<< "$out")
    shift 3
  done
  echo "$out" > comments.json
}
route_mode() { # comment, comment time
  : > out.txt; GITHUB_OUTPUT=out.txt EVENT=issue_comment NUMBER=7 IS_PR=no COMMENT="$1" COMMENT_AT="$2" route > /dev/null
  sed -n 's/^mode=//p' out.txt
}

# ---------- route ----------

issue_json "team team:questions" "plain"
comments_json "$BOT" 2026-12-24T10:00:00Z "$QUESTIONS_MARK
1. Which unit?"
check "route: agree on questions goes to SpecBot" "spec" "$(route_mode agree 2026-12-24T11:00:00Z)"
check "route: partial answer goes to SpecBot" "spec" "$(route_mode '1. kg only' 2026-12-24T11:00:00Z)"

issue_json "team team:your-review" "<!-- team-spec v2 -->"
comments_json "$BOT" 2026-12-24T10:00:00Z "$SPEC_MARK
spec v2 ready"
check "route: agree after newest spec builds" "build" "$(route_mode Agree 2026-12-24T11:00:00Z)"
rm -f said.log
check "route: agree before newest spec is refused" "none" "$(route_mode agree 2026-12-24T09:00:00Z)"
check "route: refused agree tells the owner" "comment" "$(cat said.log 2>/dev/null)"
check "route: change request revises" "spec" "$(route_mode 'use lbs too' 2026-12-24T11:00:00Z)"

# ---------- latest_spec ----------

ISSUE=7
issue_json "team" "<!-- team-spec v2 -->

## 1. Completeness check"
check "latest_spec body: from the description" "<!-- team-spec v2 -->

## 1. Completeness check" "$(latest_spec body)"

issue_json "team" "**What do you want?** old format"
comments_json "$BOT" 2026-12-22T10:00:00Z "$SPEC_MARK
old spec"
check "latest_spec body: old format falls back to comment" "$SPEC_MARK
old spec" "$(latest_spec body)"

# ---------- spec_status ----------

printf '**STATUS: SPEC**\n## 1.\n' > s1.md; printf '\nSTATUS: QUESTIONS\n1. x\n' > s2.md; printf 'Here is the spec\n' > s3.md
check "spec_status: SPEC in bold" "SPEC" "$(spec_status s1.md)"
check "spec_status: QUESTIONS after blank line" "QUESTIONS" "$(spec_status s2.md)"
spec_status s3.md > /dev/null; check "spec_status: no status fails" "1" "$?"

# ---------- review fixes ----------

# CRLF from the GitHub web editor
issue_json "team" "$(printf '<!-- team-spec v3 -->\r\n\r\n## 1. x\r\n\r\n<details><summary>Original request</summary>\r\n\r\n%s\r\nkeep me\r\n%s\r\n\r\n</details>' "$ORIG_START" "$ORIG_END")"
issue_body > crlf.md
check "issue_body: CRLF stripped, version kept" "3" "$(spec_version crlf.md)"
check "issue_body: CRLF stripped, original kept" "keep me" "$(original_request crlf.md)"

# owner added a note above the marker
issue_json "team" "Note from owner
<!-- team-spec v2 -->

## 1. x"
comments_json "$BOT" 2026-12-24T10:00:00Z "$SPEC_MARK
@owner, spec v2 is in the issue description."
check "latest_spec body: marker not on first line" "Note from owner
<!-- team-spec v2 -->

## 1. x" "$(latest_spec body)"
issue_body > note.md
check "spec_version: marker not on first line" "2" "$(spec_version note.md)"

# a failed questions round goes back to questions, not to your-review
MODE=spec RUN_URL=u
comments_json "$BOT" 2026-12-24T10:00:00Z "$SPEC_MARK
spec v1 ready" "$BOT" 2026-12-24T11:00:00Z "$QUESTIONS_MARK
1. Which?"
rm -f labels.log; failed > /dev/null 2>&1
check "failed: during questions round keeps questions" "team:questions" "$(cat labels.log)"
comments_json "$BOT" 2026-12-24T10:00:00Z "$QUESTIONS_MARK
1. Which?" "$BOT" 2026-12-24T11:00:00Z "$SPEC_MARK
spec v1 ready"
rm -f labels.log; failed > /dev/null 2>&1
check "failed: revision after spec goes to your-review" "team:your-review" "$(cat labels.log)"
comments_json
rm -f labels.log; failed > /dev/null 2>&1
check "failed: first spec run goes to stuck" "team:stuck" "$(cat labels.log)"

# old questions are only passed while they are open
comments_json "$BOT" 2026-12-24T11:00:00Z "$QUESTIONS_MARK
1. Which?"
check "open_questions: open while labelled" "$QUESTIONS_MARK
1. Which?" "$(open_questions "team:questions")"
check "open_questions: closed round passes nothing" "" "$(open_questions "team:your-review")"

echo
if [ "$FAILS" -eq 0 ]; then echo "All tests passed"; else echo "$FAILS failed"; exit 1; fi
