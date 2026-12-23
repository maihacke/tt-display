# Working rules (keep this file short)

ttdisplay drives a TT 2.1" round LCD (USB 264A:233C). C# tool in `src/`.

## Principles
- KISS. The smallest change that solves the problem. No new dependency, layer or option without a reason.
- Low footprint: memory and CPU use are design criteria (limits: SPEC S5). Prefer what costs nothing while idle.
- Evidence before fixes: reproduce or measure first, then change, then measure again.
- Say what was not tested.

## README
- Write for end users. Technical details belong only in a `Development` section at the end.
- Installation comes first, with manual steps; it is what most readers look for.
- Keep it short and uncluttered: no feature lists or detail a user does not need to act on.
- Keep the credits to the projects this builds on.

## Loop
Before a phase, read its steps: `.claude/skills/<design|dev|qa>/SKILL.md` (plain Markdown, for any agent).
1. **Design** (`design`) - spec line in `docs/SPEC.md`, short design, ADR only if costly to undo. Overview: `docs/DESIGN.md`.
   New designs and UI changes: show a picture or sketch first and ask; implement only after the user's OK.
2. **Dev** (`dev`) - reproduce, smallest diff, one topic per commit.
3. **QA** (`qa`) - `tools\qa.ps1` plus the manual checks of the spec. Test designs with mocked temperatures
   (previews), not by loading the PC. The load test (`tools\loadtest.ps1 -Priority High`) is only for changes to the
   communication with the display.
4. **Deploy** - see below.

## Build and deploy
    Stop-ScheduledTask ttdisplay
    Stop-Process -Name ttdisplay -ErrorAction SilentlyContinue   # the task can leave the exe running and locked
    .\tools\build.ps1                     # -> dist\
    Start-ScheduledTask ttdisplay
    Get-Content work\ttdisplay.log -Tail 5
Autostart or task settings changed: run `tools\install_task.ps1` elevated.
That is the developer setup (the task runs `dist\`). Installed setup: `tools\setup.ps1 [install|uninstall]`
(Program Files, asks for admin rights).

## Release
Note changes under `## Unreleased` in `CHANGELOG.md`, commit, then:
`tools\release.ps1 patch|minor|major` (version, checks, zip, private-content scan, commit and tag; local only), then
`tools\release.ps1 publish` (push and GitHub release; asks first). **Only run `publish` after the user's explicit yes.**
Agents ask in the chat: show what goes out and where, and after the yes run `publish -Confirmed`; never pass it before.
Rollback: `git checkout <commit> -- src tools`, build again.

## Guard rails
- **NEVER PUBLISH WITHOUT THE USER'S EXPLICIT APPROVAL.** No `git push`, no new remote or repository, no release,
  package or gist upload, no change of visibility to public, no sending or posting of project files anywhere.
  Show first what would be published and where, then wait for a clear yes. Approval covers that one action only;
  "commit", "deploy" or "build a release" is not approval to publish.
- **Check for private content before every push or publish**, including history that goes along (`git log -p`), release
  files and their metadata: personal data (names, email, user name and paths like `C:\Users\...`), serial numbers,
  passwords, tokens and keys, logs, screenshots, vendor files, captures, media of unknown licence. Report what was
  searched and what was found, then ask. Anything private found means: do not publish until the user has decided.
- Never flash firmware. Only write the commands listed in `docs/PROTOCOL.md`.
- Only one program may write to the display (TT RGB Plus must stay closed).
- Commit and push only when asked. No vendor files or captures in git.
- Elevation (UAC) is confirmed by the user, never worked around.
