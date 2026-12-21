# Translation Progress & Resume Checkpoint

- **Game Queue Order:** `SMT20XX` -> `LastBibleTestament` -> `LastBibleTestament2` -> `LastBibleTestament3`
- **Patch Architecture:** BepInEx 5 + HarmonyX with JP->EN `.tsv` lookup tables (modeled on `shin-megami-tensei-tokyo-requiem-english-patch` and `dds-avatar-tuner-english-patch`)
- **Email Notification on Game Completion:** Pending (Gmail plugin not yet installed; install `antigravity-plugins-official/plugin/gmail` to enable)
- **GitHub Remote:** Pending (`gh` CLI not yet installed/authenticated; git author identity not yet set)
- **Private Repo `game_files/` Upload:** Enabled in `.gitignore` per user request (largest file is 31.8 MB; total ~616 MB)

## Queue Status

| # | Game | Status | Current Phase | Next Resume Pointer | Email Sent |
|---|---|---|---|---|---|
| 1 | `SMT20XX` | `in_progress` | **ALL TRANSLATION TABLES 100% DONE!** (`names_demon`, `names_skill`, `names_item`, `system`, `events_000_535`, `story_0000_1420` — ~2,900+ entries!) | Build & verify BepInEx/Harmony runtime plugin (`games/SMT20XX/plugin/`) + test in-game | No |
| 2 | `LastBibleTestament` | `pending` | Extracted raw `0.jar`–`6.jar` | Unpack `0.jar`–`4.jar` and locate text tables | No |
| 3 | `LastBibleTestament2` | `pending` | Extracted raw `0.jar`, `2.jar`, `4.jar`–`6.jar` | Unpack `0.jar`, `2.jar`, `4.jar` and locate text tables | No |
| 4 | `LastBibleTestament3` | `pending` | Extracted 167 raw `TextAsset`s (`scr*.scb`, `*.dat`, `m*.dat`) | Disassemble `SCB001` script bytecode (`scr000.scb`+) | No |

## Checkpoints Log

- `2026-12-20`: Initial workspace scaffold, `UnityPy 1.25.4` venv setup, raw `TextAsset` extraction for all 4 games via `tools/extract/inspect_games.py`, `.agents/skills/limit-reset-resume/SKILL.md` created.
