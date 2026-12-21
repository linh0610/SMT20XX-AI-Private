# Translation Progress & Resume Checkpoint

- **Game Queue Order:** `SMT20XX` -> `LastBibleTestament` -> `LastBibleTestament2` -> `LastBibleTestament3`
- **Patch Architecture:** BepInEx 5 + HarmonyX with JP->EN `.tsv` lookup tables (modeled on `shin-megami-tensei-tokyo-requiem-english-patch` and `dds-avatar-tuner-english-patch`)
- **Email Notification on Game Completion:** Pending (Gmail plugin not yet installed; install `antigravity-plugins-official/plugin/gmail` to enable)
- **GitHub Remote:** Connected (`https://github.com/linh0610/SMT20XX-AI-Private.git`) — pushing every step!
- **Private Repo `game_files/` Upload:** Enabled in `.gitignore` per user request (largest file is 31.8 MB; total ~616 MB)

## Queue Status

| # | Game | Status | Current Phase | Next Resume Pointer | Email Sent |
|---|---|---|---|---|---|
| 1 | `SMT20XX` | `done` | **Complete (`v0.3.0`)!** Null-byte padding + typewriter fix verified (`190/190` playtest lines matched); 2,814 rows / 3,980 keys deployed & pushed (`082463f`). | Ready to play via `Launch_SMT20XX_EN.bat` | No |
| 2 | `LastBibleTestament` | `in_progress` | **`LB1EN.dll` built & deployed (`0 warnings, 0 errors`)** + `Launch_LB1_EN.bat`; `names_demon.tsv` (116) & `messages.tsv` (104) DONE; 4,287 `SCB001` story lines extracted | Translate `scb_strings.json` (4,287 lines) in batches & deploy | No |
| 3 | `LastBibleTestament2` | `in_progress` | **`LB2EN.dll` built & deployed (`0 warnings, 0 errors`)** + `Launch_LB2_EN.bat`; 10,695 `SCB001` story lines extracted | Translate `4.jar` tables + `scb_strings.json` after LB1 | No |
| 4 | `LastBibleTestament3` | `in_progress` | **`LB3EN.dll` built & deployed (`0 warnings, 0 errors`)** + `Launch_LB3_EN.bat`; 5,824 `SCB001` story lines extracted | Translate `*.dat` tables + `scb_strings.json` after LB2 | No |

## Checkpoints Log

- `2026-12-20`: Initial workspace scaffold, `UnityPy 1.25.4` venv setup, raw `TextAsset` extraction for all 4 games via `tools/extract/inspect_games.py`, `.agents/skills/limit-reset-resume/SKILL.md` created.
