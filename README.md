# G-MODE SMT English Translations

Fan translation workspace, Mono.Cecil patcher, and native Android APK builds for all four **G-MODE Archives+** *Megami Tensei* games (`SMT20XX`, `LastBibleTestament`, `LastBibleTestament2`, `LastBibleTestament3`).

- **Repository:** `https://github.com/linh0610/SMT20XX-AI-Private` (private)
- **Android APK Release (`android-v1.0.0`):** https://github.com/linh0610/SMT20XX-AI-Private/releases/tag/android-v1.0.0

---

## 1. Status & Games

| # | Game | Folder / Exe | Status | Entries | PC Patch | Android APK (`android-v1.0.0`) |
|---|---|---|---|---|---|---|
| 1 | *Shin Megami Tensei: 20XX* | `SMT20XX` / `megaten_20XX.exe` | `done` | ~3,100+ rows (`0` JP left in EN) | `SMT20XXEN_Direct.dll` (Mono.Cecil) | `SMT20XX_EN.apk` (`61.94 MB`) |
| 2 | *Last Bible: New Testament* (LB1) | `LastBibleTestament` / `LastBible.exe` | `done` | `5,452` rows (`0` JP left in EN) | `LBEN_Direct.dll` (Mono.Cecil) | `LastBible1_EN.apk` (`67.32 MB`) |
| 3 | *Last Bible: New Testament II* (LB2) | `LastBibleTestament2` / `LastBible2.exe` | `done` | `12,535` rows (`0` real JP left) | `LBEN_Direct.dll` (Mono.Cecil) | `LastBible2_EN.apk` (`72.69 MB`) |
| 4 | *Last Bible: New Testament III* (LB3) | `LastBibleTestament3` / `LastBible3.exe` | `done` | `7,340` rows (`0` real JP left) | `LBEN_Direct.dll` (Mono.Cecil) | `LastBible3_EN.apk` (`94.18 MB`) |

> **Reference Architectures:**
> - [AuronSavant/dds-avatar-tuner-english-patch](https://github.com/AuronSavant/dds-avatar-tuner-english-patch) — Mono.Cecil IL patching + runtime hooks.
> - [Redeted/shin-megami-tensei-tokyo-requiem-english-patch](https://github.com/Redeted/shin-megami-tensei-tokyo-requiem-english-patch) — BepInEx 5 + HarmonyX JP→EN `.tsv` lookup tables with hot reload & word wrapping.

---

## 2. End-to-End Process

### Phase 1 — Reverse Engineering & Extraction (`tools/extract/`)
- Extracted Unity `TextAsset` and `StreamingAssets` data using Python 3.10 + `UnityPy 1.25.4` (`.venv`).
- **SMT20XX:** Unpacked `DDv` (15 embedded ZIPs) → `devres.bin` (demons), `itmres.bin` (items/equipment), `magres.bin` (skills + descriptions), `knjtxt.bin`, `asctxt.bin`, and `txtres.bin` (537 entries; entry 536 has 1,421 unique event/story segments with `FF xx` opcodes).
- **LB1 / LB2:** Unpacked `5.jar` → `data.ggz` (`[u32BE offset, u32BE len]` table) containing `SCB001` bytecode scripts with Shift-JIS text delimited by `0x22` (`"`). Unpacked `4.jar` UTF-16BE length-prefixed tables:
  - `1.dat` (monsters), `3.dat` (items/skills/descriptions), `4.dat` (menus, settings, battle commands/messages, demon negotiation), `5.dat` (shops, inns, banks, locations, speakers), `6.dat` (LB2 debug menu).
- **LB3:** Read loose `scr*.scb` (`SCB001`) and `*.dat` UTF-16BE tables (`5/13/14/18/19/27/28/35/36/37.dat`) directly from `LastBible3_Data/StreamingAssets/file/`.
- Also extracted `dll_strings.json` (`#US` user strings from `Assembly-CSharp.dll`) for keyboard/UI/error text.

### Phase 2 — Translation & Verification (`games/*/strings/*.tsv`)
- Tab-separated `ID<TAB>JP<TAB>EN` tables preserving all game placeholders verbatim (`[*name0]`, `[*name1]`, `[*name2]`, `[%000]`, `[m]`, `[n]`, `[#1]`, `[#2]`, `[ln]`).
- Validated every batch with Python checks: exact row & ID coverage (`0` missing), exact 3-column TSV format (`0` bad cols), `0` empty `EN`, placeholder parity (`JP` vs `EN`), and final JP-character sweep across every table and `EN` column.

### Phase 3 — Runtime Hooking: BepInEx 5 → Direct Mono.Cecil
1. **BepInEx 5 + HarmonyX (`games/*/plugin/`, `v0.3.0`):** Hot-reloadable JP→EN plugins.
   - **SMT20XX:** Hooked `StGraphics.DrawString` (`\0` null-byte stripping, 1-to-1 line alignment, `>=3`-char typewriter prefix matching).
   - **LB1–LB3:** Hooked `GT_Wnd.Text(string, int[])` (before 1-char `DrawChar` splitting), `GT_Wnd.Select(int, int, string[])`, `Map2D.Get_string()`, and `StGraphics.DrawString` (zero-allocation `<2`-char fast path), plus 26-char single-pass word wrap, O(1) caches, and native `xinput1_4.dll` D-pad fix.
2. **Direct Mono.Cecil (`tools/cecil_patcher/` — No BepInEx / No `winhttp.dll`):**
   - Standalone `net472` runtime DLLs (`LBEN_Direct.dll`, `SMT20XXEN_Direct.dll`) injected straight into `Assembly-CSharp.dll` via `CecilPatcher` so **GameNative / Winlator** can launch without `WINEDLLOVERRIDES=winhttp=n,b`.
   - Original DLLs backed up in `backup/orig_dlls/`. `winhttp.dll` and `doorstop_config.ini` renamed to `*.bepinex_disabled`.

### Phase 4 — Decompile & Recompile to Native Android APKs
1. Installed **Unity Hub 4.0.3**, **Unity CLI 1.4.0**, **AssetRipper 2.0.0**, and **Android Build Support + OpenJDK 17 + NDK r27c + CMake + SDK 34/36/37** on **Unity `6000.7.1f1`**.
2. Decompiled all 4 Mono.Cecil-patched games via AssetRipper's headless HTTP API into `decompiled/`.
   - Original Unity versions: LB1/LB2/LB3 = `2021.3.1f1`; SMT20XX = `6000.0.24f1`.
3. Embedded all `*.tsv` files directly inside `LBEN_Direct.dll` / `SMT20XXEN_Direct.dll` as `<EmbeddedResource>` so Android loads translations from memory with zero loose file extraction.
4. Compiled all 4 APKs via `Assets/Editor/BuildAndroid.cs` (`Mono2x`, `ARMv7`, `minSdk 24`, `targetSdk 34`, `ManagedStrippingLevel.Disabled`) and uploaded them to GitHub Releases (`android-v1.0.0`).

---

## 3. Patch Notes

### `android-v1.0.0` (2026-12-21) — Native Android APK Release
- Built and published native Android APKs for all 4 games (`LastBible1_EN.apk`, `LastBible2_EN.apk`, `LastBible3_EN.apk`, `SMT20XX_EN.apk`).
- Embedded all `*.tsv` tables inside `LBEN_Direct.dll` / `SMT20XXEN_Direct.dll` with automatic fallback when `EN_strings/` is absent.
- Fixed Unity 6 compatibility (`GetInstanceID()` → `GetHashCode()`), migrated stale plugin DLLs to `com.unity.ugui 2.0.0`, `com.unity.timeline 1.8.7`, and `com.unity.inputsystem 1.14.0`, removed duplicate `*.jar.jar` archive files, and built SMT20XX with `--burst-disable-compilation`.

### `Direct Mono.Cecil` (`4fd3c58`)
- Replaced `winhttp.dll` / BepInEx runtime injection with direct IL patching in `Assembly-CSharp.dll` across all 4 games so Wine/GameNative/Winlator can launch normally without `WINEDLLOVERRIDES=winhttp=n,b`.
- Preserved existing `save\` directories.

### `Translation Complete` (`427b2bb`, `2690d9a`, `8ca1e05`, `c21d598`, `86b4a78`)
- **LB3:** Completed all 5,824 `SCB001` story/town/shop lines + 77 debug/DLL UI rows (`7,340` total entries).
- **SMT20XX:** Added 142 missing skill descriptions, 122 missed Cathedral of Shadows / fusion explanation & story lines, and 32 DLL UI strings.
- **LB1 & LB2:** Added hidden `.dat` menu/battle/negotiation/item-UI/shop tables (`ui_battle.tsv`: 497 LB1, 730 LB2, 501 LB3), DLL UI/keyboard/error tables (`dll_ui.tsv`: 38 LB1, 32 LB2), and LB2 debug menu (`debug_menu.tsv`: 63).
- **Cleanup:** Fixed LB1 `3650` katakana `ー`, added missing LB1 `476` particle variant, and fixed shifted `[*name0]` placeholder on LB2 ID `5194`–`5195`.

### `Plugin v0.3.0` (Earlier Milestones)
- **SMT20XX:** Stripped trailing `\0` null-byte padding in `StGraphics.DrawString`, aligned multi-line event blocks (`events_500_535.tsv`), and added `>=3`-char guard to typewriter prefix matcher (`190/190` captured playtest lines matched).
- **LB1–LB3:** Moved primary dialogue hook to `GT_Wnd.Text(string, int[])`, removed typewriter prefix matcher, blocked `<2`-char keys after `StripTags`, set 26-char single-pass wrap, added O(1) caches, and added native `xinput1_4.dll` D-pad fix.

---

## 4. Difficulties Encountered & Fixes

| # | Difficulty | Root Cause | Fix |
|---|---|---|---|
| 1 | **SMT20XX text stayed Japanese** | `StGraphics.DrawString` passes fixed-size buffers padded with trailing `\0` bytes (`.Trim()` doesn't strip `\0`), plus mismatched JP/EN line counts. | Stripped `\0`, fixed line counts (`tools/checks/fix_line_counts.py`), added `>=3`-char typewriter prefix matcher. |
| 2 | **LB1 mixed EN/Kanji garbage (`u$e`, `So`)** | Typewriter prefix matcher ran on 1-char UI strings, and `StripTags` turned `[*name0]が` into bare key `"が" => "So"`. | Removed typewriter prefix matcher on LB1–LB3 and blocked `<2`-char keys after `StripTags`. |
| 3 | **LB1 text overflow & clipped borders** | Text wrapped inside a 240×240 G-MODE window was too wide and double-wrapped. | Moved hook to `GT_Wnd.Text(string, int[])`, set `WrapWidth = 26`, used `wrap: false` for `Select` and `Map2D.Get_string`. |
| 4 | **D-pad down didn't work on LB1** | Unity's legacy `InputManager` lacked D-pad axis bindings (only analog axes 0 & 1 were mapped). | Added native `xinput1_4.dll` (`XInputGetState`) Harmony postfixes in `v0.3.0` plugins (with 2s slot rescan). |
| 5 | **Hidden menu/battle/negotiation text** | Stored in `4.dat`, `5.dat`, `27.dat`, `28.dat`, `36.dat` instead of `SCB001`. | Wrote `tools/extract/extract_lb_ui_battle.py` and translated all 1,728 strings across LB1–LB3. |
| 6 | **GameNative / Winlator ignored BepInEx** | Wine/Proton skips `winhttp.dll` overrides unless `WINEDLLOVERRIDES=winhttp=n,b` is set. | Built standalone `LBEN_Direct.dll` / `SMT20XXEN_Direct.dll` and patched `Assembly-CSharp.dll` with Mono.Cecil. |
| 7 | **Unity `2021.3.1f1` license error (`Code 10`)** | Old LicensingClient `1.9.0` failed validation against Unity Hub 4.0.3's MSIX client. | Switched builds to installed **Unity `6000.7.1f1`** (modern licensing client). |
| 8 | **Unity 6 error in `SimpleBaseButton.cs`** | `Object.GetInstanceID()` became obsolete (`CS0619`). | Replaced with `GetHashCode()` across all 4 exported projects. |
| 9 | **`UnityLinker` missing `SharedInternalsModule` / `VRModule`** | AssetRipper kept stale `UnityEngine.UI.dll`, `Unity.TextMeshPro.dll`, `Unity.Timeline.dll`, and `Unity.InputSystem.dll` in `Assets/Plugins/`. | Disabled stale DLLs, added `com.unity.ugui 2.0.0`, `com.unity.timeline 1.8.7`, and `com.unity.inputsystem 1.14.0` to `manifest.json` (no BOM), set `ManagedStrippingLevel.Disabled`. |
| 10 | **PowerShell BOM broke `manifest.json`** | `Set-Content -Encoding UTF8` in PowerShell 5.1 prepends `0xFEFF`. | Wrote JSON via `[System.IO.File]::WriteAllText(..., [UTF8Encoding]::new($false))`. |
| 11 | **Gradle: `versionCode is set to 0`** | Decompiled project defaulted to `bundleVersionCode = 0`. | Set `bundleVersionCode = 1`, `bundleVersion = "1.0.0"`, `targetSdkVersion = 34`. |
| 12 | **Gradle: `zip END header not found` (`0.jar.jar`–`6.jar.jar`)** | AssetRipper exported G-MODE encrypted data archives with a double `.jar.jar` extension beside `.jar.bytes`. | Removed duplicate `*.jar.jar` files (kept `*.jar.bytes`). |
| 13 | **SMT20XX `BurstAotCompiler` failed** | Decompiled Burst references failed IL hashing during Android post-processing. | Built with `--burst-disable-compilation`. |
| 14 | **Environment quirks** | `python` alias missing, `gh` CLI missing, `git push` returns exit `1` in PowerShell on stderr progress, MSBuild incremental cache reused LB1 TSVs on LB2/LB3. | Used `.venv\Scripts\python.exe`, GitHub REST API via `git credential fill`, checked `old..new` push output, and passed `--no-incremental` for embedded DLL builds. |

---

## 5. What to Do Next

1. **Test all 4 APKs on real Android hardware** (capture `adb logcat -s Unity` for any runtime crash/error).
2. **Add `ARM64` (`IL2CPP`) builds** if your device drops 32-bit `ARMv7` support.
3. **Verify `StreamingAssets/` AssetBundles on Android** (originally built for `StandaloneWindows64`; swap shaders/re-pack if textures or fonts fail to render).
4. **Add on-screen touch controls / Android gamepad mapping** for playing without a physical keyboard.
5. **Stub PC-only `Steamworks.NET` calls** on Android if any game throws `DllNotFoundException: steam_api` at runtime.
6. **Save migration helper:** Copy existing PC saves (`game_files/<Game>/save/Save*`) into Android's `Application.persistentDataPath`.
7. **Live playtest polish:**
   - Fix any missed strings logged to `untranslated.txt` / `en_untranslated.txt` (e.g., G-MODE wrapper `L スキップ` button via `TMP_Text` hook).
   - Review LB3 ending credits kanji readings (`story_4800_5399.tsv`, IDs `5363–5399`).
   - Optionally install the Gmail plugin (`antigravity-plugins-official/plugin/gmail`) for automated release notifications.

---

## 6. Setup & Repo Layout

```powershell
py -3.10 -m venv .venv
.\.venv\Scripts\python.exe -m pip install UnityPy
.\.venv\Scripts\python.exe tools\extract\inspect_games.py
```

```text
g-mode-smt-translations/
├── README.md                  # Single consolidated documentation file
├── games/<Game>/
│   ├── strings/*.tsv          # JP->EN lookup tables
│   └── plugin/                # BepInEx 5 + HarmonyX plugin source
├── tools/
│   ├── extract/               # Asset/script extractors
│   ├── checks/                # Coverage & line-count checkers
│   └── cecil_patcher/         # Direct Mono.Cecil patcher + embedded-TSV runtimes
└── Launch_*_EN.bat            # One-click PC launchers
```

## Legal

Unofficial, non-commercial fan translation tooling. *Megami Tensei*, *Last Bible*, and *Shin Megami Tensei* © ATLUS. *G-MODE Archives* © G-MODE Corporation.
