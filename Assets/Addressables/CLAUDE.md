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
    Strings Shared Data.asset     the KEY LIST (~2000 keys) - key <-> numeric id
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

**There is one text that is deliberately NOT in this table**, and knowing about it prevents a long
search: a `BuildSpec`'s own `Texts` (`Services.Shared`'s `Build/`, one asset per platform-channel
pair). The string table is Addressable and ships WHOLE no matter who references it, so a key that
must not exist in another build cannot live here at all. `LocalizationTextService` consults
`BuildSpecService` first and the table second. The cost is paid where it is stated: that text does
not go through `Strings.csv`, the sheet, or a translator. See root CLAUDE.md, "Build specifications".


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

**Export the table to the CSV, headlessly.** The CSV import/export MENU items need a Project-window
selection MCP cannot make, so the export runs as code - and the column list must be passed
explicitly, since the default omits the **Id** column. That column is what carries the sheet's id
NOTES, and the notes are what make a rename safe; exporting without them strips every note on the
next push.

```csharp
var columns = new System.Collections.Generic.List<UnityEditor.Localization.Plugins.CSV.Columns.CsvColumns>();
var keyId = new UnityEditor.Localization.Plugins.CSV.Columns.KeyIdColumns();
keyId.IncludeId = true; keyId.IncludeSharedComments = true;
columns.Add(keyId);
foreach (var table in target.StringTables)
{
    var locale = new UnityEditor.Localization.Plugins.CSV.Columns.LocaleColumns();
    locale.LocaleIdentifier = table.LocaleIdentifier; locale.IncludeComments = true;
    columns.Add(locale);
}
using (var writer = new System.IO.StreamWriter("Assets/Addressables/Strings/Strings.csv", false, System.Text.Encoding.UTF8))
    UnityEditor.Localization.Plugins.CSV.Csv.Export(writer, target, columns, null);
```

**`values differ` is the line that decides whether a push is safe.** Keys only on one side are
ordinary (new work, or a rename); a DIFFERING value means the same key was written in both places
and one of them is about to lose. The sheet is where humans write, so the sheet wins - copy its text
into the table, re-export, and diff again until that line reads `none`. That is not hypothetical:
two generator-section hints had been written and translated in the sheet while a tool derived its
own text for them in the table.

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
- **A DOMAIN RELOAD SILENTLY REVERTS AN UNFINISHED TABLE EDIT, even one made the right way.**
  `RemoveEntry` + `SetDirty` + `SaveAssets` over `execute_code` reported 2545 -> 2521 and the live
  API agreed - then a recompile landed, the collection reloaded off disk, and all twenty-four keys
  were back while the VALUE writes from the same call had survived. Half the edit persisted, which
  reads as "the removal never ran". Do the mutation and its verification in ONE `execute_code` call:
  after `SaveAssets`, `File.ReadAllText` the shared-data asset and assert the keys are gone, and if
  an export is part of the job, run it in that same call too. Anything that compiles - the author
  typing in Rider, a test run, `refresh_unity` - can land in the gap.
- **Grepping a LOCALE asset for a key name proves nothing.** `Strings_en.asset` stores entry **ids**,
  not keys; only `Strings Shared Data.asset` carries `m_Key:`. A "0 matches, so it is gone" reading
  off the locale file is always 0, including when the entry is still there. Grep the shared data for
  `m_Key: <key>`, or the locale file for `m_Id: <id>`.
- **`removeMissingEntries: true` on CSV import deletes every entry absent from the file.** The
  built-in menu passes `false`. Never reach for `true` to remove one row.
- **`removeMissingEntries: false` DELETED ENTRIES ANYWAY - measured, not theorised.** Adding six
  keys by editing the CSV and importing it with that flag `false` took the table from **2129 entries
  to 2096**: the six were added and **thirty-nine were removed** - every key the table had that the
  CSV did not, which was the `settings_profile_*` block, added to the table and never exported. So
  the flag did not do what its name and the line above promise, and the failure is silent: the
  import reports nothing and the count only moves if you look. The tables were closed and had to be
  restored with `git checkout HEAD -- "Assets/Addressables/Strings/Strings*.asset"`.

  **Therefore: do not add a key by importing the CSV.** Two safe routes, in order of preference:
  1. **Write the entries straight into the table** (`SharedData.AddKey` / `table.AddEntry`), then
     **export**. That touches exactly the keys you name and nothing else - it is what shipped the six
     `editor_copy-level_*` / `level_copy_*` keys.
  2. If an import is genuinely the only option, **export first and diff**: the file must contain
     every key the table has before it is allowed to write back. The rule in section 14 ("export →
     edit the CSV → import") is not a preference, it is what keeps this from happening - and the
     measurement above is what it costs when the export half is skipped.

  The CSV being BEHIND the table is the ordinary state, not an exceptional one: every key added in
  the Editor since the last export is in it. Check with an export to a scratch file and a set
  difference before any import.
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
- **The UXML harvest carries XML ENTITIES into the table verbatim.** `text="Save &amp; Close"` is
  correct XML and decodes to `Save & Close` when Unity reads the attribute - but the harvester reads
  the raw attribute TEXT, so the entry became the literal `Save &amp; Close`, and a binding writes
  the entry through unchanged. Sixteen entries shipped that way (`&amp;`, `&apos;`, `&quot;`); the
  key `settings_editor-settings_quot-level-quot-file-format` is the fossil, since the key was derived
  from `&quot;level&quot;`. All decoded. Anything harvested from markup has to be entity-decoded
  before it lands in the table.
- **Angle brackets in a value are eaten by rich text.** Every hint and every guide body is rich text,
  so `<TRACK>` or `<link to the original>` in a template reads to the parser as an unknown tag and
  vanishes on screen. Use square brackets for a placeholder - `[TRACK]`.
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
- The **Guidelines** tab no longer indexes them. It used to list every `hint_*_header` entry, which
  made it a table of contents of the CONTEXTUAL hints — and a contextual hint away from its panel
  says nothing. See `guide_` below.

The design of the surfaces themselves is in `Assets/Code/Services/Root/ViewsUnmanaged/CLAUDE.md`, "Hints".

### A `tooltip=` is drawn by this project, not by UI Toolkit

`VisualElement.tooltip` has no surface in a player build - the painting lives in `UnityEditor` and
never ships - so `Services.Root`'s `TooltipRouter` draws it instead, and a `tooltip` attribute is a
localization key's home exactly like `text` is. Bind it, harvest it and translate it the same way.
Two things follow for the text itself: **a shortcut never goes in the string** (the router appends
the live binding through `TooltipShortcutRegistry`, which is why four entries lost their `(Ctrl+D)`),
and the line stays one sentence - anything needing a paragraph is a `?` hint.

### `guide_` is the hint system's opposite half

The author's guide (Editor Settings → Guidelines) is the text that belongs to NO panel: what a level
is, which resources it needs, how the licensing policy works, how to work faster. A `?` button can
never hold any of it, which is why it needs a scope of its own rather than more `hint_` entries.

- **Three entries per article**, not two: `<key>_header`, `<key>_summary`, `<key>_body`. The summary
  is the line under the title in the LIST and never appears in the window — a title alone does not
  tell an author whether the next four minutes are worth spending. `LocalizationKeyFormat.Summary`
  derives it, beside `Header`/`Body`.
- **A section heading is `guide_section_<name>`** and is one plain entry.
- **The list itself is `Services.GameEditor`'s `GuideCatalog`**, hand-written in code, because the
  ORDER is editorial: `first-level` is read after `what-is-level` and sorts before it. Every key in
  it is therefore a key declared in code, so `Audit Keys` and `LocalizationTableTests` fail the build
  on an article whose text was never written.
- **The glossary is an ordinary article whose text is GENERATED**: `Rebuild Glossary` writes
  `guide_reference_glossary`'s header and body out of `Terms.tsv` (§10), so it can never drift from
  the terms. Only its summary is hand-written. It was `hint_editor_glossary` until the derived list
  was replaced — no `?` button carries that key, so it had no declarer left.
- **How every string in the table is written is `Assets/Addressables/TEXT-STYLE.md`** - the voice,
  the five labelled-paragraph kinds, the eight colours, how a technical name and a link are marked,
  and the measured list of what UI Toolkit's rich text actually supports. Read it before writing a
  hint, a guide article or a tooltip.
  **`Services.Shared.Tests`' `LocalizationStyleTests` is its lock**: punctuation, balanced rich-text
  tags, links that resolve to a real window, and guide summaries staying plain text. The two
  exemptions it carries (`MixedValueUI.Dash`'s two label entries, and the two permission templates)
  are the only ones there are.
- `Terms.tsv` obeys the same style, because `Rebuild Glossary` writes its notes into
  `guide_reference_glossary_body` verbatim - and `GlossaryTool.BuildBody`'s own separator is a
  spaced hyphen for the same reason.

## 9. Strings that are built in C#

UXML binds by numeric entry id, and a string CHOSEN AT RUNTIME cannot be one: which generator is
selected, which rule fired, which operation is being undone. Those resolve through
`Services.Root`'s **`LocalizationTextService`** (implementing `Services.Shared`'s `ILocalizedText`),
which is now the single owner of the table GUID and of the honest-miss check.

- **Ask for `ILocalizedText`, never for the class.** `UnityEngine.Localization` is referenced by
  `Core` and `Services.Root` ALONE, and no screen assembly should get that reference. The interface
  lives in `Services.Shared` for exactly that reason.
- **Text placed from C# follows the language through `LocalizedBinder`** (`BindText`, `BindLabel`,
  `BindTooltip`, and a general `Bind` taking a setter). It holds elements weakly and re-resolves on
  `ILocalizedText.LanguageChanged`, which `SettingsApplier.UpdateLanguage` pushes AFTER
  `ApplyUnityLocale` - a listener woken earlier would read the table on the previous locale.
- **Enum dropdowns go through `LocalizedEnumDropdown<T>`**, whose value is read back by INDEX. There
  are 22 call sites doing `Enum.Parse(typeof(X), dropdown.value)`, and every one of them throws once
  the choices are translated. Keys are derived: `EnumKeys.Key` gives `enum_<type>_<value>` in
  kebab-case.
- **Keys declared in code are derived, never hand-written twice**: a generator's hint key is its
  `NameKey` with a `hint_` prefix, a rule's key is its type name (see below), an enum's key is its
  type plus member.

### What the test suite asserts, and what it does not

**Four ways a string can be wrong all fail the build now**, so none of them reaches a player through
a screen nobody happened to open:

| Failure | Test |
|---|---|
| Text authored in `.uxml` with no binding | `LocalizationCoverageTests.EveryUxmlTextAttribute_IsBoundToTheTable` |
| A key literal in code that breaks the grammar | `LocalizationCoverageTests.EveryKeyLiteralInCode_MatchesTheGrammar` |
| A key declared in code with no entry | `LocalizationTableTests.EveryKeyDeclaredInCode_HasAnEntry` |
| A hint key that is malformed, missing, or used as both kinds | `LocalizationTableTests.EveryHintKeyInMarkup_IsValidAndOfOneKind` |

All four live in `Assets/Code/Services/Shared/Tests` and run in the ordinary EditMode sweep. The
second pair CALLS the Editor tools rather than rescanning - the rules about which literals count as
keys, which paths are skipped and which keys are DERIVED at runtime belong to those tools, and a
second copy in a test would drift from the one the author actually runs.

**Two checks stay reports on purpose**: `Audit Orphan Entries` (an entry can legitimately be used
from somewhere no scanner looks) and `Audit Terms` (a wording call, not a defect). A red build on
either would teach people to switch it off.

Two markers let markup opt a specific element out, and both are read as plain class-list entries,
never matched by USS - the same shape `safe-area-bleed` has:

- **`runtime-text`** - a Label whose text the VIEW fills. It keeps its design-time dummy text for UI
  Builder without being read as text somebody forgot to bind (see §11).
- **`runtime-key`** - a hint button whose key is chosen PER SELECTION (the generators panel's `?`
  reads whichever generator is picked). An authored key there would be a lie.

### The tools that keep this honest

All under `Tools/Localization/`, all writing their report to `Logs/Localization/` (gitignored) and
one line to the console - these reports run to hundreds of lines, which the Unity console truncates.

| Menu item | What it answers | Also a test |
|---|---|---|
| `Audit Keys` | Which keys declared in C# have no entry, and which break the grammar. | yes |
| `Validate Hint Keys` | The `key=` attributes on hint buttons. | yes |
| `Audit Orphan Entries` | Which entries nothing in code or markup references. Deletes nothing. | no, by choice |
| `Audit Terms` | Which entries still spell a term the retired way (§10). | no, by choice |
| `Harvest UXML - Report` | Every unbound `text`/`label`/`title`/`tooltip`/`placeholder-text`, with a proposed key, as a TSV. | — |
| `Harvest UXML - Apply Report` | Reads that TSV back, creates the entries, writes the bindings. | — |
| `Create Missing Entries` | Creates an entry for every code-declared key that has none. | — |
| `Rebuild Glossary` | Regenerates the term entries and the in-game glossary from `Terms.tsv` (§10). | — |

The two that are also tests keep their menu item: a report naming every offending file and line is
what you work through, while the test is what stops the defect from being merged. Both call the same
method (`LocalizationKeyAudit.CollectDeclaredKeys`, `HintKeyValidator.CollectProblems`).

The harvest is deliberately two steps: a proposed key is a guess, and a bad key outlives a bad
translation. Edit the key column or delete a row before applying.

`Create Missing Entries` DERIVES the English from the key ("op_level_object_name" -> "Object Name"),
which is honest for a name and wrong for a sentence. Sentences are read from an optional
`Logs/Localization/seed-overrides.tsv` (`<key>	<text>`) instead of being compiled into the tool, and
an authored text OVERWRITES a previously derived one - what it replaces is the tool's own guess. A
translation is never overwritten by either. Hints are never derived at all: a hint whose body is its
own title is worse than one that is honestly missing, so they are seeded only once written.

**After any harvest run, verify three things**, because each has already been wrong while a spot
check looked fine: every `.uxml` still parses as XML, no file lost a line, and no file's BOM changed.
`Docs/Issues/LOCALIZATION_HISTORY.md` records the four defects that check caught.

### A generator's `?` is a WINDOW, a form section's is a TOOLTIP

Both keys are derived the same way - `"hint_" + NameKey` - but what has to EXIST differs: a window
needs the `_header`/`_body` pair, a tooltip needs the bare key. Seeding the bare key for a generator
creates an entry nothing ever resolves, which is exactly what happened once; `Audit Keys` knows the
split now.

Renaming a generator's `NameKey` orphans its hint entries, since theirs are derived from it. RENAME
those entries rather than recreating them - the id survives, and with it every translation.

### A rule's key is its TYPE NAME

`RuleCoverageTests.TestEveryRuleNameKeyMatchesTypeName` (SDK) pins `RuleNameKey` to the type name
minus `Rule`/`Attribute`, in snake_case. So a rule key cannot be renamed on its own - the TYPE is
what moves. `RuleMinAttribute`/`RuleMaxAttribute`/`RuleFiniteAttribute` became
`RuleMinValueAttribute`/`RuleMaxValueAttribute`/`RuleFiniteNumberAttribute` for that reason, which is
also what got their keys to three segments.

## 9a. What is deliberately NOT translated

Decided with the author and recorded here so an audit does not re-open each one. Every site carries
the same reason as a comment; `Docs/Issues/LOCALIZATION_HISTORY.md` §15 has the long form.

- **DSP parameters and audio effect titles** (`Dry Mix`, `Cutoff Freq`, `FFT Size`, `Chorus`,
  `Param EQ`) - the names every mixer and tutorial uses. What those groups say in SENTENCES (the
  enabled toggle, the mix level) is translated.
- **The twelve post-processing lane names** (`Chromatic Aberration`, `Lift Gamma Gain`, …) - they
  match URP and Afterbeat. The four GROUP headers above them are prose and are translated.
- **Key and button names** in the control masks - the label printed on the hardware.
- **Diagnostics**: `StatsOverlayView`, `ErrorReportService`'s report body, the Afterbeat conversion
  report, the Raw tab, `RuleIssueFormatter`'s `(null)`/`Count = n`, `LaunchArgsParser`.
- **Default content names** (`New Shape`, `New Theme`, `New Effect`) - they are saved INTO the level,
  so they are content the author then edits rather than UI text.
- **Glyphs, units, ids and type names** - `BPM`, `ms`, `MB`, `◀`, `Object 42`, `Texture 7`.

**`Rect` reads «Пустой» in Russian**, which is not a translation of the word and is the point: the
type is what an author reaches for as an empty group node. The English stays `Rect` - `Terms.tsv`,
the key grammar and the SDK all spell it that way, and the `rect` row in `Terms.tsv` is what carries
the pairing into the glossary. It applies to every string that names the TYPE - the content filter,
the toolbar command, the context menu, the operation label and the object inspector's hint - and to
none that names a RECTANGLE: a marquee, an effect's spawn volume, the grid generator's area and an
object's own bounding rect all stay «прямоугольник», because they are the shape, not the type.

**A dropdown over an enum NEVER reads its value back as text.** `LocalizedEnumDropdown<T>` (or, where
the offered values are dynamic, a parallel `List<T>` read by index) is the only shape allowed;
`Enum.Parse(dropdown.value)` throws the moment a row is translated, and only in the language nobody
develops in. `BaseControlsPanelView`'s own `FillEnumChoices`/`ParseEnum` pair was deleted rather than
left unused for exactly that reason.

## 10. Terms are data, and `Terms.tsv` is the one place

`Assets/Code/Services/Editor/Localization/Terms.tsv` holds one row per term the project uses: its
English, its Russian, a line of what it means, and the spellings it must no longer be written as.
Two menu items read it and nothing else does:

- **`Tools/Localization/Rebuild Glossary`** writes every row into a `term_glossary_<id>` entry and
  regenerates the `hint_editor_glossary` window's `_header`/`_body` pair from them, in both
  languages. The Guidelines tab lists that window by existing (§8), so the glossary a player reads
  is generated, never hand-edited, and cannot drift from the terms.
- **`Tools/Localization/Audit Terms`** reports every entry in the table still carrying a retired
  spelling, in either language.

**The audit reports and never rewrites.** A term inside a sentence declines, and Russian declines it
by case — «сегмент ритма», «сегмента ритма», «сегменту ритма». A machine substituting the nominative
into all three would produce text no translator wrote. Fixing a term is therefore one edit in the
file plus one report to work through.

**A `wrong` entry is a STEM matched at a WORD START, tail open**, so one row catches every case form
(«отбивк» → отбивка / отбивку / отбивкой). Matching at a word start rather than as a bare substring
is what makes the report readable: «бит» sits inside «орбитальная», «убить», «битые» and «побиты»,
and the first run reported four unrelated sentences for every real one. The stem must still be long
enough that no other word begins with it — a bare «бит» is not, so `beat`'s retired spellings are
listed as the phrases they appeared in («сегмент бита», «сетка бита»).

## 11. `runtime-text`: markup that says its text is filled at runtime

A row template keeps design-time dummy text — `<ui:Label text="Label" name="name">` in
`LevelResourceItem.uxml`, `Track_10`, `id=12`. Binding it is a defect rather than an oversight: the
binding repaints the dummy over whatever the view put there, which is exactly what made every level
resource read «Подпись» with the real name visible for one frame.

Such an element carries `class="runtime-text"`. Both the harvester and
`LocalizationCoverageTests.EveryUxmlTextAttribute_IsBoundToTheTable` skip it, so it keeps its dummy
text for UI Builder without being read as text somebody forgot to bind. It is never matched by USS —
a plain class-list entry, the same shape `safe-area-bleed` has.

## 12. `placeholder-text` is its own attribute, and binding it as `text` corrupts data

A `TextField`'s `text` property is its **VALUE**. `placeholder-text` binds as `placeholderText`.
Getting the two confused is not theoretical: the harvester matched the attribute name with `\b`, a
word boundary fires between a hyphen and the word after it, so `\btext` matched inside
`placeholder-text` — and twenty-seven fields had the level's own name, description and urls
overwritten with "Enter name..." on every language change. The lookahead is `(?<![\w-])` now, in the
harvester and in the coverage test alike.

## 13. `Csv.ImportInto` does not set `IsSmart`

The export omits the Id column unless you name it (§7); the import has the matching trap on the
other side. An entry created by a CSV import carries `IsSmart = false`, so its `{0}` reaches the
screen as literal braces. Anything that round-trips the table through CSV must re-apply it — one
pass over every entry whose value contains `{` and `}`.

## 14. A CSV import undoes every table edit made after the export it was built from

`Csv.ImportInto(..., removeMissingEntries: true)` makes the file authoritative, key for key. So a
rename done in the Editor AFTER the last export is silently reverted by the next import: the file
still carries the old key, the importer sees the id under a different name, and renames it back.
Five hint keys made that round trip before `Audit Keys` reported them missing.

The rule that avoids it: **export immediately after any table edit, before touching the CSV again.**
Export → edit the CSV → import → export is safe; edit the table → edit an older CSV → import is not.
