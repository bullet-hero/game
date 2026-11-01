# AGENTS.md - `Assets/Addressables` (localization)

Read the root `AGENTS.md` first. This file is what must not go wrong with a **UI string** - a key,
the table assets or the public string files. The full description (two systems, two copies, the menu
items, the file format, the test locks, what stays English, `zh`, `ja`, `ko`, `es`, `fr`, `pt`, `de`) is
`Docs/Architecture/LOCALIZATION.md`, its sections numbered as this file's used to be; moving strings
between the copies is the `localization-sync` skill.

## Mental model

- **Two localization systems.** UI chrome is Unity Localization, one `Strings` table, keyed. Level
  content is the SDK's `IString`/`StringLocalized`: no keys, never in the table, never synced.
  `LocalizationService.Current` owns the language; `SettingsApplier.ApplyUnityLocale` is the only
  thing that touches `SelectedLocale` (LOCALIZATION.md §1).
- **Two copies.** `DocsPublic/game/<code>.yaml` is EDITED and authoritative for VALUES;
  `Assets/Addressables/Strings/Strings*.asset` is what the game reads and alone carries the ids.
  `Tools/Localization/Import Strings` / `Export Strings` move between them; `StringsYamlParityTests`
  fails when they disagree (§4). The YAML format is a strict three-shape subset (§5).
- **UXML binds by NUMERIC ID** (`entry="Id(n)"`, table `GUID:e8e08775e57045841a1ff26de2b75100`): a
  rename breaks nothing while the id survives, and grepping UXML for a key finds nothing - look the
  id up in `Strings Shared Data.asset` (§2). A `BuildSpec`'s `Texts` are deliberately not here.
- **Strings chosen at runtime** go through `ILocalizedText`, never `LocalizationTextService` itself
  (`UnityEngine.Localization` is referenced by `Core` and `Services.Root` alone); C#-placed text
  follows the language through `LocalizedBinder` (§9).

## The key grammar is a rule

`<scope>_<domain>[_<sub-domain>…]_<key>` - at least three segments, a single `_` between them,
kebab-case inside one, lowercase. `LocalizationKeyFormat` enforces it (§3). Keys declared in code
are DERIVED, never written twice: a generator's hint is `"hint_" + NameKey`, a rule's key is its TYPE
NAME (`RuleCoverageTests` - rename the type, not the key), an enum's is `EnumKeys.Key` (§9).

## Traps - every one has already happened here (full statements: LOCALIZATION.md §7, §8-§13)

- **`GetLocalizedString` NEVER returns null for a missing key** - it ships
  `No translation found for '…'`. The honest test is `GetTableEntry(table, key).Entry == null`.
- **NEVER build a `TableReference` from the `"GUID:…"` string in C#** - it is read as a collection
  NAME, every key returns null and it looks like "the table did not load". `new Guid("e8e0…")`.
- **A domain reload silently reverts an unfinished table edit.** Mutate, `SaveAssets`, verify on
  disk (and Export) in ONE `execute_code` call; anything that compiles can land in the gap.
- **Rename in the TABLE, never in the YAML** - a YAML rename imports a new id and orphans every
  binding. `Remove Keys Missing From YAML` deletes and needs the author's permission.
- **Grepping a LOCALE asset for a key proves nothing** - only the shared data has `m_Key:`; grep the
  YAML. **A key is not a value** (an empty referenced entry shows the uxml's design-time `text=`),
  and **a cleared key is not a deleted entry** (a `New Entry` orphan that Export skips).
- **Harvested markup carries XML entities verbatim** (`&amp;`) - decode before the table. After any
  harvest run check: every `.uxml` parses, no file lost a line, no BOM changed.
- **`placeholder-text` binds as `placeholderText`**; a `TextField`'s `text` is its VALUE (§12).
- **Angle brackets in a value are eaten by rich text** - write `[TRACK]`, not `<TRACK>`.
- **`IsSmart` is opt-in per entry** - only `LocalizationTable.SetValue`/`SetValueIfEmpty` set it (§13).
- **An enum dropdown is read by INDEX** (`LocalizedEnumDropdown<T>`); `Enum.Parse(dropdown.value)`
  throws once a row is translated.
- **A shortcut never goes in a tooltip string** - `TooltipRouter` appends the live binding (§8).
- **A generator's `?` is a WINDOW** (`_header`/`_body`), a form section's a TOOLTIP (bare key).
- **`runtime-text` / `runtime-key`** mark text or a hint key a view fills; binding a row template's
  dummy text repaints it over the real value (§9, §11).

## Docs

- `Docs/Architecture/LOCALIZATION.md` - how the UI strings work: every section above in full, the
  workflows not in the skill (diagnose, add, remove, add a locale), the audit tools, `zh`, `ja`, `ko`, `es`, `fr`, `pt` and `de`.
- `localization-sync` skill - which copy to edit, Import/Export, scripted YAML edits, permission.
- `Assets/Addressables/TEXT-STYLE.md` - how every string is written; `LocalizationStyleTests` locks it.
- `DocsPublic/game/README.md` - the translator-facing rules; the glossary is
  `DocsPublic/<lang>/docs/2_editor/7_reference/1_glossary.md` (§10).
- `Docs/Issues/LOCALIZATION_HISTORY.md` - why it is built this way, and what it replaced.
