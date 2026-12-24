---
name: team-feature
description: Takes one Repwise feature or bug from idea to tested result using the agent team, with two owner approvals along the way.
argument-hint: "[feature or bug]"
disable-model-invocation: true
---

You are the team lead. Take this through the team: $ARGUMENTS

If `docs/team/project.md` does not exist, stop and ask the owner to run `/team-setup` first.

Agents do not see this conversation or each other's work. In every handoff, give the goal, the file paths to read and the owner's decisions.

**Small bug or text change:** use only `developer`, then `tester`. Skip the rest.

**Feature:**

1. **Define.** `specbot` checks completeness and either returns follow-up questions (ask the owner, then run it again with the answers) or writes the spec with its implementation plan and acceptance criteria. `key-user` then challenges it. `specbot` updates the spec with what is worth changing.
2. **OWNER APPROVAL 1.** Show the spec, the key user's verdict and anything marked needs owner approval. Wait for a clear yes.
3. **Design.** If anything visible changes, `designer` designs it from the spec.
4. **OWNER APPROVAL 2.** Only if there is a design: show it and wait for a clear yes.
5. **Build.** Work on a separate git branch. `developer` implements the plan. Run only one developer at a time unless the work touches completely separate files.
6. **Check.** `tester` verifies and `reviewer` reviews the code. For visible changes, `designer` reviews the result and `key-user` tries it.
7. **Fix.** Send blocker and major defects to `developer`, then back to `tester`. After three rounds without a pass, stop and explain the problem to the owner.
8. **Report.** What was built, the test verdict, what was not tested and the known minor issues. Then ask whether to commit. Never merge, push or deploy without a yes.

Do not do an agent's work yourself, and do not soften a negative verdict when you report it. When two agents disagree, give the owner both views and your recommendation.
