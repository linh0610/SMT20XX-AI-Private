# Translation Progress & Resume Checkpoint

- **Game Queue Order:** `SMT20XX` -> `LastBibleTestament` -> `LastBibleTestament2` -> `LastBibleTestament3`
- **Patch Architecture:** Direct **Mono.Cecil** `Assembly-CSharp.dll` patch (`LBEN_Direct.dll` / `SMT20XXEN_Direct.dll`, **zero BepInEx / zero `winhttp.dll` needed** — runs in GameNative/Winlator without `WINEDLLOVERRIDES=winhttp=n,b`!). Original DLLs backed up in `backup/orig_dlls/`. BepInEx plugin source kept in `games/*/plugin/`.
- **Email Notification on Game Completion:** Pending (Gmail plugin not yet installed; install `antigravity-plugins-official/plugin/gmail` to enable)
- **GitHub Remote:** Connected (`https://github.com/linh0610/SMT20XX-AI-Private.git`) — pushing every step!
- **Android Native APKs:** All 4 games decompiled via AssetRipper 2.0.0 and recompiled in **Unity `6000.7.1f1`** with embedded-TSV runtime DLLs → `decompiled/APKs/{LastBible1_EN,LastBible2_EN,LastBible3_EN,SMT20XX_EN}.apk`!

## Queue Status

| # | Game | Status | Current Phase | Next Resume Pointer | Email Sent |
|---|---|---|---|---|---|
| 1 | `SMT20XX` | `done` | **Complete (`v0.3.0`)!** Added `skills_desc` (142), `story_extra` (122), `dll_ui` (32) -> **0 missing** demons/skills/knjtxt/asctxt/dll/clean items, **0 JP left in EN**. | Ready to play via `Launch_SMT20XX_EN.bat` | No |
| 2 | `LastBibleTestament` | `done` | **5,452 entries** (0 missing `SCB001`, 0 missing `dll_strings`, 0 JP left in EN). Includes `ui_battle` (497) + `dll_ui` (38). `LB1EN.dll v0.3.0`. | Ready via `Launch_LB1_EN.bat` | No |
| 3 | `LastBibleTestament2` | `done` | **12,535 entries** (0 missing `SCB001`, 0 missing `dll_strings`, 0 real JP left in EN). Includes `ui_battle` (730) + `dll_ui` (32) + `debug_menu` (63). `LB2EN.dll v0.3.0`. | Ready via `Launch_LB2_EN.bat` | No |
| 4 | `LastBibleTestament3` | `done` | **7,340 entries** (ALL 5,824 `SCB001` story/town/shop + 501 battle/negotiation + 158 monsters + 378 items/desc + 258 skills/desc + 44 locations + 77 debug/DLL UI + 100 UI). **0 real JP left.** Direct Mono.Cecil patched (`LBEN_Direct.dll`). | Ready via `Launch_LB3_EN.bat` or direct `.exe` | No |

## Checkpoints Log

- `2026-12-20`: Initial workspace scaffold, `UnityPy 1.25.4` venv setup, raw `TextAsset` extraction for all 4 games via `tools/extract/inspect_games.py`, `.agents/skills/limit-reset-resume/SKILL.md` created.
