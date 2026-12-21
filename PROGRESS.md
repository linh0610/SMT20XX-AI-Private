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
| 2 | `LastBibleTestament` | `in_progress` | Extracted all **124 `SCB001` scripts (4,287 unique lines)** + `4.jar/1.dat` (116 names) + `4.jar/5.dat` (104 unique messages) | Translate `names_demon.tsv`, `messages.tsv`, and `scb` story batches; scaffold `LB1EN` BepInEx plugin | No |
| 3 | `LastBibleTestament2` | `extracted` | Extracted all **136 `SCB001` scripts (10,695 unique lines)** from `5.jar/data.ggz` | Start after `LastBibleTestament` | No |
| 4 | `LastBibleTestament3` | `extracted` | Extracted all **67 `SCB001` scripts (5,824 unique lines)** from `file/scr*.scb` | Start after `LastBibleTestament2` | No |

## Checkpoints Log

- `2026-12-20`: Initial workspace scaffold, `UnityPy 1.25.4` venv setup, raw `TextAsset` extraction for all 4 games via `tools/extract/inspect_games.py`, `.agents/skills/limit-reset-resume/SKILL.md` created.
