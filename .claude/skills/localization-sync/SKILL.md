---
name: localization-sync
description: Move UI strings between the two copies that exist - the public YAML files (DocsPublic/game/<lang>.yaml) and the Unity Localization string table. Use whenever a task touches UI strings, localization keys, the string table or the YAML: importing, exporting, adding, renaming or removing a key, or auditing coverage. Also use before answering any question about which copy is authoritative. Several traps here fail silently rather than loudly.
---

# Syncing localization

**Read `Assets/Addressables/CLAUDE.md` first, every time.** It carries the key grammar and a list of
traps that have already cost a session each; the two copies, the menu items between them and the
file format are `Docs/Architecture/LOCALIZATION.md`, sections 4-5 - including one that fails quietly: `GetLocalizedString` never returns null for a
missing key.

## Which copy is authoritative

- **`DocsPublic/game/<code>.yaml` for VALUES.** It is where people - the developers and translators
  who never open Unity - edit text. Edit it, then `Tools/Localization/Import Strings (YAML → table)`.
- **The table for IDS and for what the game reads.** A tool that adds or renames keys
  (`Create Missing Entries`, the UXML harvest, a rename in the shared data) writes the table; run
  `Tools/Localization/Export Strings (table → YAML)` straight after it.
- **Rename in the table, never in the YAML** - a key renamed in the file imports as a new entry with a
  new id, and every UXML binding stays on the old one.
- `Services.Shared.Tests`' `StringsYamlParityTests` fails whenever the two disagree, and its message
  says which of the two menu items to run.

## Permission

`execute_menu_item` on `Import Strings` and `Export Strings` is allowed **without asking** - the
text was written in a file the author can read and review, and the sync only moves it.

**One thing this does NOT cover:** `Tools/Localization/Remove Keys Missing From YAML`. It deletes
entries, and their ids with them, rather than moving text. Ask first.

**Report every sync run and the summary line it logged** (`files, keys, added, changed,
unchanged`), same as any other change.

## Editing the YAML by script

- The reader is strict: only `# comment`, `key: "…"` and `key: |-` + two-space-indented lines. A
  scripted edit that produces anything else makes the whole import refuse, with file and line.
- Keep it UTF-8 **without** BOM and `\n` endings; the export writes exactly that, and a stray BOM or
  CRLF is diff noise in the public repository even though the reader tolerates both.
- Cheapest safe route for bulk edits: edit the table (via `LocalizationTable.SetValue`), then Export -
  the writer then decides quoting and block form.

## A level's own strings are a different system

Inline per-language text with no keys, resolved through `BH.Core.Services.LocalizationService`.
`Assets/Addressables/CLAUDE.md` explains the split - do not sync those.
