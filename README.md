# G-MODE SMT English Translations

Fan translation workspace and tooling for G-MODE Archives+ *Megami Tensei* PC releases.

> **No game data is included in this repository.** You must own your own copies of the games. Place them under `game_files/` (which is `.gitignore`d along with all extracted dumps, backups, and binaries).

## Games Detected in `game_files/`

| Folder | Game | Executable | Data Layout |
|---|---|---|---|
| `LastBibleTestament` | *Megami Tensei Gaiden: Last Bible: New Testament* | `LastBible.exe` | `StreamingAssets/scratchpad/` (`0.jar`–`6.jar`), `localization` |
| `LastBibleTestament2` | *Megami Tensei Gaiden: Last Bible: New Testament II* | `LastBible2.exe` | `StreamingAssets/scratchpad/` (`0.jar`, `2.jar`, `4.jar`–`6.jar`), `localization` |
| `LastBibleTestament3` | *Megami Tensei Gaiden: Last Bible: New Testament III* | `LastBible3.exe` | `StreamingAssets/file/` (167 TextAssets: `scr*.scb`, `0.dat`–`40.dat`, `m*.dat`), `localization` |
| `SMT20XX` | *Shin Megami Tensei: 20XX* | `megaten_20XX.exe` | `StreamingAssets/aa/StandaloneWindows64/scratchpad_assets_all_*.bundle` (`DDv`), `data` (`Localization`) |

## Reference Architectures

This project follows the patterns established by:
- [AuronSavant/dds-avatar-tuner-english-patch](https://github.com/AuronSavant/dds-avatar-tuner-english-patch): Mono.Cecil IL patching + runtime hooks + externalized English data under `StreamingAssets/english/`.
- [Redeted/shin-megami-tensei-tokyo-requiem-english-patch](https://github.com/Redeted/shin-megami-tensei-tokyo-requiem-english-patch): Non-destructive BepInEx 5 + HarmonyX runtime text replacement using JP→EN `.tsv` lookup tables with hot reload and word wrapping.

## Tools

- `tools/extract/inspect_games.py` — Inspects Unity AssetBundles/Addressables across all four games under `game_files/` and dumps `TextAsset`s to `extracted/<game>/`.

### Setup

```powershell
# Using Python 3.10+ (UnityPy requires Python 3.10+)
py -3.10 -m venv .venv
.\.venv\Scripts\python.exe -m pip install UnityPy
.\.venv\Scripts\python.exe tools\extract\inspect_games.py
```

## Archive Format Notes (Initial Discovery)

- **Last Bible: New Testament (`LastBibleTestament`)**:
  - `4.jar` (ZIP): 146 entries (`0.dat`–`5.dat`, `m*.dat`, etc.)
  - `5.jar` (ZIP): `data.ggz` (249 KB)
  - `6.jar` (ZIP): 40 `.mld` sound files
  - `0.jar`–`3.jar`: binary offset-table packs
  - `Localization`: G-MODE wrapper CSV (`"Key","ja","en"`)
- **Last Bible: New Testament II (`LastBibleTestament2`)**:
  - `4.jar` (ZIP): 134 entries (`0.dat`–`6.dat`, `m*.dat`, etc.)
  - `5.jar` (ZIP): `data.ggz` (505 KB)
  - `6.jar` (ZIP): 45 `.mld` sound files
  - `0.jar`, `2.jar`: binary offset-table packs
  - `Localization`: G-MODE wrapper CSV (`"Key","ja","en"`)
- **Last Bible: New Testament III (`LastBibleTestament3`)**:
  - Unity `file` bundle contains 167 raw `TextAsset`s directly:
    - `scr000.scb`–`scr065.scb`, `scr999.scb` (header `SCB001`)
    - `0.dat`–`40.dat` (game data tables)
    - `m*.dat` (maps)
  - `Localization`: G-MODE wrapper CSV (`"Key","ja","en"`)
- **Shin Megami Tensei: 20XX (`SMT20XX`)**:
  - `DDv` (407,826 bytes): multi-file container with an appended ZIP (`sprcol.bin`)
  - `Localization`: G-MODE wrapper CSV (`"Key","ja","en"`)

## Planned Layout

```text
g-mode-smt-translations/
├── tools/
│   └── extract/
│       └── inspect_games.py
├── games/
│   ├── LastBibleTestament/
│   ├── LastBibleTestament2/
│   ├── LastBibleTestament3/
│   └── SMT20XX/
├── .gitignore
└── README.md
```

Each game folder under `games/` will contain:
- `strings/*.tsv` (JP→EN lookup tables, following Tokyo Requiem's format)
- `plugin/` (BepInEx/HarmonyX plugin or Mono.Cecil hooks)
- `tools/` (game-specific extractors/disassemblers/checkers)

## Legal

Unofficial, non-commercial fan translation tooling. *Megami Tensei*, *Last Bible*, and *Shin Megami Tensei* © ATLUS. *G-MODE Archives* © G-MODE Corporation.
