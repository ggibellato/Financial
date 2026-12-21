# Clean up after a merge

The goal is a repo with only `main` and work still in progress, without losing anything and without breaking a session the user still wants.

## Why worktrees refuse to go

Every session keeps a `claude` process running, even when it is idle or finished, and that process sits in the session's worktree folder. Windows won't delete a folder a process is sitting in, **even an empty one**. A dev server, test run or terminal opened there does the same.

`git worktree remove` makes it worse: it deletes the contents, fails on the folder itself, and git then forgets the worktree. What is left is an empty or half-empty folder that git no longer lists, and a session that can't work any more.

So the order matters: **merge, close the session, then delete.**

## Steps

1. **Check that nothing would be lost.** For each worktree: its PR is merged, its branch tip is the commit that was merged, and `git status --porcelain` prints nothing. Keep any worktree that fails one of these and tell the user which.
2. **Close the sessions that are finished.** Closing a session needs the user's yes for the sessions you name, unless they already gave it when the session was opened.
   - *Desktop app:* archive it (`archive_session`). That ends the process and removes the worktree with its ignored files (`.env`, data copies). The conversation stays under archived sessions and can be reopened. Archiving a session also archives finished sessions it started, so detach any that should stay. If the user wants this every time, offer the app setting that archives a session when its PR closes.
   - *Terminal:* `claude stop <name>`, then `claude rm <name>`.
   - Never end a `claude` process by its id to free a folder. It may be a session the user is using, and it can hold unsaved work.
3. **Run the script** from the repo folder. `-WhatIf` previews it:
   ```powershell
   E:/dev/scripts/delete-branches.ps1
   ```
   It removes merged worktrees and branches, leftover folders in `.claude/worktrees` that git no longer lists, and `claude/...` branches already in `main`. It skips a folder in use and says so. The branch that `claude -w` creates (`worktree-<name>`) isn't covered: delete it with `git branch -d`.
4. **Check the result**: `git worktree list`, `git branch -vv` and the folders in `.claude/worktrees`. Tell the user what is gone and what stays, with the reason.

## When the user doesn't want to archive

Respect it; don't keep asking. Two choices, both fine:
- **Leave it.** Merged worktrees only cost disk space. The script removes them on a later run, once the sessions are closed.
- **Quit the desktop app** and run the script from a normal terminal before reopening it. This ends every session, this one included, so first check that none is still working. The conversations stay in the list, but those sessions can't carry on working, because their folders are gone.

Don't empty the folder of an open session to save space unless the user has agreed that the session won't be used again.

## Finding what holds a folder

If a folder is still in use after its session is closed, look for the process and tell the user what it is:
```powershell
Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like '*<folder name>*' } | Select-Object ProcessId, Name, CreationDate
```
If it lists nothing, a terminal or editor window opened in that folder is the usual cause; its command line doesn't name the folder. Stop only processes you started yourself.
