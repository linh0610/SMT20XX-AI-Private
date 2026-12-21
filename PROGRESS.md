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
| 2 | `LastBibleTestament` | `done` | **5,407 entries** (ALL 4,287 `SCB001` story + 497 menu/battle/negotiation/shop `ui_battle` + 116 monsters + 107 items/107 desc + 75 skills/53 desc + 104 messages + 61 UI). `LB1EN.dll v0.3.0`. | Ready via `Launch_LB1_EN.bat` | No |
| 3 | `LastBibleTestament2` | `done` | **12,440 entries** (ALL 10,695 `SCB001` story + 730 menu/battle/negotiation/shop `ui_battle` + 172 monsters + 405 items/desc + 288 skills/desc + 82 messages + 68 UI). **`LB2EN.dll v0.3.0`**. | Ready via `Launch_LB2_EN.bat` | No |
| 4 | `LastBibleTestament3` | `in_progress` | **1,432 entries** (501 menu/battle/negotiation `ui_battle` + `names_demon` 158, `names_item` 378, `names_skill` 258, `locations` 44, `ui_extra` 32, `ui` 61). **`LB3EN.dll v0.3.0`**. | Swarm `SCB001` story (`0000–5823`) | No |

## Checkpoints Log

- `2026-12-20`: Initial workspace scaffold, `UnityPy 1.25.4` venv setup, raw `TextAsset` extraction for all 4 games via `tools/extract/inspect_games.py`, `.agents/skills/limit-reset-resume/SKILL.md` created.
