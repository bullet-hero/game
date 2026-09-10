---
name: localization-sync
description: Move UI strings between the three copies that exist — Strings.csv, the Unity Localization string table, and the Google Sheet. Use whenever a task touches UI strings, localization keys, the string table, the localization CSV or the sheet: importing, exporting, pulling, pushing, adding or renaming a key, or auditing coverage. Also use before answering any question about which copy is authoritative. Several traps here fail silently rather than loudly.
---

# Syncing localization

**Read `Assets/Addressables/CLAUDE.md` first, every time.** It carries the key grammar, which of the
three copies is authoritative, the sync tool, and a list of traps that have already cost a session
each — including two that fail quietly: `GetLocalizedString` never returns null for a missing key,
and `Csv.Export` silently corrupts an entry whose key is empty.

## Permission

Importing `Strings.csv` into the string table, exporting the table back out, and pulling/pushing the
Google Sheet are all allowed **without asking**, `execute_code` included. The text itself was written
in a file the author can read and review; the sync only moves it between the three copies.

**Two things this does NOT cover:**

- `removeMissingPulledKeys` / `removeMissingEntries: true` — these DELETE entries rather than move
  them. Ask first.
- Pulling against a sheet that has not just been verified with `diff`.

**Report every sync run and what it moved**, same as any other change.

## Editing `Strings.csv` by script

- **Patch it as BYTES.** A text round trip normalizes the deliberate CRLF/LF mix and reflows every
  multi-line value.
- **Preserve the BOM the file had.** A `utf-8-sig` write that stamps a stray BOM has already eaten a
  localization key once.

## A level's own strings are a different system

Inline per-language text with no keys, resolved through `BH.Core.Services.LocalizationService`.
`Assets/Addressables/CLAUDE.md` explains the split — do not sync those.
