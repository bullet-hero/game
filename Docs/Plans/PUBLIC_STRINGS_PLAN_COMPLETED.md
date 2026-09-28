# Public UI strings as YAML in DocsPublic - plan

## Goal

The game's UI strings live in `DocsPublic/strings/<lang>.yaml` (public, MIT) as the one editable
source; a local Editor tool imports them into the Unity string table and exports back; the Google
Sheet, `sheet_sync.py`, the OAuth asset and `Strings.csv` are gone.

## Context

Today there are three copies - the Google Sheet, the Unity table assets, `Strings.csv` - synced by
`Helpers/LocalizationSync/sheet_sync.py` (OAuth) and Unity's `GoogleSheetsExtension`
(`Assets/Addressables/Strings/Strings.asset` lines ~19-54). The whole procedure and its traps are
`Assets/Addressables/CLAUDE.md` and the `localization-sync` skill.

The author's decisions:
- **A1**: Unity Localization stays the runtime. The 1246 UXML bindings by numeric id
  (`entry="Id(…)"`) are untouched; ids stay private in `Strings Shared Data.asset`.
- **Location `DocsPublic/strings/`**, one file per language - **not** under `DocsPublic/<lang>/`,
  which is the site's content. The site does not route `strings/`.
- **Format YAML**: a flat `key: value` map; multi-line values as a `|-` block, so the hint bodies
  (~190 KB of multi-paragraph rich text) read cleanly in a GitHub pull request.

Measured: 3117 keys, en and ru fully filled, all three comment columns empty (nothing lost by
dropping them). Values contain rich text (`<b>`, `<color=#…>`, `<link="…">`), smart-string braces
`{…}`, quotes, colons and `#`. 134 values are multi-line. **This plan runs after
`IN_GAME_DOCS_REMOVAL_PLAN_COMPLETED.md`**, which deletes the 97 `guide_*`, 32 `term_*` and ~4 Guidelines-tab keys - expect ~2980 keys (measure).

**Security**: `Assets/Addressables/Localization/Google Sheets Service.asset` holds an OAuth client
secret and is tracked in git. Deleting the file does not remove it from history; the author must
revoke it in Google Cloud Console (project `bullet-hero-506219`). Tell the author at the end.

Must not break: BuildSpec texts (`Services.Shared`'s `Build/`) never enter the table or the YAML -
they are deliberately per-build (`Assets/Addressables/CLAUDE.md` §2). `LocalizationTable`'s rule
"tools create entries, never delete" stays; deletion becomes an explicit separate action.

## Files

Created:
- `DocsPublic/strings/en.yaml`, `DocsPublic/strings/ru.yaml`
- `DocsPublic/strings/README.md` - for translators (English)
- `Assets/Code/Services/Editor/Localization/StringsYaml.cs` - reader + writer for the subset
- `Assets/Code/Services/Editor/Localization/StringsSync.cs` - menu items
- `Assets/Code/Services/Shared/Tests/StringsYamlTests.cs` - writer/reader round trip
- `Assets/Code/Services/Shared/Tests/StringsYamlParityTests.cs` - table == YAML

(Check first that `Services.Shared.Tests` already references `Services.Editor` - the existing
`LocalizationTableTests` calls `LocalizationKeyAudit`, so it does. If it does not, stop and ask:
rule 5, no new asmdef edits.)

Modified:
- `Assets/Code/Services/Editor/Localization/LocalizationTable.cs` (header comment, line ~14-16)
- `Assets/Code/Services/Shared/Tests/LocalizationStyleTests.cs:14`, `Assets/Code/Core/Utils/LevelCopyNaming.cs:17` (sheet mentions)
- `Assets/Addressables/CLAUDE.md` - "Google project" block, §4, §5, §6, §8, §13, §14 and any other
  sheet/CSV section
- `.claude/skills/localization-sync/SKILL.md`
- `.claude/rules/mcp-usage.md` (the localization exception)
- `Docs/Issues/LOCALIZATION_HISTORY.md` (closing line in §10)
- `DocsPublic/CLAUDE.md`, `DocsPublic/README.md`
- memories `strings-csv-reexport-after-scripted-edit.md`, `utf8-sig-writes-stamp-boms.md` and
  their `MEMORY.md` lines

Deleted:
- `Assets/Addressables/Strings/Strings.csv` + `.meta`
- `Helpers/LocalizationSync/` (whole folder, incl. gitignored `.venv`, `.token.json`, `Backups/`)
- `Assets/Addressables/Localization/Google Sheets Service.asset` + `.meta`
- the `GoogleSheetsExtension` entry inside `Strings.asset`

## Steps

### 1. The YAML subset (`StringsYaml.cs`)

Namespace `BH.Services.Editor.Localization`. Writer and reader are exact inverses on this subset
and nothing else:

```yaml
# Bullet Hero UI strings - en. Edit values only; keys come from the game.
editor_common_apply: "Apply"
hint_editor_timeline-level_body: |-
  <b>The whole level at once.</b>

  Every object is a bar...
```

- File: UTF-8 **without** BOM, `\n` line endings, first line a `#` comment, then keys in ordinal
  sort order, one per entry.
- Key: must pass `BH.Shared.Utils.LocalizationKeyFormat` (the grammar), written bare, followed by
  `: `.
- **Single-line value** → double-quoted. Escapes: `\\`, `\"`, and `\n`, `\t`, `\r` for those
  characters. Nothing else is escaped (Cyrillic, `<`, `{`, `#`, `:` stay literal).
- **Multi-line value** (contains `\n`) → `|-` block, each line indented two spaces, blank lines
  written as empty lines. The writer uses the block **only when it round-trips exactly**: no `\r`,
  no `\t`, no line with trailing spaces, first line not starting with a space, value not ending in
  `\n`. Otherwise it falls back to the double-quoted form with `\n` escapes.
- Reader: accepts exactly these three line shapes (comment/blank at top level, `key: "…"`,
  `key: |-` + indented lines). Anything else → `FormatException` with the file name and line
  number. Duplicate key → error. Returns `SortedDictionary<string,string>`.

`StringsYamlTests` (rule 8 attributes): round trip of `""`, a value with `"` and `\`, `a\nb`,
`a\n\nb`, a value ending in `\n`, a line with trailing space, a leading-space first line, `\r\n`,
a tab, Cyrillic, `{0}` smart braces, `<link="https://x">`; reader errors on a tab-indented line,
a missing colon, a duplicate key, a bare unquoted value.

### 2. `StringsSync.cs`

Paths: `DocsPublic/strings/<code>.yaml` relative to the project root, where `<code>` is each
table's `LocaleIdentifier.Code` (`en`, `ru`).

- `Tools/Localization/Export Strings (table → YAML)`: for every locale table, write every
  shared-data key with its value (empty string when the entry is missing) through the writer.
- `Tools/Localization/Import Strings (YAML → table)`: for every YAML file whose code has a table:
  `LocalizationTable.GetOrAddEntry(key)` + `LocalizationTable.SetValue(...)` (which already sets
  `IsSmart` for `{…}`). A YAML file with no matching table → error "add the locale first".
  Keys in the table but in no YAML → listed in the log as "not in YAML (kept)". Marks dirty and
  `AssetDatabase.SaveAssets()`.
- `Tools/Localization/Remove Keys Missing From YAML`: explicit deletion - shows
  `EditorUtility.DisplayDialog` with the count and the first 20 keys; on confirm removes them from
  shared data and every table. This is the only path that deletes.
- Both import and export log a one-line summary: files, keys, added, changed, unchanged.

### 3. Migration

1. Read the current table and export: run `Export Strings` (menu item via MCP → needs the author's
   permission until step 6 lands the standing exception).
2. Round-trip check in an `execute_code` or a temporary test: parse both YAML files, compare with
   `LocalizationTable.Find()` values for all keys → 0 differences. Also compare against
   `Strings.csv` parsed with Python `csv` (`utf-8-sig`) → 0 differences. Any difference: stop.
3. Write `DocsPublic/strings/README.md`: what the files are; translators edit **values only**;
   keys are added by the game's developers; keep every `<tag>` and `{placeholder}` exactly - the
   allowed tags are the ones in `Assets/Addressables/TEXT-STYLE.md` (copy its tag list in, since
   the game repo is private); a new language = a new `<code>.yaml`, and it needs an issue first,
   as for docs.
4. Delete the files under Deleted. Remove the `GoogleSheetsExtension` from `Strings.asset` through
   the Editor (`execute_code`: `collection.RemoveExtension(ext)` then `SaveAssets`), with the
   author's permission - never edit the `.asset` by hand behind a live Editor (memory
   `revert-asset-then-reimport`).
5. `grep -rn "sheet_sync\|Google Sheet\|BH_SHEETS\|Strings.csv\|1lDXgD5QF8peluFOFSmnFa5ec1lgwy63SDIsHON7biRA" .`
   excluding `Library/`, `Docs/Plans/*_COMPLETED.md`, `Docs/Issues/` → only the lines this plan
   rewrites below; fix each.

### 4. Parity test

`StringsYamlParityTests` (EditMode, `Services.Shared.Tests`, rule 8 attributes): for each locale
table, the YAML file exists, and key set and every value equal the table's. A missing
`DocsPublic/` → fail with "DocsPublic submodule is not checked out" (it is part of the project,
never an ignore). Failure message lists the first 20 differing keys.

### 5. Docs

- `Assets/Addressables/CLAUDE.md`: replace the "Google project" block with "Source files"
  (`DocsPublic/strings/<lang>.yaml`); §4 becomes two copies - YAML (edited) → table (what the game
  reads) - with the three menu items; delete §5 (sync tool) and the sheet-specific traps; keep the
  key grammar, the numeric-id binding, the BuildSpec exception, the `IsSmart` trap. Fix the stale
  counts ("~2000 keys" → the real count; the "171 entries" line).
- `localization-sync` skill: rewrite to YAML ↔ table: edit YAML → Import; a tool added keys to the
  table → Export; which copy is authoritative (YAML); the parity test.
- `.claude/rules/mcp-usage.md`: the localization exception now covers `execute_menu_item` on the
  three `Tools/Localization/* Strings*` items **except** `Remove Keys Missing From YAML`, which
  still needs permission.
- `LOCALIZATION_HISTORY.md` §10: one closing paragraph - the sheet was retired on this date, why,
  and that the secret was revoked (or is pending).
- `DocsPublic/CLAUDE.md`: layout gains `strings/` ("UI strings of the game, one YAML per language,
  not routed by the site"); a rule for editing them (values only, tags and placeholders kept, same
  language set as the docs); rule 5's source for UI labels → `strings/en.yaml`.
- `DocsPublic/README.md`: a short "UI strings" section pointing at `strings/README.md`.
- Memories: delete `strings-csv-reexport-after-scripted-edit.md` (the CSV is gone); rewrite
  `utf8-sig-writes-stamp-boms.md` to keep its general lesson without the CSV example; update
  `MEMORY.md`.

## Verification

- Refresh Unity, wait for the domain reload, then Pinpoint (`Docs/TESTING.md`):
  `StringsYamlTests`, `StringsYamlParityTests`, `LocalizationTableTests`, `LocalizationStyleTests`,
  `LocalizationKeyFormatTests` - report numbers; `total` must have grown by the new cases.
- Edit one value in `DocsPublic/strings/ru.yaml`, run Import → the log says `changed: 1`; Export →
  `git -C DocsPublic diff` shows no change beyond that edit (idempotence). Revert the edit and
  import again.
- `git -C DocsPublic diff --stat` after the first export: two new YAML files, nothing under `en/`
  or `ru/`.
- Manual for the author: play in the Editor with en and ru - menus, settings and a hint window read
  as before; revoke the OAuth client in Google Cloud Console.

## Out of scope

- Replacing Unity Localization (A2 - rejected).
- Level content strings (`IString` inside levels) and BuildSpec texts.
- A translation platform (Weblate, Crowdin) - the format allows it later.
- Rewriting git history to purge the secret - revocation is the fix.
- Committing, in either repo (rule 2).

## Execution notes (2026-09-25)

- **Location changed by the author mid-execution:** `DocsPublic/game/<lang>.yaml` (+ `game/README.md`),
  not `DocsPublic/strings/` - the site's own strings are expected to sit next to it later. Every path
  in the code and docs uses `game/`; the rest of this plan's `strings/` mentions are superseded.
- Measured at the switch: 2985 keys, en and ru, 104 multi-line values; YAML == table == `Strings.csv`
  with 0 differences, read back by `StringsYaml` and independently by PyYAML.
- Idempotence verified: one edited ru value → Import `changed: 1` → Export moved no bytes; edit reverted
  and re-imported, locale assets back to HEAD.
- `Assets/Addressables/CLAUDE.md` keeps its section numbers: §4 two copies, §5 the file format (was
  the sync tool), §6 workflows, §7 traps; §13 became "`IsSmart` is opt-in", §14 was deleted.
- **Left for the author** (the deletion was refused by the session's permission guard): delete
  `Assets/Addressables/Strings/Strings.csv` + `.meta`,
  `Assets/Addressables/Localization/Google Sheets Service.asset` + `.meta`, and the whole
  `Helpers/LocalizationSync/`; revoke the OAuth client in Google Cloud Console (`bullet-hero-506219`).
  The `GoogleSheetsExtension` was removed from `Strings.asset` through the Editor, so nothing
  references the service asset any more.
