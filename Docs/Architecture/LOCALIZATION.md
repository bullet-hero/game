# Localization: the UI strings

Split out of `Assets/Addressables/AGENTS.md`, which keeps the summary and links here.

Everything about **UI strings**: where they live, how they are changed, and what the tooling and the
tests assert. The section numbers are the ones the old folder file used, and markup comments cite
them ("section 11"). Moving strings between the two copies is the `localization-sync` skill; why the
system is built this way, and what it replaced, is `Docs/Issues/LOCALIZATION_HISTORY.md`.

## Source files

```
Edited text   - DocsPublic/game/<code>.yaml   (public, MIT, one file per locale: en, ru, zh, zh-Hant, ja, ko, es, fr, pt, de)
Sync          - Tools/Localization/Import Strings / Export Strings   (Services.Editor's StringsSync)
Runtime       - Assets/Addressables/Strings/Strings*.asset           (the table, and the ids)
```

The game repository is private and the docs repository is public, so the text a translator needs is
public while the ids UXML binds by stay here. There is no spreadsheet, CSV or credential any more -
see `Docs/Issues/LOCALIZATION_HISTORY.md` §10 for why the Google Sheet was retired.

## 1. There are TWO localization systems. Do not confuse them.

| | **UI chrome** | **Level content** |
|---|---|---|
| What | Menus, settings, the editor, hints | A level's name, description, Text objects |
| Tech | Unity Localization (`com.unity.localization`) | Custom: `IString`/`StringLocalized` in the SDK |
| Keys | Yes - one `Strings` table | **No keys at all** - the author writes text per language inline |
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
    Strings Shared Data.asset     the KEY LIST - key <-> numeric id
    Strings_en.asset              English values, by id
    Strings_ru.asset              Russian values, by id
    Strings_zh.asset              Chinese (Simplified) values, by id
    Strings_zh-Hant.asset         Chinese (Traditional) values, by id
    Strings_ja.asset              Japanese values, by id
    Strings_ko.asset              Korean values, by id
    Strings_es.asset              Spanish values, by id
    Strings_fr.asset              French values, by id
    Strings_pt.asset              Portuguese (Brazil) values, by id
    Strings_de.asset              German values, by id
Assets/Addressables/Localization/
    Localization Settings.asset   project locale, available locales
    English (en).asset / Russian (ru).asset / Chinese (zh).asset /
    Chinese Traditional (zh-Hant).asset / Japanese (ja).asset / Korean (ko).asset /
    Spanish (es).asset
    French (fr).asset
    Portuguese (pt).asset
    German (de).asset
```

Table collection GUID: `e8e08775e57045841a1ff26de2b75100`. **en**, **ru**, **zh**, **zh-Hant**, **ja**, **ko**, **es**, **fr**, **pt** and **de** ship.

**A partially translated locale reads English, not an error.** The string database has `UseFallback`
on, and a locale that is still being translated carries `FallbackLocale` metadata pointing at
`English (en)` - `zh`, `zh-Hant`, `ja`, `ko`, `es`, `fr`, `pt` and `de` do. Without it an untranslated key shows Unity's
`No translation found for '…'` (see §7). `ru` is complete and carries no fallback, so a key missing
there still shows the message rather than hiding behind English.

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

- **Renaming a key breaks nothing** - as long as the entry keeps its id.
- **Grepping the UXML for a key name finds nothing.** The readable key exists only in
  `Strings Shared Data.asset`. To find who uses a key, look its id up first.

The `text=`/`label=` attribute is a design-time fallback for UI Builder; the binding overwrites it
at runtime.

**There is one text that is deliberately NOT in this table**, and knowing about it prevents a long
search: a `BuildSpec`'s own `Texts` (`Services.Shared`'s `Build/`, one asset per platform-channel
pair). The string table is Addressable and ships WHOLE no matter who references it, so a key that
must not exist in another build cannot live here at all. `LocalizationTextService` consults
`BuildSpecService` first and the table second. The cost is paid where it is stated: that text does
not go through the public YAML or a translator. See `Docs/Architecture/BUILD_SPECIFICATIONS.md`.

## 3. The key grammar is a rule, not a habit

```
<scope>_<domain>[_<sub-domain>…]_<key>
```

At least **three** segments, a **single** `_` between them, `kebab-case` inside one, lowercase only.
Scopes in use: `root`, `menu`, `game`, `settings`, `editor`, `level`, `editor-settings`, `hint`,
`sandbox`, `cmd`, `op`, `enum`, `field`, `gen`, `mod`, `rule`, `graph`.

```
root_common_game-name
menu_quit-window_title
settings_graphics_postprocessing_render-bloom
hint_editor_timeline-level_header
```

Enforced by `BH.Shared.Utils.LocalizationKeyFormat` (`Assets/Code/Shared/Utils/`, covered by
`Shared.Tests/LocalizationKeyFormatTests`). The whole table was migrated off `menu__quit-window__title`
(double underscores) - if that shape reappears, something bypassed the grammar.

`LocalizationKeyFormat` sits in `Shared` rather than beside either caller because it has two on
opposite sides of the project: the runtime hint service resolving a key, and the Editor tool
validating one. Before it existed the table carried `menu__quit-window__title`, an entry with an
EMPTY key and a duplicated key, and nothing in the project could have caught any of the three.

## 4. Two copies exist. Know which one you are editing.

```
DocsPublic/game/<code>.yaml  --- Import Strings --->  Unity table assets
        (edited, public)      <--- Export Strings ---   (what the game reads)
```

- **The YAML is where text is EDITED** - by the developers and by translators who never open Unity,
  through a pull request to the public docs repository. It is authoritative for VALUES.
- **The table assets are what the game reads**, and they alone carry the numeric ids every UXML
  binding names (§2). Ids never leave the table; the YAML is keyed by name only.
- **Both directions are menu items under `Tools/Localization/`** (`Services.Editor`'s
  `StringsSync`), each logging one line: `files, keys, added, changed, unchanged`.

| Menu item | What it does |
|---|---|
| `Export Strings (table → YAML)` | Writes every shared-data key with each locale's value (empty when missing) to `DocsPublic/game/<code>.yaml`. |
| `Import Strings (YAML → table)` | Adds and rewrites entries from every YAML file. A key the table has and no file carries is LISTED and KEPT. |
| `Remove Keys Missing From YAML` | The only path that deletes: removal from the shared data and every locale, no confirmation (the YAML already is the decision), then a log line naming the first 20 keys. |

- **Import never deletes**, because a key only in the table is the ordinary result of a tool having
  just created it (`Create Missing Entries`, the UXML harvest) - the next Export carries it out.
- **A YAML file whose code has no table refuses the whole import** ("add the locale first"), and so
  does any malformed line: a partial import is worse than none.
- **`Services.Shared.Tests`' `StringsYamlParityTests` fails when the two disagree**, per locale, and
  says which direction to run. A missing `DocsPublic/` is a failure, not an ignore.

## 5. The file format is a strict subset of YAML

`StringsYaml` writes and reads exactly three line shapes - a top-level `#` comment, `key: "…"`, and
`key: |-` followed by lines indented two spaces - and refuses anything else with the file name and
line number. The writer and reader are exact inverses, so Export after Import moves no bytes.

- UTF-8 **without** BOM, `\n` endings, keys in ordinal order. A read tolerates a BOM and `\r\n`,
  since the writer never emits either.
- A single-line value is double-quoted; only `\\`, `\"`, `\n`, `\t`, `\r` are escaped.
- A multi-line value becomes a `|-` block only when YAML would read it back identically - no `\r`,
  no tab, no trailing space on any line, no leading space on the first, no final `\n`. Otherwise it
  stays quoted with `\n` escapes. PyYAML reads the exported files to the same values the table has.
- A key must pass `LocalizationKeyFormat`; the writer throws and the reader refuses otherwise.

The translator-facing rules (values only, keep every tag and placeholder, the allowed tag list) are
`DocsPublic/game/README.md`.

## 6. Workflows

**Change existing text, a tool added or renamed keys, rename a key** - the `localization-sync` skill
carries all three: edit `DocsPublic/game/<code>.yaml`, then `Import Strings` (covered by the standing
MCP exception, `Docs/AgentRules/mcp-usage.md`, so no author is needed); `Export Strings` straight after
any tool writes the table, so the YAML and the table never sit apart across a compile (the
domain-reload trap in §7); and rename the entry IN THE TABLE (the shared data's key, id unchanged),
then `Export` - renaming it in the YAML instead makes Import add a NEW entry with a new id, leaving
the old one - with every UXML binding - behind as an orphan.

**Diagnose a string that will not resolve.** `LocalizationTextService` distinguishes the two causes in its
warning: "No localization entry for X" means that key is genuinely absent, while "the string table
did not load" means NO key resolves and that key is only the symptom. Either way the check is one
`execute_code` call, and it works in EDIT MODE - the table loads there fine:

```csharp
UnityEngine.Localization.Tables.TableReference t = new System.Guid("e8e08775e57045841a1ff26de2b75100");
var r = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase.GetTableEntry(t, "some_key");
return r.Entry == null ? "NULL" : r.Entry.GetLocalizedString();
```

**Add a key.** Validate it against the grammar first. Add it to every YAML file and `Import` - the
table mints the id. If it is bound from UXML, the binding needs that id afterwards: read it out of
`Strings Shared Data.asset` and write `entry="Id(n)"` into the uxml.

**Remove a key.** Delete it from every YAML file, then `Remove Keys Missing From YAML`.

**Add a locale.** Add it in `Localization Settings.asset` and a table for it, then `Export` to
create its file - and add the language to the docs too (`DocsPublic/AGENTS.md`, "Translations").
Give it `FallbackLocale` metadata pointing at `English (en)` while it is not fully translated.
The table must exist BEFORE its YAML file: Import refuses every file whose code has no table.

## 7. Traps - every one of these has already happened here

- **`GetLocalizedString` NEVER returns null for a missing key.** `LocalizedStringDatabase`
  substitutes its `NoTranslationFoundMessage`, so an `IsNullOrEmpty` check ships
  `No translation found for '…'` to the player as if it were real text. The only honest test is
  `LocalizationSettings.StringDatabase.GetTableEntry(table, key).Entry == null`. `GetTableEntry` is
  synchronous and returns a `TableEntryResult`, **not** an `AsyncOperationHandle` - which is what
  lets `Services.Root` call it without referencing `Unity.ResourceManager`, a reference it
  deliberately does not have.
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
  Unity displays as `New Entry`. Delete the entry, do not blank it - an entry with an empty key is
  also skipped by Export, so it silently leaves the YAML.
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
  `m_Key: <key>`, or the locale file for `m_Id: <id>`. The YAML is the easier place to grep a key.
- **The UXML harvest carries XML ENTITIES into the table verbatim.** `text="Save &amp; Close"` is
  correct XML and decodes to `Save & Close` when Unity reads the attribute - but the harvester reads
  the raw attribute TEXT, so the entry became the literal `Save &amp; Close`, and a binding writes
  the entry through unchanged. Sixteen entries shipped that way (`&amp;`, `&apos;`, `&quot;`); the
  key `settings_editor-settings_quot-level-quot-file-format` is the fossil, since the key was derived
  from `&quot;level&quot;`. All decoded. Anything harvested from markup has to be entity-decoded
  before it lands in the table.
- **Angle brackets in a value are eaten by rich text.** Every hint body is rich text,
  so `<TRACK>` or `<link to the original>` in a template reads to the parser as an unknown tag and
  vanishes on screen. Use square brackets for a placeholder - `[TRACK]`.

## 8. The hint system's slice of the table

Hints are the entries under the `hint_` scope. A `?` button in UXML carries
the **full** key:

```xml
<BH.Services.Shared.Elements.HintTooltipButton key="hint_editor_console"/>
<BH.Services.Shared.Elements.HintWindowButton  key="hint_editor_timeline-level"/>
```

- A **tooltip** hint is one entry: the key itself.
- A **window** hint is two: `<key>_header` and `<key>_body`.
- Hint text is **rich text** (`<b>`, `<i>`) and may contain real newlines; the YAML writes those as
  `|-` blocks (§5).
- `Services.Editor`'s `HintKeyValidator` (`Tools/Localization/Validate Hint Keys`) checks every
  authored key and catches a key used as both kinds.

The design of the surfaces themselves is in `Docs/Architecture/HINTS_AND_TOOLTIPS.md`, "Hints".

### A `tooltip=` is drawn by this project, not by UI Toolkit

`VisualElement.tooltip` has no surface in a player build - the painting lives in `UnityEditor` and
never ships - so `Services.Root`'s `TooltipRouter` draws it instead, and a `tooltip` attribute is a
localization key's home exactly like `text` is. Bind it, harvest it and translate it the same way.
Two things follow for the text itself: **a shortcut never goes in the string** (the router appends
the live binding through `TooltipShortcutRegistry`, which is why four entries lost their `(Ctrl+D)`),
and the line stays one sentence - anything needing a paragraph is a `?` hint.

### A hint links to another hint or to the site

The game carries no guide of its own: what goes deeper than the panel in front of the reader lives
on the public docs site (`DocsPublic/<lang>/docs/2_editor`, https://bullethero.vertoker.net/). A window
hint is the in-place core and ends in one `More:` / `Подробнее:` line linking the page by full
`https://bullethero.vertoker.net/<lang>/...` URL, the language matching the value's own locale.
`Services.Shared.Tests`' `HintSiteLinksTests` maps every such link back to a DocsPublic
file and fails on a renamed or removed page.

- **How every string in the table is written is `Assets/Addressables/TEXT-STYLE.md`** - the voice,
  the five labelled-paragraph kinds, the eight colours, how a technical name and a link are marked,
  and the measured list of what UI Toolkit's rich text actually supports. Read it before writing a
  hint or a tooltip.
  **`Services.Shared.Tests`' `LocalizationStyleTests` is its lock**: punctuation, balanced rich-text
  tags and links that resolve to a real window. The two exemptions it carries (`MixedValueUI.Dash`'s
  two label entries, and the permission template) are the only ones there are.

## 9. Strings that are built in C#

UXML binds by numeric entry id, and a string CHOSEN AT RUNTIME cannot be one: which generator is
selected, which rule fired, which operation is being undone. Those resolve through
`Services.Root`'s **`LocalizationTextService`** (implementing `Shared`'s `ILocalizedText`),
which is now the single owner of the table GUID and of the honest-miss check.

- **Ask for `ILocalizedText`, never for the class.** `UnityEngine.Localization` is referenced by
  `Core` and `Services.Root` ALONE, and no screen assembly should get that reference. The interface
  lives in `Shared` (`BH.Shared.Localization`) for exactly that reason.
- **Text placed from C# follows the language through `LocalizedBinder`** (`BindText`, `BindLabel`,
  `BindTooltip`, and a general `Bind` taking a setter). It holds elements weakly and re-resolves on
  `ILocalizedText.LanguageChanged`, which `SettingsApplier.UpdateLanguage` pushes AFTER
  `ApplyUnityLocale` - a listener woken earlier would read the table on the previous locale.
- **Enum dropdowns go through `LocalizedEnumDropdown<T>`**, whose value is read back by INDEX. There
  were 22 call sites doing `Enum.Parse(typeof(X), dropdown.value)`, and every one of them threw once
  the choices were translated. Keys are derived: `EnumKeys.Key` gives `enum_<type>_<value>` in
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

**One check stays a report on purpose**: `Audit Orphan Entries` (an entry can legitimately be used
from somewhere no scanner looks). A red build on it would teach people to switch it off.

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
| `Harvest UXML - Report` | Every unbound `text`/`label`/`title`/`tooltip`/`placeholder-text`, with a proposed key, as a TSV. | - |
| `Harvest UXML - Apply Report` | Reads that TSV back, creates the entries, writes the bindings. | - |
| `Create Missing Entries` | Creates an entry for every code-declared key that has none. | - |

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
  match URP's own names. The four GROUP headers above them are prose and are translated.
- **Key and button names** in the control masks - the label printed on the hardware.
- **Diagnostics**: `StatsOverlayView`, `ErrorReportService`'s report body, the conversion report
  (`InteropTextService`), the Raw tab, `RuleIssueFormatter`'s `(null)`/`Count = n`, `LaunchArgsParser`.
- **Default content names** (`New Shape`, `New Theme`, `New Effect`) - they are saved INTO the level,
  so they are content the author then edits rather than UI text.
- **Glyphs, units, ids and type names** - `BPM`, `ms`, `MB`, `◀`, `Object 42`, `Texture 7`.

**`Rect` reads «Пустой» in Russian**, which is not a translation of the word and is the point: the
type is what an author reaches for as an empty group node. The English stays `Rect` - the public
glossary, the key grammar and the SDK all spell it that way, and the glossary's `Rect` entry is what
carries the pairing. It applies to every string that names the TYPE - the content filter,
the toolbar command, the context menu, the operation label and the object inspector's hint - and to
none that names a RECTANGLE: a marquee, an effect's spawn volume, the grid generator's area and an
object's own bounding rect all stay «прямоугольник», because they are the shape, not the type.

**A dropdown over an enum NEVER reads its value back as text.** `LocalizedEnumDropdown<T>` (or, where
the offered values are dynamic, a parallel `List<T>` read by index) is the only shape allowed;
`Enum.Parse(dropdown.value)` throws the moment a row is translated, and only in the language nobody
develops in. `BaseControlsPanelView`'s own `FillEnumChoices`/`ParseEnum` pair was deleted rather than
left unused for exactly that reason.

## 9b. Chinese (`zh`)

`zh.yaml` is fully translated (every key, machine-drafted by batch, independently reviewed
and back-translated; a native review is still owed - `Docs/Plans/CHINESE_TRANSLATION_PLAN_COMPLETED.md`,
step G). Four things are specific to it:

- **Its term base is `DocsPublic/game/zh-glossary.md`**, a markdown table rather than YAML because
  `StringsSync` and the parity tests read every `*.yaml` in that folder as a locale.
  `Services.Shared.Tests`' `LocalizationGlossaryTests` enforces its `strict` rows; the `Exempt` list
  there names each key whose English uses a strict word in another sense ("frame" the verb, "level"
  the loudness), with the reason beside it.
- **`TEXT-STYLE.md` section 8** maps the punctuation rules onto full-width marks, and
  `LocalizationStyleTests` enforces them for any `zh*` locale - including **no Smart Format plural**:
  the plural rule for `zh` is `Singular`, which always picks the FIRST form.
- **The batch tooling is `Helpers/Localization/`** (`batches.py zh` split / merge / sheet, the
  reviewer prompt). `merge` writes exactly what Export writes, so Import is the strict check after it.
- **Site links use `/zh/`**: `DocsPublic/zh/` exists, so `HintSiteLinksTests` requires `/zh/` on
  every `zh` link. A locale with no site folder falls back to `/en/`.

**Traditional Chinese (`zh-Hant`) is GENERATED from `zh`, never translated or edited**:
`Helpers/Localization/zh_hant.py` (OpenCC `s2twp`, Taiwan vocabulary) rewrites `zh-Hant.yaml`, the
site's `zh-Hant/` pages and its `frontend/zh-Hant.yaml` whole, links `/zh/` -> `/zh-Hant/`
included. So a fix goes into `zh`, then the script, then `Import Strings`. The glossary test reads
`zh` alone; the style test covers both. A device reading `zh-TW`/`zh-HK` reports
`SystemLanguage.ChineseTraditional`, i.e. `zh-Hant`; `HanScript` (`Shared/Localization/`) is the one
answer to "which script" - the font fallback, UniText and `SiteLinks` all ask it.

## 9c. Japanese (`ja`)

`ja.yaml` is fully translated (every key, machine-drafted by batch against `en` with `ru` as the
second source; a native review is still owed - `Docs/Plans/JAPANESE_LOCALIZATION_PLAN_COMPLETED.md`). It is
translated, not generated, and follows the same four mechanisms as `zh`:

- **Its term base is `DocsPublic/game/ja-glossary.md`.** `LocalizationGlossaryTests` runs once per
  `<code>-glossary.md` it is given a case for, with ONE shared `Exempt` list - the reasons there are
  in the English, so they hold for every locale.
- **`TEXT-STYLE.md` section 9** maps the punctuation rules onto Japanese, and `LocalizationStyleTests`
  enforces them for `zh*` and `ja*` alike (`IsCjk`): no line-end `。`, no `；`, no Smart Format plural -
  the plural rule for `ja` is `Singular` too.
- **The batch tooling is `batches.py ja`**, the same reader and writer.
- **Site links use `/ja/`** once `DocsPublic/ja/` exists, which it does.

**A UI label quoted inside a hint sits in `「」` OUTSIDE its formatting**: `「<b>適用</b>」`, never
`<b>「適用」</b>`. One shape, so a search for a label finds every hint that quotes it.

`HanScript.Tag` answers `ja` for a Japanese reader: the panel moves `Noto Sans JP` to the front of
its fallbacks and UniText's language becomes `ja` (`Docs/Architecture/CJK_FONTS.md`).

## 9d. Korean (`ko`)

`ko.yaml` is fully translated the same way as `ja` (machine-drafted by batch against `en` with `ru` as
the second source; a native review is still owed - `Docs/Plans/KOREAN_LOCALIZATION_PLAN_COMPLETED.md`), with
the same four mechanisms:

- **Its term base is `DocsPublic/game/ko-glossary.md`**, one more `LocalizationGlossaryTests` case
  sharing the one `Exempt` list.
- **`TEXT-STYLE.md` section 10.** Korean keeps the ASCII punctuation and the word spaces, so the
  `en` rules apply as written; `LocalizationStyleTests` counts `ko*` among `IsCjk` for the one rule it
  needs - no Smart Format plural, the plural rule for `ko` being `Singular` too.
- **The particle rule is Korean-only and no test enforces it**: a particle after a `{placeholder}` is
  written in its paired form (`을(를)`) or the sentence is rephrased - the particle depends on a final
  consonant the string cannot know. After a fixed Latin name it follows the name's Korean reading.
- **The batch tooling is `batches.py ko`**; **site links use `/ko/`**, `DocsPublic/ko/` existing.

`HanScript.Tag` is null for `ko`: Hangul comes from `Noto Sans KR`, which shares no codepoint with
the Han faces, so neither text engine reorders anything for a Korean reader (`CJK_FONTS.md`).

## 9e. Spanish (`es`)

`es.yaml` is neutral Spanish, one file for Spain and Latin America, translated the same way as `ko`
(machine-drafted by batch against `en` with `ru` as the second source; a native review is still owed -
`Docs/Plans/SPANISH_LOCALIZATION_PLAN_COMPLETED.md`), with the same four mechanisms:

- **Its term base is `DocsPublic/game/es-glossary.md`**, one more `LocalizationGlossaryTests` case.
  The test matches a translation by substring, so a strict cell is the part every inflected form
  shares: `clave` for `fotograma clave`, `de tiempo` for `línea de tiempo`, `ajust` for Snap.
- **`TEXT-STYLE.md` section 11.** Spanish is not `IsCjk`, so every `en` rule applies as written - and
  three of them overrule Spanish typography: no guillemets, no dialogue dash, no closing full stop.
  `¿…?` and `¡…!` are required; no test checks them.
- **Plurals keep the `en` shape**: Smart Format's rule for `es` is `en`'s `DualOneOther`.
- **The batch tooling is `batches.py es`**; **site links use `/es/`**, `DocsPublic/es/` existing.

No font work: every Latin face the game ships already holds the Spanish letters and `¿ ¡`.

## 9f. Portuguese (`pt`)

`pt.yaml` is Brazilian Portuguese under a code with no region - `SystemLanguage.Portuguese` maps to
`pt`, and the site folder is `/pt/`. It is translated the same way as `es` (machine-drafted by batch
against `en` with `ru` as the second source, then reviewed; a native review is still owed -
`Docs/Plans/PORTUGUESE_LOCALIZATION_PLAN_COMPLETED.md`), with the same four mechanisms:

- **Its term base is `DocsPublic/game/pt-glossary.md`**, one more `LocalizationGlossaryTests` case.
  Strict cells are the shared part of every form: `nív` for `nível`/`níveis`, `chave` for
  `quadro-chave`, `do tempo` for `linha do tempo`, `encaix` for Snap.
- **`TEXT-STYLE.md` section 12.** Not `IsCjk`; the `en` rules overrule Portuguese typography (no
  travessão, no `«»`/`“”`, no closing full stop). Brazilian vocabulary only - nothing checks it but the
  review.
- **Plurals keep the `en` shape**: Smart Format's rule for `pt` is `DualOneOther`, and the explicit
  zero form keeps CLDR's "0 is singular" out of the text.
- **The batch tooling is `batches.py pt`**; **site links use `/pt/`**, `DocsPublic/pt/` existing.

No font work: every Latin face the game ships already holds `ã õ ç â ê ô à` and the rest.

## 9g. German (`de`)

`de.yaml` is standard German for Germany, `du` lowercase, translated the same way as `es` (machine-drafted
by batch against `en` with `ru` as the second source, then reviewed; a native review is still owed -
`Docs/Plans/GERMAN_LOCALIZATION_PLAN_COMPLETED.md`), with the same four mechanisms:

- **Its term base is `DocsPublic/game/de-glossary.md`**, one more `LocalizationGlossaryTests` case.
  The substring match suits German compounds (`Ebene` is inside `Objektebene`); Snap is `rast`, the
  part `einrasten` and `rastet ein` share.
- **`TEXT-STYLE.md` section 13.** Not `IsCjk`; the `en` rules overrule German typography (no `„“` or
  `»«`, no Gedankenstrich, no closing full stop). Nouns stay capitalised after a label's colon.
- **Plurals keep the `en` shape**: Smart Format's rule for `de` is `DualOneOther`.
- **The batch tooling is `batches.py de`**; **site links use `/de/`**, `DocsPublic/de/` existing.

No font work: every Latin face holds `ä ö ü ß`. The capital `ẞ` is missing from several and is not
used. Length is the risk: German runs about a third longer than `en`, and UI Toolkit does not hyphenate.

## 9h. French (`fr`)

`fr.yaml` is French as written in France, translated the same way as `es` (machine-drafted by batch
against `en` with `ru` as the second source, then reviewed; a native review is still owed -
`Docs/Plans/FRENCH_LOCALIZATION_PLAN_COMPLETED.md`). Three things differ from `es`:

- **A no-break space U+00A0 before `? ! :`** (and `%`), as French typography wants.
  `LocalizationStyleTests` refuses a PLAIN space there, since
  it lets the mark wrap onto a line of its own. The narrow U+202F is not used: no face the game ships
  has it; every one has U+00A0 and the French letters.
- **Plurals take two forms, never `en`'s three.** Smart Format's rule for `fr` is `DualFromZeroToTwo`:
  form 0 for n = 0 and 1, form 1 for the rest, whatever the count of forms - a third form is never
  shown, so `en`'s zero form has no slot. `LocalizationStyleTests` checks the count.
- **Its term base is `DocsPublic/game/fr-glossary.md`**, `TEXT-STYLE.md` section 14, `batches.py fr`,
  site links on `/fr/`.

## 10. Terms live in the public glossary

The one list of terms, for the game's UI and the site alike, is
`DocsPublic/<lang>/docs/2_editor/7_reference/1_glossary.md`. A new term is added there first, in
every language, and a string names a thing the way that page does - the Russian term is the page's
Russian term. There is no in-game copy and no tool that rewrites the table: a term inside a sentence
declines («сегмент ритма», «сегмента ритма»), so fixing one is an edit a person makes.

## 11. `runtime-text`: markup that says its text is filled at runtime

A row template keeps design-time dummy text - `<ui:Label text="Label" name="name">` in
`LevelResourceItem.uxml`, `Track_10`, `id=12`. Binding it is a defect rather than an oversight: the
binding repaints the dummy over whatever the view put there, which is exactly what made every level
resource read «Подпись» with the real name visible for one frame.

Such an element carries `class="runtime-text"`. Both the harvester and
`LocalizationCoverageTests.EveryUxmlTextAttribute_IsBoundToTheTable` skip it, so it keeps its dummy
text for UI Builder without being read as text somebody forgot to bind. It is never matched by USS -
a plain class-list entry, the same shape `safe-area-bleed` has.

## 12. `placeholder-text` is its own attribute, and binding it as `text` corrupts data

A `TextField`'s `text` property is its **VALUE**. `placeholder-text` binds as `placeholderText`.
Getting the two confused is not theoretical: the harvester matched the attribute name with `\b`, a
word boundary fires between a hyphen and the word after it, so `\btext` matched inside
`placeholder-text` - and twenty-seven fields had the level's own name, description and urls
overwritten with "Enter name..." on every language change. The lookahead is `(?<![\w-])` now, in the
harvester and in the coverage test alike.

## 13. `IsSmart` is opt-in per entry

Smart Format is off by default on every entry, so a `{0}` in a value reaches the screen as literal
braces unless the entry is marked. `LocalizationTable.SetValue`/`SetValueIfEmpty` set `IsSmart` for
any value carrying `{` and `}`, and Import goes through `SetValue` - so an entry written by the
project's tools is right. An entry written any other way (the Localization window, Unity's own CSV
importer, a raw `table.AddEntry`) is not, and needs the same pass.
