# Set up the Repwise team on GitHub

Instructions for Claude Code, running locally in the Repwise repository. The owner asked for this setup. Show the owner what you are about to change on GitHub before you do it.

1. **Check** that `gh auth status` works, and that the owner has admin access to the repository. Find the default branch.
2. **Project brief.** If `docs/team/project.md` does not exist, follow `.claude/skills/team-setup/SKILL.md` steps 1 to 3 to make it.
3. **Adapt `.github/team/install.sh`** to the real stack, folders and versions. After it has run, the build, lint and test commands from the brief must work on a clean Ubuntu machine. If the project needs something Ubuntu cannot do, such as an iOS build, tell the owner what the team will not be able to test, or propose `runs-on: macos-latest` and mention that it uses more Actions minutes. Remove the Playwright lines if the app cannot run in a browser.
4. **Check `.gitignore`** covers `.env` files, build output and dependencies, because the team commits every new file that is not ignored.
5. **Labels:**
   ```
   gh label create team --color 5319E7 --description "Hand this issue to the Repwise team" --force
   gh label create team:questions --color 1D76DB --force
   gh label create team:working --color FBCA04 --force
   gh label create team:your-review --color D93F0B --force
   gh label create team:pr-ready --color 0E8A16 --force
   gh label create team:stuck --color B60205 --force
   ```
6. **Let Actions open pull requests:**
   ```
   gh api -X PUT repos/{owner}/{repo}/actions/permissions/workflow -f default_workflow_permissions=read -F can_approve_pull_request_reviews=true
   ```
   First read the current value of `default_workflow_permissions` with a GET on the same path, and keep it if other workflows depend on it.
7. **Approver.** If the repository belongs to an organisation, ask for the owner's GitHub username and run `gh variable set TEAM_APPROVER --body <username>`.
8. **Claude token.** Ask the owner to do this themselves in a normal terminal, not in this chat:
   ```
   claude setup-token
   gh secret set CLAUDE_CODE_OAUTH_TOKEN
   ```
   The second command asks for the token from the first. Never ask for the token in chat. Afterwards check with `gh secret list` that the name is there.
9. **Commit** `.claude/`, `.github/` and `docs/team/` on a branch and open a pull request. The workflow only works after it is merged to the default branch.
10. **Try it** with a very small issue, made with the "Team feature" template.
