# Translation Progress & Resume Checkpoint

- **Game Queue Order:** `SMT20XX` -> `LastBibleTestament` -> `LastBibleTestament2` -> `LastBibleTestament3`
- **Patch Architecture:** BepInEx 5 + HarmonyX with JP->EN `.tsv` lookup tables (modeled on `shin-megami-tensei-tokyo-requiem-english-patch` and `dds-avatar-tuner-english-patch`)
- **Email Notification on Game Completion:** Pending (Gmail plugin not yet installed; install `antigravity-plugins-official/plugin/gmail` to enable)
- **GitHub Remote:** Connected (`https://github.com/linh0610/SMT20XX-AI-Private.git`) — pushing every step!
- **Private Repo `game_files/` Upload:** Enabled in `.gitignore` per user request (largest file is 31.8 MB; total ~616 MB)

## Queue Status

| # | Game | Status | Current Phase | Next Resume Pointer | Email Sent |
|---|---|---|---|---|---|
| 1 | `SMT20XX` | `done` | **Built & deployed!** BepInEx 5.4.23.2 + `SMT20XXEN.dll` + all 23 `.tsv` tables (2,814 entries) installed next to `megaten_20XX.exe` (`0 warnings, 0 errors`). Launcher: `Launch_SMT20XX_EN.bat` | Optional in-game playtest / polish; next game: `LastBibleTestament` | No |
| 2 | `LastBibleTestament` | `pending` | Extracted raw `0.jar`–`6.jar` | Unpack `0.jar`–`4.jar` and locate text tables | No |
| 3 | `LastBibleTestament2` | `pending` | Extracted raw `0.jar`, `2.jar`, `4.jar`–`6.jar` | Unpack `0.jar`, `2.jar`, `4.jar` and locate text tables | No |
| 4 | `LastBibleTestament3` | `pending` | Extracted 167 raw `TextAsset`s (`scr*.scb`, `*.dat`, `m*.dat`) | Disassemble `SCB001` script bytecode (`scr000.scb`+) | No |

## Checkpoints Log

- `2026-12-20`: Initial workspace scaffold, `UnityPy 1.25.4` venv setup, raw `TextAsset` extraction for all 4 games via `tools/extract/inspect_games.py`, `.agents/skills/limit-reset-resume/SKILL.md` created.
