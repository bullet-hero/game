# CLAUDE.md — Assets/Addressables (localization)

Everything about **UI strings**: where they live, how to change them, and the traps that have
already cost a session. Read this before touching any localization key, table asset, CSV or the
Google Sheet.

## Google project

```
Owner gmail        - kostyachurakov@gmail.com
Application name   - Bullet Hero
Project number     - 213733652166
Project ID         - bullet-hero-506219

Sync tool          - Helpers/LocalizationSync/sheet_sync.py
Sheet Id           - 1lDXgD5QF8peluFOFSmnFa5ec1lgwy63SDIsHON7biRA
Credentials        - path in the BH_SHEETS_JSON_CREDENTIALS_PATH environment variable
```

The credentials file is an **OAuth desktop client**, the same one Unity uses — not a service
account. See "Authentication" below for what that costs.

---

## 1. There are TWO localization systems. Do not confuse them.

| | **UI chrome** | **Level content** |
|---|---|---|
| What | Menus, settings, the editor, hints | A level's name, description, Text objects |
| Tech | Unity Localization (`com.unity.localization`) | Custom: `IString`/`StringLocalized` in the SDK |
| Keys | Yes — one `Strings` table | **No keys at all** — the author writes text per language inline |
| Resolved by | `LocalizationSettings.StringDatabase` | `BH.Core.Services.LocalizationService.Resolve(IString)` |
| Language owner | `LocalizationSettings.SelectedLocale` (mirrored) | `LocalizationService.Current` (**source of truth**) |

`Services.Root`'s `SettingsApplier.ApplyUnityLocale` is the **only** bridge: it points Unity
Localization at whatever `LocalizationService` resolved. Nothing else should touch
`SelectedLocale`.

This file is about the **first** column. A level's own strings are content that travels inside the
level folder and never appears in the table.

## 2. Where the UI strings live

```
Assets/Addressables/Strings/
    Strings.asset                 StringTableCollection
    Strings Shared Data.asset     the KEY LIST (171 keys) - key <-> numeric id
    Strings_en.asset              English values, by id
    Strings_ru.asset              Russian values, by id
    Strings.csv                   the exchange format (see below)
Assets/Addressables/Localization/
    Localization Settings.asset   project locale, available locales
    English (en).asset / Russian (ru).asset
```

Table collection GUID: `e8e08775e57045841a1ff26de2b75100`. Only **en** and **ru** ship.

**UXML binds by NUMERIC ID, never by key name:**

```xml
<ui:Label text="Quit window" class="text1">
    <Bindings>
        <UnityEngine.Localization.LocalizedString property="text"
            table="GUID:e8e08775e57045841a1ff26de2b75100" entry="Id(2062250668032)"/>
    </Bindings>
</ui:Label>
```

Two consequences that decide almost every workflow below:

- **Renaming a key breaks nothing** — as long as the entry keeps its id.
- **Grepping the UXML for a key name finds nothing.** The readable key exists only in
  `Strings Shared Data.asset`. To find who uses a key, look its id up first.

The `text=`/`label=` attribute is a design-time fallback for UI Builder; the binding overwrites it
at runtime.

## 3. The key grammar is a rule, not a habit

```
<scope>_<domain>[_<sub-domain>…]_<key>
```

At least **three** segments, a **single** `_` between them, `kebab-case` inside one, lowercase only.
Scopes in use: `root`, `menu`, `game`, `settings`, `editor`, `level`, `editor-settings`, `hint`.

```
root_common_game-name
menu_quit-window_title
settings_graphics_postprocessing_render-bloom
hint_editor_timeline-level_header
```

Enforced by `BH.Shared.Utils.LocalizationKeyFormat` (`Assets/Code/Shared/Utils/`, covered by
`Shared.Tests/LocalizationKeyFormatTests`). The whole table was migrated off `menu__quit-window__title`
(double underscores) — if that shape reappears, something bypassed the grammar.

## 4. Three copies exist. Know which one you are editing.

```
Google Sheet  <--- Push/Pull (OAuth) --->  Unity table assets  <--- Import/Export CSV --->  Strings.csv
      ^                                                                                          ^
      '------------------------ Helpers/LocalizationSync/sheet_sync.py -------------------------'
```

- **The table assets are what the game reads.** Everything else is an authoring surface.
- **Nothing in this loop needs the author.** The sheet is reachable from the shell
  (`sheet_sync.py`) and the table is reachable from Unity (`execute_code`, section 6). The one
  exception is re-running `sheet_sync.py auth` when the OAuth token expires, which needs a browser.
- **The sheet is where humans edit text**, including translators who will never open Unity.
- **`Strings.csv` is the exchange format** and the file the sync tool reads and writes.

**The sheet's layout is Unity's own**: column A `Key`, then one column per locale
(`English(en)`, `Russian(ru)`). **The numeric id lives in the NOTE on the key cell.** That note is
load-bearing — see the traps.

`sheet_sync.py` matches sheet columns to CSV columns **by name**, so adding a locale to the project
needs no change to the tool.

## 5. The sync tool

```
Helpers/LocalizationSync/
    sheet_sync.py        auth / pull / push / diff
    requirements.txt
    .venv/               gitignored, already created
    .token.json          gitignored - the cached OAuth token IS a credential
    Backups/             gitignored - a copy of the csv before every pull
```

Always use the venv's interpreter:

```
P=Helpers/LocalizationSync/.venv/Scripts/python.exe
$P Helpers/LocalizationSync/sheet_sync.py diff     # what differs between sheet and csv
$P Helpers/LocalizationSync/sheet_sync.py pull     # sheet -> csv   (backs the csv up first)
$P Helpers/LocalizationSync/sheet_sync.py push     # csv   -> sheet (values AND id notes)
```

If the environment variable is not visible in the shell, pass `--credentials <path>`; the Windows
user variable can be read with
`[Environment]::GetEnvironmentVariable('BH_SHEETS_JSON_CREDENTIALS_PATH','User')`.

### Authentication

The credential is an OAuth desktop client, so the flow needs a browser **once**:
`sheet_sync.py auth`. After that the refresh token is cached and every run is headless.

**While the Google app is in Testing status the refresh token expires after 7 days.** When a run
fails with "Cached token could not be refreshed", ask the author to run `auth` again — you cannot
do it yourself. Publishing the app (Google Auth Platform → Publish app) removes the expiry; the
"unverified app" warning that replaces it is harmless below 100 users.

A **service account** would remove the browser entirely, and the tool already accepts one — but
Unity's own Google plugin does **not** support service accounts, so the Editor side would still
need OAuth. Two credentials against one sheet is a supported arrangement.

## 6. Workflows

**Change existing text.** Edit it in the sheet (or in `Strings.csv` and `push`), then pull it into
the table - see below. No author involvement is needed for any of it.

**Pull the sheet into the table, headlessly.** Unity caches its own OAuth token, so
`mcp__UnityMCP__execute_code` can drive the Google plugin directly. Verify with `diff` FIRST - this
collection deletes entries the sheet is missing (see the traps):

```csharp
var collections = UnityEditor.Localization.LocalizationEditorSettings.GetStringTableCollections();
UnityEditor.Localization.StringTableCollection target = null;
foreach (var c in collections) { if (c.TableCollectionName == "Strings") target = c; }

UnityEditor.Localization.Plugins.Google.GoogleSheetsExtension ext = null;
foreach (var e in target.Extensions)
{
    var g = e as UnityEditor.Localization.Plugins.Google.GoogleSheetsExtension;
    if (g != null) ext = g;
}

var google = new UnityEditor.Localization.Plugins.Google.GoogleSheets(ext.SheetsServiceProvider);
google.SpreadSheetId = ext.SpreadsheetId;
google.PullIntoStringTableCollection(ext.SheetId, target, ext.Columns, ext.RemoveMissingPulledKeys, null, false);

UnityEditor.EditorUtility.SetDirty(target.SharedData);
foreach (var t in target.StringTables) UnityEditor.EditorUtility.SetDirty(t);
UnityEditor.AssetDatabase.SaveAssets();
return "entries=" + target.SharedData.Entries.Count;
```

Swap `PullIntoStringTableCollection` for `PushStringTableCollection` to go the other way. **The MCP
code path is CodeDom, i.e. C# 6** - no string interpolation, no expression-bodied members - and it
resolves nothing implicitly, so spell every type out fully as above.

**Diagnose a string that will not resolve.** `HintService` distinguishes the two causes in its
warning: "no localization entry for X" means that key is genuinely absent, while "the string table
did not load" means NO key resolves and that key is only the symptom. Either way the check is one
`execute_code` call, and it works in EDIT MODE - the table loads there fine:

```csharp
UnityEngine.Localization.Tables.TableReference t = new System.Guid("e8e08775e57045841a1ff26de2b75100");
var r = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase.GetTableEntry(t, "some_key");
return r.Entry == null ? "NULL" : r.Entry.GetLocalizedString();
```

**Confirm a pull actually moved data.** An unchanged entry count proves nothing. Read one value back
out of the table after pulling (`target.SharedData.GetEntry(key)`, then that id from the `en` table)
and compare it to the sheet.

**Add a key.** Append a row with a **blank Id** — Unity mints one on import/pull. Validate the key
against the grammar first. If it is bound from UXML, the binding needs the minted id afterwards, so
the order is: add row → author pulls → read the new id out of `Strings Shared Data.asset` → write
`entry="Id(n)"` into the uxml.

**Rename a key.** Change only the `Key` cell and leave the id note alone. The entry is renamed in
place and every UXML binding survives.

**Add a locale.** Add it in `Localization Settings.asset`, push, and the tool picks the new column
up by name on the next round trip.

**Verify.** `sheet_sync.py diff` should end with three `none` lines. To check csv against the table,
compare key sets and the `Id` column against `Strings Shared Data.asset`.

## 7. Traps — every one of these has already happened here

- **`GetLocalizedString` NEVER returns null for a missing key.** `LocalizedStringDatabase`
  substitutes its `NoTranslationFoundMessage`, so an `IsNullOrEmpty` check ships
  `No translation found for '…'` to the player as if it were real text. The only honest test is
  `LocalizationSettings.StringDatabase.GetTableEntry(table, key).Entry == null`. `GetTableEntry` is
  synchronous and returns a `TableEntryResult`, **not** an `AsyncOperationHandle` — which is what
  lets `Services.Root` call it without referencing `Unity.ResourceManager`, a reference it
  deliberately does not have.
- **`Csv.Export` cannot round-trip an entry with an EMPTY key.** It writes a blank record with no
  id (package `Editor/Plugins/CSV/CSV.cs`, the `IsNullOrEmpty(row.KeyEntry.Key)` continue), and
  re-importing that mints a junk `New Entry`. Fix an empty key **in the Editor, before exporting**.
- **NEVER build a `TableReference` from the `"GUID:…"` string in C#.** The implicit
  `string -> TableReference` conversion takes the whole string as a collection **NAME**
  (`ReferenceType = Name`); the `GUID:` prefix is parsed by `TableReferenceFromString`, which is
  `internal` and reachable only from the serialization path that reads the uxml attribute. So the
  string form compiles, looks exactly like what the uxml carries, and then searches forever for a
  collection literally named `GUID:e8e0…`. Every key returns null - which reads as "the table did
  not load", because that is precisely what happened. Use the public `Guid` overload:
  `TableReference t = new Guid("e8e08775e57045841a1ff26de2b75100");`. This cost a full round of
  wrong diagnosis; the table and the keys were never at fault.
- **A key existing is not the same as it having a VALUE.** Two entries once shared the key
  `settings__graphics__postprocessing__title`; the text lived on the copy no UXML referenced, while
  the referenced entry was empty. Nothing looked wrong, because a binding that resolves to an empty
  string leaves the label showing the design-time `text=` from the uxml - which happened to read
  correctly. Deleting the duplicate then took the only copy of the text with it. When auditing,
  compare the SHARED entry count against the row count in each locale asset, and grep for a blank
  `m_Localized:`; they should agree and there should be none.
- **A cleared key is not a deleted entry.** Clearing the key of a duplicate left an orphan that
  Unity displays as `New Entry`; it then rode into the sheet. Delete the entry, do not blank it.
- **`removeMissingEntries: true` on CSV import deletes every entry absent from the file.** The
  built-in menu passes `false`. Never reach for `true` to remove one row.
- **Do NOT press Push in Unity's Google extension after the layout is established** unless the
  sheet is meant to be overwritten wholesale — and never with a different column mapping, which
  would strip the id notes.
- **The id notes are what make renames safe.** If they are missing, Unity's Google `KeyColumn`
  falls back to matching by name and an unrecognised name becomes a NEW entry plus an orphan.
  After any import that mints ids, backfill the csv's `Id` column from
  `Strings Shared Data.asset` and `push`, or the notes stay empty for those rows.
- **This collection has `RemoveMissingPulledKeys = true`.** A pull therefore DELETES every table
  entry the sheet does not carry. That is the right setting while the sheet is authoritative, but it
  means a partial or half-written sheet destroys entries rather than ignoring them - never pull
  against a sheet you have not just verified with `diff`.
- **The CSV import MENU ITEM is out of reach.** `CONTEXT/StringTableCollection/Import/CSV...` needs
  the collection selected in the Project window (it asserts `Expected StringTableCollection`), and
  MCP has no action that sets the selection. Use the pull in section 6 instead, which needs no
  selection at all.

## 8. The hint system's slice of the table

89 of the 171 entries are editor hints, all under the `hint_` scope. A `?` button in UXML carries
the **full** key:

```xml
<BH.Services.Shared.Elements.HintTooltipButton key="hint_editor_console"/>
<BH.Services.Shared.Elements.HintWindowButton  key="hint_editor_timeline-level"/>
```

- A **tooltip** hint is one entry: the key itself.
- A **window** hint is two: `<key>_header` and `<key>_body`.
- Hint text is **rich text** (`<b>`, `<i>`) and may contain real newlines; the CSV quotes them and
  the sheet holds them fine.
- `Services.Editor`'s `HintKeyValidator` (`Tools/Localization/Validate Hint Keys`) checks every
  authored key and catches a key used as both kinds.
- The **Guidelines** tab in Editor Settings builds its index from the table itself — every
  `hint_*_header` entry — so a hint added here appears there by existing.

The design of the surfaces themselves is in `Assets/Code/Services/Root/CLAUDE.md`, "Hints".
