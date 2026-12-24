#!/usr/bin/env bash
# Runs the Repwise team on one GitHub issue. Called by .github/workflows/repwise-team.yml.
#   run.sh route    decide what a label or comment means
#   run.sh spec     SpecBot asks follow-up questions or writes the spec into the issue description
#   run.sh build    developer -> tester, reviewer, key user -> fixes -> pull request
#   run.sh failed   tell the owner that a run broke
set -euo pipefail

MAX_ROUNDS=3                # check rounds before the team asks for help
MAX_TURNS=200               # limit per agent run
SPEC_TURNS=40               # limit per SpecBot run
W=.team-run                 # scratch folder, never committed
SPEC_MARK='<!-- team-spec -->'       # starts the "spec ready" comment (and old-format spec comments)
BODY_MARK='<!-- team-spec v'          # first line of an issue description that holds a spec
ORIG_START='<!-- original-start -->'
ORIG_END='<!-- original-end -->'
QUESTIONS_MARK='<!-- team-questions -->'
BOT='github-actions[bot]'
STATES='questions your-review working pr-ready stuck'

mkdir -p "$W"
grep -qxF "$W/" .git/info/exclude 2>/dev/null || echo "$W/" >> .git/info/exclude

# ---------- GitHub helpers ----------

comments() { # number, jq filter
  gh api --paginate "repos/$REPO/issues/$1/comments?per_page=100" --jq "$2"
}

say() { # issue number, file
  head -c 60000 "$2" > "$W/out.md"
  gh issue comment "$1" --repo "$REPO" --body-file "$W/out.md" > /dev/null
}

set_state() {
  local s
  for s in $STATES; do
    [ "$s" = "$1" ] || gh api -X DELETE "repos/$REPO/issues/$ISSUE/labels/team:$s" > /dev/null 2>&1 || true
  done
  gh api -X POST "repos/$REPO/issues/$ISSUE/labels" -f "labels[]=team:$1" > /dev/null
}

issue_body() { # the issue description, with CRLF from the web editor made LF
  gh api "repos/$REPO/issues/$ISSUE" --jq '.body // ""' | tr -d '\r'
}

latest_spec() { # field: body or created_at
  if [ "$1" = body ]; then
    local body
    body=$(issue_body)
    if grep -qE '^<!-- team-spec v[0-9]+ -->$' <<< "$body"; then printf '%s\n' "$body"; return; fi
  fi
  # created_at, or an issue from before SpecBot: the newest comment that starts with SPEC_MARK
  comments "$ISSUE" ".[] | select(.user.login == \"$BOT\" and (.body | startswith(\"$SPEC_MARK\"))) | .$1 | @base64" \
    | tail -n 1 | base64 -d
}

owner_comments() { # number
  comments "$1" ".[] | select(.user.login == \"$APPROVER\") | \"### \(.created_at)\n\(.body)\n\""
}

last_bot_mark() { # "questions" or "spec": which kind of team comment is newest, empty if none
  comments "$ISSUE" ".[] | select(.user.login == \"$BOT\") | .body
    | if startswith(\"$QUESTIONS_MARK\") then \"questions\" elif startswith(\"$SPEC_MARK\") then \"spec\" else empty end" \
    | tail -n 1
}

open_questions() { # labels before this run: the newest questions comment, only while that round is open
  grep -qx 'team:questions' <<< "$1" || return 0
  comments "$ISSUE" ".[] | select(.user.login == \"$BOT\" and (.body | startswith(\"$QUESTIONS_MARK\"))) | .body | @base64" \
    | tail -n 1 | base64 -d
}

pr_number() {
  gh pr list --repo "$REPO" --head "$BRANCH" --state open --json number --jq '.[0].number // empty'
}

# ---------- Issue description helpers ----------

original_request() { # body file: the owner's original text, kept verbatim across spec versions
  if grep -qxF -- "$ORIG_START" "$1"; then
    awk -v s="$ORIG_START" -v e="$ORIG_END" '$0 == e {f=0} f {print} $0 == s {f=1}' "$1"
  else cat "$1"; fi
}

spec_version() { # body file: N from "<!-- team-spec vN -->", else 0
  local n
  n=$(sed -nE 's/^<!-- team-spec v([0-9]+) -->$/\1/p' "$1" | head -n 1)
  echo "${n:-0}"
}

spec_body() { # spec file, original file, version
  printf '%s%s -->\n\n' "$BODY_MARK" "$3"
  cat "$1"
  printf '\n\n<details><summary>Original request</summary>\n\n%s\n' "$ORIG_START"
  cat "$2"
  [ -z "$(tail -c 1 "$2")" ] || echo
  printf '%s\n\n</details>\n' "$ORIG_END"
}

# ---------- Agent helper ----------

READ='Read,Glob,Grep,Bash(git log:*),Bash(git diff:*),Bash(git show:*)'
CODE='Read,Glob,Grep,Write,Edit,Bash'

caveman_rules() { # the caveman skill, inlined: `claude -p --agent` does not preload frontmatter skills
  [ -f .claude/skills/caveman/SKILL.md ] || return 0
  printf '\n## Style: caveman skill (always on)\n'
  awk 'NR==1 && /^---$/ {f=1; next} f && /^---$/ {f=0; next} !f' .claude/skills/caveman/SKILL.md
}

ask() { # agent, allowed tools, report file, [max turns]; prompt on stdin
  echo "::group::$1 -> $3"
  { cat; printf '\n%s\n' "You are running unattended in GitHub Actions. Nobody can answer questions during the run.
If docs/team/project.md exists, read it first. Do not commit, push or call GitHub; the script does that.
Do not write a report file, whatever your role description says: your final answer IS the report, and it is posted as is. Write it in Markdown, without any introduction."
    caveman_rules; } > "$W/prompt.md"
  # The agents never get the GitHub token.
  env -u GH_TOKEN claude -p --agent "$1" --allowedTools "$2" --max-turns "${4:-$MAX_TURNS}" < "$W/prompt.md" > "$3"
  cat "$3"
  echo "::endgroup::"
  [ -s "$3" ] || { echo "$1 returned nothing"; exit 1; }
}

first_line() { awk 'NF && !d {print; d=1}' "$1" | tr -d '*#`\r'; }

spec_status() { # report file: QUESTIONS or SPEC from the first line, else fail
  [[ "$(first_line "$1")" =~ ^[[:space:]]*STATUS:[[:space:]]*(QUESTIONS|SPEC)[[:space:].]*$ ]] || return 1
  echo "${BASH_REMATCH[1]}"
}

passed() { # a missing or unclear verdict counts as a fail
  [[ "$(first_line "$1")" =~ ^[[:space:]]*VERDICT:[[:space:]]*PASS[[:space:].]*$ ]]
}

details() { # title, file
  printf '\n<details><summary>%s</summary>\n\n' "$1"; head -c 14000 "$2"; printf '\n\n</details>\n'
}

commit_push() { # message
  git add -A
  # The team may not change its own rules or the workflows.
  git reset -q -- .github .claude 2>/dev/null || true
  git checkout -q -- .github .claude 2>/dev/null || true
  git diff --cached --quiet || git commit -q -m "$1"
  git push -q "${PUSH_URL:-https://x-access-token:${GH_TOKEN}@github.com/${REPO}.git}" "HEAD:refs/heads/$BRANCH"
}

# ---------- Commands ----------

route() {
  local mode=none text labels spec_at
  ISSUE=$NUMBER
  finish() { { echo "mode=$1"; echo "issue=$ISSUE"; } >> "$GITHUB_OUTPUT"; echo "Issue $ISSUE: $1"; }

  if [ "$EVENT" = issues ]; then finish spec; return; fi

  if [ "$IS_PR" = yes ]; then
    BRANCH=$(gh pr view "$NUMBER" --repo "$REPO" --json headRefName --jq .headRefName)
    [[ "$BRANCH" =~ ^team/issue-([0-9]+)$ ]] || { ISSUE=; finish none; return; }
    ISSUE=${BASH_REMATCH[1]}
  fi

  labels=$(gh api "repos/$REPO/issues/$ISSUE" --jq '.labels[].name')
  text=$(printf '%s' "$COMMENT" | tr '[:upper:]' '[:lower:]' | tr -d '\r' | tr '\n' ' ' | sed -E 's/[.!, ]+$//; s/^[ ]+//')

  if grep -qx 'team:questions' <<< "$labels" && [ "$IS_PR" = no ]; then
    mode=spec   # answers, partial answers or "agree" all go back to SpecBot
  elif grep -qx 'team:your-review' <<< "$labels" && [ "$IS_PR" = no ]; then
    case "$text" in
      agree|'i agree'|agreed|approve|/approve|approved|akkoord|lgtm)
        spec_at=$(latest_spec created_at)
        if [[ "$COMMENT_AT" < "$spec_at" ]]; then
          echo "The spec changed after you wrote that. Please read the newest version and comment **agree** again." > "$W/m.md"
          say "$ISSUE" "$W/m.md"
        else mode=build; fi ;;
      *) mode=spec ;;
    esac
  elif grep -qx 'team:pr-ready' <<< "$labels"; then
    [[ "$text" == /change* ]] && mode=build
  elif grep -qx 'team:stuck' <<< "$labels"; then
    if [ -n "$(latest_spec created_at)" ]; then mode=build; else mode=spec; fi
  fi
  finish "$mode"
}

spec() {
  local status v labels
  labels=$(gh api "repos/$REPO/issues/$ISSUE" --jq '.labels[].name')
  set_state working
  issue_body > "$W/body.md"
  { printf '# %s\n\n' "$(gh api "repos/$REPO/issues/$ISSUE" --jq .title)"; original_request "$W/body.md"; } > "$W/issue.md"
  owner_comments "$ISSUE" > "$W/owner-comments.md"
  if [ "$(spec_version "$W/body.md")" -gt 0 ]; then cp "$W/body.md" "$W/previous-spec.md"; else : > "$W/previous-spec.md"; fi
  open_questions "$labels" > "$W/questions.md"
  {
    gh issue list --repo "$REPO" --state all --limit 300 --json number,title,state \
      --jq ".[] | select(.number != $ISSUE) | \"#\(.number) [issue \(.state)] \(.title)\""
    gh pr list --repo "$REPO" --state all --limit 100 --json number,title,state,headRefName \
      --jq '.[] | "#\(.number) [PR \(.state)] \(.title) (\(.headRefName))"'
  } > "$W/related.md"

  ask specbot "$READ" "$W/specbot.md" "$SPEC_TURNS" <<EOF
Work out GitHub issue #$ISSUE.
- $W/issue.md: the owner's request (Currently / I want / Examples)
- $W/owner-comments.md: the owner's comments, oldest first; the newest win (may be empty)
- $W/questions.md: your last follow-up questions (may be empty). If the owner answered "agree", or left a question unanswered, use your recommended answer.
- $W/previous-spec.md: the current spec, if any. Revise it for the owner's newest comments.
- $W/related.md: all other issues and PRs, for the duplicate and history check
EOF

  status=$(spec_status "$W/specbot.md") || { echo "SpecBot answer has no STATUS line"; exit 1; }
  awk 'NF && !d {d=1; next} d' "$W/specbot.md" > "$W/answer.md"

  if [ "$status" = QUESTIONS ]; then
    {
      echo "$QUESTIONS_MARK"
      echo "@$APPROVER, SpecBot needs a few answers before it writes the spec. Answer in one comment; unanswered questions take the recommended answer. Comment **agree** to accept all recommendations."
      echo
      cat "$W/answer.md"
    } > "$W/comment.md"
    say "$ISSUE" "$W/comment.md"
    set_state questions
    return
  fi

  v=$(( $(spec_version "$W/body.md") + 1 ))
  original_request "$W/body.md" > "$W/original.md"
  spec_body "$W/answer.md" "$W/original.md" "$v" | head -c 60000 > "$W/new-body.md"
  gh api -X PATCH "repos/$REPO/issues/$ISSUE" -F "body=@$W/new-body.md" > /dev/null
  {
    echo "$SPEC_MARK"
    echo "@$APPROVER, spec v$v is in the issue description. Comment **agree** to start building; any other comment asks SpecBot for a revision."
  } > "$W/comment.md"
  say "$ISSUE" "$W/comment.md"
  set_state your-review
}

build() {
  local round r pr title ok
  BRANCH="team/issue-$ISSUE"
  set_state working
  git config user.name "$BOT"
  git config user.email '41898282+github-actions[bot]@users.noreply.github.com'

  latest_spec body > "$W/spec.md"
  [ -s "$W/spec.md" ] || { echo "No spec found on issue $ISSUE"; exit 1; }
  title=$(gh api "repos/$REPO/issues/$ISSUE" --jq .title)

  local url="${PUSH_URL:-https://x-access-token:${GH_TOKEN}@github.com/${REPO}.git}"
  if git fetch -q "$url" "refs/heads/$BRANCH" 2>/dev/null; then
    git checkout -q -B "$BRANCH" FETCH_HEAD
  else
    git checkout -q -B "$BRANCH"
  fi

  pr=$(pr_number)
  {
    owner_comments "$ISSUE"
    if [ -n "$pr" ]; then
      echo "## On the pull request"
      owner_comments "$pr"
      gh api --paginate "repos/$REPO/pulls/$pr/comments?per_page=100" \
        --jq ".[] | select(.user.login == \"$APPROVER\") | \"### \(.created_at) \(.path):\(.line // \"\")\n\(.body)\n\""
    fi
  } > "$W/owner-comments.md"

  ask developer "$CODE" "$W/dev.md" <<EOF
Build issue #$ISSUE completely. The approved spec, with SpecBot's implementation plan and acceptance criteria, is $W/spec.md. The owner's comments, oldest first, are in $W/owner-comments.md; newer ones win over the spec.
This branch may already contain earlier work: check git log and git diff $BASE...HEAD, then continue from there and handle the newest comments.
Run the build, lint and tests before you finish.
If you cannot continue without a decision from the owner, start your answer with the line STATUS: BLOCKED and state the question. Otherwise return a summary for the pull request: what changed for the user, what changed in the code, and the checks you ran with their results.
EOF
  commit_push "$title (#$ISSUE)"

  if [[ "$(first_line "$W/dev.md")" == *"STATUS: BLOCKED"* ]]; then
    { echo "@$APPROVER, the developer needs a decision. Answer in a comment and the work continues."; echo; head -c 50000 "$W/dev.md"; } > "$W/m.md"
    say "$ISSUE" "$W/m.md"; set_state stuck; return
  fi
  if git diff --quiet "$BASE...HEAD"; then
    { echo "@$APPROVER, the developer finished without changing any code. Comment with guidance to try again."; echo; head -c 50000 "$W/dev.md"; } > "$W/m.md"
    say "$ISSUE" "$W/m.md"; set_state stuck; return
  fi

  local verdict="Start your answer with exactly one line: VERDICT: PASS or VERDICT: FAIL. The approved spec is $W/spec.md, the owner's later comments are in $W/owner-comments.md, and the change is git diff $BASE...HEAD. Keep the report under 500 words."
  for round in $(seq 1 "$MAX_ROUNDS"); do
    echo "Check round $round of $MAX_ROUNDS"
    rm -rf "$W/screens"; mkdir -p "$W/screens"

    ask tester "$CODE" "$W/tester.md" <<EOF
Test the work for issue #$ISSUE. $verdict
Run the real app if you can. If it runs in a browser, Playwright with Chromium may be installed globally: use a 390 x 844 screen and save screenshots of every changed screen and state in $W/screens/ with clear names. You may add tests, but do not change application code.
FAIL when an acceptance criterion fails, a check breaks, or there is a blocker or major defect. If a criterion could not be tested, say so clearly near the top.
EOF
    commit_push "Add tests for #$ISSUE"

    ask reviewer "$READ" "$W/reviewer.md" <<EOF
Review the code for issue #$ISSUE. $verdict
FAIL only for problems that must be fixed before merging. List the rest as suggestions.
EOF

    ask key-user "$READ" "$W/key-user.md" <<EOF
Try the finished feature for issue #$ISSUE. $verdict
Look at the screenshots in $W/screens/ first; if there are none, work from the code and say so in the second line.
FAIL only when one of your people cannot complete the main task, or the result does not do what the spec promised. List other wishes as suggestions.
EOF

    ok=yes
    for r in tester reviewer key-user; do passed "$W/$r.md" || ok=no; done
    [ "$ok" = yes ] && break
    [ "$round" -lt "$MAX_ROUNDS" ] || break

    ask developer "$CODE" "$W/fix.md" <<EOF
The checks for issue #$ISSUE found problems. Reports: $W/tester.md, $W/reviewer.md and $W/key-user.md. Approved spec: $W/spec.md.
Fix everything that caused a FAIL. Leave suggestions alone unless they are trivial and safe. Do not go beyond the spec. Run the build, lint and tests again.
Return what you fixed, and any finding you disagree with and why.
EOF
    commit_push "Fix review findings for #$ISSUE (round $round)"
  done

  reports() {
    details "Tester" "$W/tester.md"; details "Reviewer" "$W/reviewer.md"; details "Key user (simulated)" "$W/key-user.md"
  }

  if [ "$ok" != yes ]; then
    {
      echo "@$APPROVER, the work did not pass all checks after $MAX_ROUNDS rounds, so it is not presented as finished."
      echo "The code is on branch \`$BRANCH\`. Comment with guidance and the team continues."
      reports
    } > "$W/m.md"
    say "$ISSUE" "$W/m.md"; set_state stuck; return
  fi

  {
    echo "Closes #$ISSUE"
    echo
    head -c 14000 "$W/dev.md"
    printf '\n\n## Checks\n\nTester, reviewer and key user all passed commit %s in round %s of %s.\n' "$(git rev-parse HEAD)" "$round" "$MAX_ROUNDS"
    reports
    printf '\n---\nWant something different? Comment here with `/change` followed by what you want.\n'
  } > "$W/pr.md"

  if [ -n "$pr" ]; then
    gh api -X PATCH "repos/$REPO/pulls/$pr" -F "body=@$W/pr.md" > /dev/null
    echo "@$APPROVER, your changes are in and all three checks passed again. The description has the new reports." > "$W/m.md"
    say "$pr" "$W/m.md"
  else
    gh pr create --repo "$REPO" --base "$BASE" --head "$BRANCH" --title "$title" --body-file "$W/pr.md" --label team
    pr=$(pr_number)
    echo "@$APPROVER, finished: #$pr has passed the tester, reviewer and key user, and is ready for you." > "$W/m.md"
    say "$ISSUE" "$W/m.md"
  fi
  set_state pr-ready
}

failed() {
  # Keep unfinished work, so a retry continues instead of starting over.
  BRANCH="team/issue-$ISSUE"
  if [ "$(git branch --show-current)" = "$BRANCH" ]; then commit_push "Unfinished work for #$ISSUE" || true; fi
  echo "@$APPROVER, this run stopped with an error, for example a usage limit or a failed install. [See the log]($RUN_URL). Comment **retry** to continue." > "$W/m.md"
  say "$ISSUE" "$W/m.md"
  # A failed spec run goes back to where it was: open questions, or the last spec version.
  local mark=''
  [ "$MODE" != spec ] || mark=$(last_bot_mark)
  case "$mark" in
    questions) set_state questions ;;
    spec) set_state your-review ;;
    *) set_state stuck ;;
  esac
}

if [[ "${BASH_SOURCE[0]}" == "$0" ]]; then "$1"; fi
