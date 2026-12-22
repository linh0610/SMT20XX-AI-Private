# Development Log, Patch Notes & Next Steps

Full engineering record for translating and porting all four **G-MODE Archives+** *Megami Tensei* games (`SMT20XX`, `LastBibleTestament`, `LastBibleTestament2`, `LastBibleTestament3`) from Windows x64 Japanese builds to English PC patches and native Android APKs.

- **Repository:** `https://github.com/linh0610/SMT20XX-AI-Private` (private)
- **Android Release:** `https://github.com/linh0610/SMT20XX-AI-Private/releases/tag/android-v1.0.0`
- **Status Snapshot:** All 4 games translated, directly patched via Mono.Cecil, and compiled to Android APKs.

---

## 1. End-to-End Process

### Phase 1 — Reverse Engineering & Extraction (`tools/extract/`)
- Inspected Unity `TextAsset` and `StreamingAssets` layouts across all 4 games using Python 3.10 + `UnityPy 1.25.4` (`.venv`).
- **SMT20XX:** Unpacked `DDv` (15 embedded ZIPs) → extracted `devres.bin` (demons), `itmres.bin` (items/equipment), `magres.bin` (skills + descriptions), `knjtxt.bin`, `asctxt.bin`, and `txtres.bin` (537 entries; entry 536 contains 1,421 unique event/story segments with `FF xx` opcodes).
- **LB1 / LB2:** Unpacked `5.jar` → `data.ggz` (`[u32BE offset, u32BE len]` table) containing `SCB001` bytecode scripts with Shift-JIS text delimited by `0x22` (`"`). Unpacked `4.jar` UTF-16BE length-prefixed tables:
  - `1.dat` (monsters), `3.dat` (items/skills/descriptions), `4.dat` (menus, settings, battle commands/messages, demon negotiation), `5.dat` (shops, inns, banks, locations, speakers), `6.dat` (LB2 debug menu).
- **LB3:** Read loose `scr*.scb` (`SCB001`) and `*.dat` UTF-16BE tables (`5/13/14/18/19/27/28/35/36/37.dat`) directly from `LastBible3_Data/StreamingAssets/file/`.
- Also extracted `dll_strings.json` (`#US` user strings from `Assembly-CSharp.dll`) for keyboard/UI/error text.

### Phase 2 — Translation & Verification (`games/*/strings/*.tsv`)
- Used tab-separated `ID<TAB>JP<TAB>EN` lookup tables preserving all game placeholders verbatim (`[*name0]`, `[*name1]`, `[*name2]`, `[%000]`, `[m]`, `[n]`, `[#1]`, `[#2]`, `[ln]`).
- Swarmed large `SCB001` story scripts in parallel batches (e.g., 600-line shards) with Python validation checks after every wave:
  - Exact row & ID coverage (`0` missing)
  - Exact 3-column TSV format (`0` bad cols)
  - `0` empty `EN` fields
  - Placeholder parity (`JP` vs `EN`)
  - Final JP-character sweep across every table and `EN` column.

| Game | Total TSV Entries | Key Coverage |
|---|---|---|
| **SMT20XX** | ~3,100+ rows | 193 demons, 288 items, 160 skills + 142 descs, 441 `knjtxt`, 206 `asctxt`, story/events + 122 missed fusion lines, 32 DLL UI (`0` JP in EN) |
| **Last Bible 1 (LB1)** | `5,452` rows | 4,287 `SCB001` story, 497 menu/battle/negotiation/shop, 116 monsters, 107 items + 107 descs, 75 skills + 53 descs, 104 messages, 61 UI, 38 DLL UI (`0` JP in EN) |
| **Last Bible 2 (LB2)** | `12,535` rows | 10,695 `SCB001` story, 730 menu/battle/negotiation/shop, 172 monsters, 180 items + 225 descs, 144 skills + 144 descs, 82 messages, 68 UI, 32 DLL UI, 63 debug menu (`0` real JP left) |
| **Last Bible 3 (LB3)** | `7,340` rows | 5,824 `SCB001` story/town/shop, 501 battle/negotiation/speakers, 158 monsters, 164 items + 214 descs, 129 skills + 129 descs, 44 locations, 100 UI, 77 debug/DLL UI (`0` real JP left) |

### Phase 3 — Runtime Hooking: BepInEx 5 → Direct Mono.Cecil
1. **Stage A (BepInEx 5 + HarmonyX `v0.3.0`):** Hot-reloadable JP→EN plugins in `games/*/plugin/` modeled on `shin-megami-tensei-tokyo-requiem-english-patch`.
   - **SMT20XX:** Hooked `StGraphics.DrawString` (with `\0` null-byte stripping, 1-to-1 line alignment, `>=3`-char typewriter prefix matching).
   - **LB1–LB3:** Hooked `GT_Wnd.Text(string, int[])` (before 1-char `DrawChar` splitting), `GT_Wnd.Select(int, int, string[])`, `Map2D.Get_string()`, and `StGraphics.DrawString` (zero-allocation `<2`-char fast path), plus 26-char single-pass word wrap, O(1) caches, and native `xinput1_4.dll` D-pad fix.
2. **Stage B (Direct Mono.Cecil — Zero BepInEx / Zero `winhttp.dll`):** Built standalone `net472` runtime DLLs ([LBEN_Direct.csproj](tools/cecil_patcher/runtime_lb/LBEN_Direct.csproj), [SMT20XXEN_Direct.csproj](tools/cecil_patcher/runtime_smt20xx/SMT20XXEN_Direct.csproj)) and injected IL calls straight into `Assembly-CSharp.dll` via [CecilPatcher](tools/cecil_patcher/patcher/Program.cs) so **GameNative / Winlator** can launch without `WINEDLLOVERRIDES=winhttp=n,b`. Originals backed up in `backup/orig_dlls/`.

### Phase 4 — Decompile & Recompile to Native Android APKs
1. Installed **Unity Hub 4.0.3**, **Unity CLI 1.4.0**, **AssetRipper 2.0.0**, and **Android Build Support + OpenJDK 17 + NDK r27c + CMake + SDK 34/36/37** on **Unity `6000.7.1f1`**.
2. Decompiled all 4 Mono.Cecil-patched games via AssetRipper's headless HTTP API into full Unity projects under `decompiled/`.
   - Original Unity versions: LB1/LB2/LB3 = `2021.3.1f1`; SMT20XX = `6000.0.24f1`.
3. Embedded all `*.tsv` files straight inside `LBEN_Direct.dll` and `SMT20XXEN_Direct.dll` as `<EmbeddedResource>` so Android loads translations straight from memory with zero loose file extraction.
4. Compiled all 4 APKs via `Assets/Editor/BuildAndroid.cs` (`Mono2x`, `ARMv7`, `minSdk 24`, `targetSdk 34`, `ManagedStrippingLevel.Disabled`) and uploaded them to GitHub Releases (`android-v1.0.0`).

---

## 2. Patch Notes

### `android-v1.0.0` (2026-12-21) — Native Android APK Release
- Added native Android APKs for all 4 games:
  - `LastBible1_EN.apk` (`67.32 MB`, `com.gmode.lastbible1en`) — 5,452 embedded EN rows
  - `LastBible2_EN.apk` (`72.69 MB`, `com.gmode.lastbible2en`) — 12,535 embedded EN rows
  - `LastBible3_EN.apk` (`94.18 MB`, `com.gmode.lastbible3en`) — 7,340 embedded EN rows
  - `SMT20XX_EN.apk` (`61.94 MB`, `com.gmode.smt20xxen`) — ~3,100+ embedded EN rows
- Embedded all `*.tsv` lookup tables inside `LBEN_Direct.dll` / `SMT20XXEN_Direct.dll` with automatic fallback when `EN_strings/` is absent.
- Fixed Unity 6 compatibility (`GetInstanceID()` → `GetHashCode()`), migrated stale plugin DLLs to `com.unity.ugui 2.0.0`, `com.unity.timeline 1.8.7`, and `com.unity.inputsystem 1.14.0`, removed duplicate `*.jar.jar` archive files, and built SMT20XX with `--burst-disable-compilation`.

### `Direct Mono.Cecil` (`4fd3c58`)
- Replaced runtime `winhttp.dll` / BepInEx injection with direct IL patching in `Assembly-CSharp.dll` across all 4 games.
- Renamed `winhttp.dll` and `doorstop_config.ini` to `*.bepinex_disabled` so Wine/GameNative/Winlator can launch normally without `WINEDLLOVERRIDES=winhttp=n,b`.
- Kept existing `save\` directories intact.

### `Translation Complete` (`427b2bb`, `2690d9a`, `8ca1e05`, `c21d598`, `86b4a78`)
- **LB3:** Completed all 5,824 `SCB001` story/town/shop lines + 77 debug/DLL UI rows (`7,340` total entries).
- **SMT20XX:** Added 142 missing skill descriptions, 122 missed Cathedral of Shadows / fusion explanation & story lines, and 32 DLL UI strings.
- **LB1 & LB2:** Added hidden `.dat` menu/battle/negotiation/item-UI/shop tables (`ui_battle.tsv`: 497 LB1, 730 LB2, 501 LB3), DLL UI/keyboard/error tables (`dll_ui.tsv`: 38 LB1, 32 LB2), and LB2 debug menu (`debug_menu.tsv`: 63).
- **LB1 & LB2 cleanup:** Fixed `3650` katakana `ー`, added missing `476` particle variant in LB1, and fixed shifted `[*name0]` placeholder on LB2 ID `5194`–`5195`.

### `Plugin v0.3.0` (Earlier Milestones)
- **SMT20XX:** Fixed trailing `\0` null-byte buffer padding in `StGraphics.DrawString`, aligned multi-line event blocks (`events_500_535.tsv`), and added `>=3`-char guard to typewriter prefix matcher (`190/190` captured playtest lines matched).
- **LB1–LB3:** Switched primary dialogue hook to `GT_Wnd.Text(string, int[])` (before 1-char splitting), removed typewriter prefix matcher, prevented `StripTags` from registering 1-char particle keys, reduced wrap width to `26` chars (single-pass), added O(1) caches, and added native `xinput1_4.dll` D-pad fix.

---

## 3. Difficulties Encountered & Fixes

| # | Difficulty | Root Cause | Fix |
|---|---|---|---|
| 1 | **SMT20XX text stayed Japanese after translation** | `StGraphics.DrawString` passes fixed-size buffers padded with trailing `\0` bytes (`.Trim()` doesn't strip `\0`), plus mismatched JP/EN line counts. | Stripped `\0` before lookup, fixed line counts with `tools/checks/fix_line_counts.py`, and added `>=3`-char typewriter prefix matching. |
| 2 | **LB1 mixed English/Kanji garbage (`u$e`, `So` over `恋焦がれて`)** | Typewriter prefix matcher ran on 1-char UI strings, and `StripTags` turned `[*name0]が` into bare key `"が" => "So"`. | Removed typewriter prefix matcher on LB1–LB3 and blocked `<2`-char keys after `StripTags`. |
| 3 | **LB1 text overflow & clipped box borders** | Text wrapped inside a 240×240 G-MODE window was too wide and got double-wrapped. | Moved hook to `GT_Wnd.Text(string, int[])`, set `WrapWidth = 26`, and used `wrap: false` for `GT_Wnd.Select` and `Map2D.Get_string`. |
| 4 | **D-pad down didn't work on LB1** | Unity's legacy `InputManager` lacked D-pad axis bindings (only analog axes 0 & 1 were mapped). | Added native `xinput1_4.dll` (`XInputGetState`) Harmony postfixes in `v0.3.0` plugins (with 2s slot rescan). |
| 5 | **Hidden menu, fight, and demon negotiation text** | Those strings lived in `4.dat`, `5.dat`, `27.dat`, `28.dat`, `36.dat` instead of `SCB001`. | Wrote `tools/extract/extract_lb_ui_battle.py` to scan UTF-16BE blocks and translated all 1,728 strings across LB1–LB3. |
| 6 | **GameNative / Winlator wouldn't load BepInEx** | Wine/Proton ignores `winhttp.dll` hijack overrides unless `WINEDLLOVERRIDES=winhttp=n,b` is set. | Built standalone `LBEN_Direct.dll` / `SMT20XXEN_Direct.dll` and patched `Assembly-CSharp.dll` directly with Mono.Cecil. |
| 7 | **Unity `2021.3.1f1` rejected Unity Hub 4.x license** | Old LicensingClient `1.9.0` failed signature validation (`Code 10`) against Hub 4.0.3's MSIX client. | Switched builds to installed **Unity `6000.7.1f1`** (modern licensing client; resolved entitlement cleanly). |
| 8 | **Unity 6 compile error in `SimpleBaseButton.cs`** | `Object.GetInstanceID()` became obsolete error `CS0619`. | Replaced with `GetHashCode()` across all 4 exported projects. |
| 9 | **ILLink / `UnityLinker` missing `SharedInternalsModule` & `VRModule`** | AssetRipper kept stale 2021.3/6.0 `UnityEngine.UI.dll`, `Unity.TextMeshPro.dll`, `Unity.Timeline.dll`, and `Unity.InputSystem.dll` in `Assets/Plugins/`. | Disabled stale plugin DLLs, added `com.unity.ugui 2.0.0`, `com.unity.timeline 1.8.7`, and `com.unity.inputsystem 1.14.0` to `Packages/manifest.json` (UTF-8 without BOM), and set `ManagedStrippingLevel.Disabled`. |
| 10 | **PowerShell BOM broke `manifest.json`** | `Set-Content -Encoding UTF8` in PowerShell 5.1 prepends `0xFEFF`, causing UPM JSON parse failure. | Wrote JSON via `[System.IO.File]::WriteAllText(..., [UTF8Encoding]::new($false))`. |
| 11 | **Gradle failed: `versionCode is set to 0`** | Default decompiled project had `bundleVersionCode = 0`. | Set `bundleVersionCode = 1`, `bundleVersion = "1.0.0"`, `targetSdkVersion = 34`. |
| 12 | **Gradle failed: `zip END header not found` on `0.jar.jar`–`6.jar.jar`** | AssetRipper exported G-MODE encrypted data archives with a double `.jar.jar` extension beside `.jar.bytes`, so Gradle parsed them as Java libraries. | Removed duplicate `*.jar.jar` files (kept `*.jar.bytes`). |
| 13 | **SMT20XX `BurstAotCompiler` failed on Android** | Decompiled Burst references failed IL hashing during Android post-processing. | Built with `--burst-disable-compilation`. |
| 14 | **Environment quirks** | `python` alias missing, `gh` CLI missing, `git push` exits `1` in PowerShell on stderr progress lines, MSBuild incremental cache reused LB1 TSVs on LB2/LB3. | Used `.venv\Scripts\python.exe`, GitHub REST API with `git credential fill`, verified pushes via `old..new` output, and passed `--no-incremental` for embedded DLL builds. |

---

## 4. What to Do Next

1. **Test all 4 APKs on real Android hardware** (install from `android-v1.0.0` release and capture `adb logcat -s Unity` for any runtime crash/error).
2. **Add `ARM64` (`IL2CPP`) builds** if your phone drops 32-bit `ARMv7` support (requires switching `ScriptingImplementation.IL2CPP` + `AndroidArchitecture.ARM64` in `BuildAndroid.cs` and verifying `Assembly-CSharp` calls survive IL2CPP).
3. **Check `StreamingAssets/` AssetBundles on Android:** Originals were built for `StandaloneWindows64`; if textures/fonts/shaders show pink or fail to load on Android, re-pack or swap shaders to mobile-compatible equivalents.
4. **Add on-screen touch controls / Android gamepad mapping** so the games are comfortably playable without a physical keyboard.
5. **Stub/disable PC-only `Steamworks.NET` calls** on Android if any game throws `DllNotFoundException: steam_api` at runtime.
6. **Save migration helper:** Document or add an import path for copying existing PC saves (`game_files/<Game>/save/Save*`) into Android's `Application.persistentDataPath`.
7. **Live playtest polish:**
   - Capture any missed in-game strings via `untranslated.txt` / `en_untranslated.txt` (e.g., G-MODE wrapper `L スキップ` button via `TMP_Text` hook).
   - Review LB3 ending credits kanji readings (`story_4800_5399.tsv`, IDs `5363–5399`).
   - Optionally install the Gmail plugin (`antigravity-plugins-official/plugin/gmail`) for automated release notifications.
