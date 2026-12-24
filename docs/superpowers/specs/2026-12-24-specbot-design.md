# SpecBot: a leaner spec phase for the GitHub team

**Date:** 2026-12-24
**Status:** Draft, awaiting owner approval

## Why

The spec phase is too expensive and the result has no clear structure. On issue #5 every spec version ran four agents (analyst, architect, developer, analyst again) and posted a ~12,000 character comment. Three versions meant 12 agent runs.

## What changes (owner's decisions)

- The analyst becomes **SpecBot**. It works in a fixed order: **completeness check, codebase localization, duplicate and history check, implementation plan, acceptance criteria**.
- The architect and developer **no longer review the spec**. SpecBot writes the implementation plan itself.
- **New issue template** with three parts: **Currently**, **I want**, **Examples**.
- SpecBot asks **follow-up questions** when the request is incomplete. When it has enough, it **rewrites the issue description** into the spec (option A). The owner's original text stays in a collapsed "Original request" block.
- **Every agent uses the caveman skill**, copied into the repo (option A, not the caveman CLI).
- Kept: nothing is built until the owner comments **agree**.

## Approaches considered

- **Spec location.** A: rewrite the issue description (chosen). B: post the spec as a comment, as today (rejected: the thread fills with long versions).
- **Caveman.** A: copy `SKILL.md` into `.claude/skills/caveman/`, pinned to commit `95227c7` (chosen). B: install the caveman CLI and proxy on the runner (rejected: a third-party proxy would handle the Claude token in an unattended pipeline).

## Flow

1. The owner opens an issue with the template and labels it `team`.
2. SpecBot runs once. Its answer starts with `STATUS: QUESTIONS` or `STATUS: SPEC`.
3. **Questions:** the script posts them as a comment (at most 5, numbered, each with a recommended answer) and sets `team:questions`. Any owner comment then runs SpecBot again. Comment **agree** to accept the recommended answers.
4. **Spec:** the script rewrites the issue description, posts a short "spec vN ready, comment **agree**" comment and sets `team:your-review`.
5. While in `team:your-review`: **agree** starts the build. Any other comment runs SpecBot once to revise the description.
6. The build reads the spec from the issue description. Everything after that is unchanged.

## Spec format (issue description)

```
<!-- team-spec vN -->
## 1. Completeness check     what was asked, what was assumed, answers to earlier questions
## 2. Codebase localization  files, components and stored data involved, with paths
## 3. Duplicates and history related issues, PRs, commits or earlier designs, or "none found"
## 4. Implementation plan    ordered steps with files; data or backup schema changes flagged for approval
## 5. Acceptance criteria    numbered AC1.., Given / When / Then, built from the owner's Examples
<details><summary>Original request</summary> ...owner's text, kept verbatim across versions... </details>
```

Target length: under 600 words, excluding the original request.

## Efficiency

- One SpecBot run per round instead of four.
- Sonnet, read-only tools, `--max-turns 40`.
- The script prepares the inputs in `.team-run/`: the issue, the owner's comments, the previous spec, and a list of all issues and PRs (agents never get the GitHub token).
- Caveman keeps agent-to-agent reports short. By its own rules, text posted to GitHub (issues, PRs, comments, questions) stays plain English.

## Files touched

- `.claude/agents/analyst.md` becomes `.claude/agents/specbot.md`.
- All agents in `.claude/agents/` load the caveman skill.
- New `.claude/skills/caveman/SKILL.md` with source and license note.
- `.github/ISSUE_TEMPLATE/team-feature.md` gets the new template.
- `.github/team/run.sh`: new spec flow and routing for `team:questions`; the build reads the spec from the description.
- `.github/team/SETUP.md`: add the `team:questions` label.
- `.claude/skills/team-feature/SKILL.md` and `team-setup/SKILL.md`: use `specbot`; the local flow no longer needs the architect step for planning.

## My calls (correct if wrong)

- The `architect.md` agent stays in the repo for big structural questions run locally, but the GitHub flow no longer uses it.
- At most 5 questions per round. If the owner answers only some, the recommended answers apply to the rest.
- Before relying on it, verify that `claude -p --agent` honours a `skills:` list in the agent's frontmatter. If it does not, the script tells each agent to load the caveman skill in its prompt.

## Not in scope

- The build, test and review loop stays as it is.
- Issue #5 and PR #6 stay in the old format.
