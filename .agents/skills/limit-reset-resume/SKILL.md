---
name: limit-reset-resume
description: >-
  Checkpoint and resume long-running multi-game translation work cleanly across
  usage/rate-limit resets. Use whenever starting, checkpointing, pausing, or
  resuming translation work in this repository (especially via a scheduled
  automation after a quota/limit reset).
---

# Limit-Reset Resume Workflow

This skill keeps long-running translation work in `g-mode-smt-translations` resumable with zero lost progress across rate-limit or quota resets.

## Source of Truth

Always read and maintain `PROGRESS.md` at the repository root before starting work and after finishing each logical batch (e.g. one script/table, one extraction tool, one verification step, or one game).

## Resume Procedure (When Invoked After a Reset)

1. **Read state:** Read `PROGRESS.md` and run `git status` + `git log -n 5 --oneline`.
2. **Verify environment:** Confirm `.venv\Scripts\python.exe` exists and `UnityPy` imports cleanly.
3. **Locate next task:** Pick the first game in `PROGRESS.md` whose status is not `done` (queue order: `SMT20XX` -> `LastBibleTestament` -> `LastBibleTestament2` -> `LastBibleTestament3`).
4. **Execute in small, checkpointed batches:**
   - Work in bounded units (e.g. 100–300 strings or one data table at a time) so partial progress is always saved to disk.
   - Update the relevant `games/<Game>/strings/*.tsv` file immediately after each batch.
   - Run format/width validation checks for that batch before marking it complete.
5. **Checkpoint after every batch:**
   - Update `PROGRESS.md` with the exact next file/offset/line to continue from and any open issues.
   - Commit checkpointed work locally (`git add PROGRESS.md games/ tools/ && git commit -m "chore(<game>): checkpoint <batch>"`). Push if a GitHub remote is configured.
6. **Handle approaching limits or errors:**
   - If a tool call returns a rate-limit / quota error, stop immediately without retrying in a tight loop.
   - Save any in-memory progress to disk, update `PROGRESS.md` with `Status: paused (limit)` and the exact resume pointer, commit if safe, and exit cleanly.
7. **On game completion:**
   - Mark the game `done` in `PROGRESS.md`.
   - Build and verify the patch artifact for that game.
   - If email notifications are configured (e.g., Gmail plugin connected), send the completion email to the user's configured address and record `Email Sent: yes (<timestamp>)` in `PROGRESS.md`.
   - Immediately move to the next game in the queue.

## Automatic Resume Note

An agent session cannot wake itself up after its own quota is exhausted. To resume automatically after limit resets, pair this skill with a scheduled automation (use `/automation` or the `automation` skill) that runs on your desired interval (e.g. hourly or every few hours) with `--reuse-conversation` and invokes this skill:

```text
Follow the limit-reset-resume skill in this workspace: read PROGRESS.md and continue translating from the exact next pending batch.
```
