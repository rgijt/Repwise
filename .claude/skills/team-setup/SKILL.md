---
name: team-setup
description: One-time setup for the Repwise agent team. Studies the codebase and writes the shared project brief every agent reads.
disable-model-invocation: true
---

Prepare this project for the Repwise agent team. Do not change application code.

1. Study the codebase: stack, structure, how data is stored, how to run, build and test it, and the features that exist.
2. Write `docs/team/project.md`, at most about one page:
   - What Repwise is and who it is for
   - Features that work today
   - Stack, main folders and where workout data is stored
   - Exact commands to run, build, lint and test, each one tried
   - Visual direction as found in the code: colours, fonts, shared components
   - Conventions to follow
   Mark anything uncertain as "to confirm".
3. Ask the owner, in one go: who the real users are, what "the next level" means for Repwise (more users, better features, app store release or income), what must not change, and which design direction was chosen. The earlier home screen options were Ember, Cobalt, Violet and Paper. Add the answers to the brief.
4. Have the `architect` agent review technical health, the `tester` agent review test coverage, and the `key-user` agent review the current experience. Run them in parallel. They report back and write no files in this step.
5. Pass their findings to the `analyst` agent to write `docs/team/backlog.md`: at most ten items, ordered by value against effort, each with one line of reasoning.
6. Show the owner the top three and recommend one to start with, using `/team-feature`.
