# Localization - making every visible string come from the table

> **Status:** built and shipped; recorded 2026-09-08. All three copies of the strings were in sync
> when this was written; `Docs/Architecture/LOCALIZATION.md` is the standing description, summarised in `Assets/Addressables/CLAUDE.md`.

Status: DONE, and all three copies agree. Every string the game shows resolves from the table, in
BOTH shipped locales - 1594 entries, 0 without English, 0 without Russian - and the table, the CSV
and the Google Sheet are in sync (`sheet_sync.py diff` ends in three `none` lines).

Read `Assets/Addressables/CLAUDE.md` first - it owns the key grammar, the three copies of the data,
the sync tool and the traps. This file records the DESIGN decisions that file does not: why there is
a root service at all, why its contract lives in `Services.Shared`, and which alternatives were
measured and dropped.

## 1. What the project looked like before this

Unity Localization was wired for UXML bindings and for hints, and nothing else. Measured over the
tree at the time the work started:

| Surface | Present | Localized |
|---|---|---|
| `text=` / `label=` / `title=` / `tooltip=` across 67 `.uxml` | 628 / 268 / 69 | **78 bindings** |
| UITK literals in C# (`new Label("…")`) | 54 | 0 |
| `.text = $"…"` (needs argument substitution) | 35 | 0 |
| `LevelEditorOperation.OperationNameKey` (undo history) | 108 | 0 entries in the table |
| `EditorCommandIds` (command palette) | 45 | 0 |
| `IGenerator.NameKey` + form sections | 30 | 0 |
| `BaseRuleAttribute.RuleNameKey` + `GraphRuleKeys` | ~32 | 0 |
| Table entries by scope | hint ~227, settings 47, menu 26, game 8, root 1 | - |

The interesting half of that table is the third column against the first: the SDK had already been
written key-first - a generator names itself `gen_bullet_wave`, a rule names itself `rule_in_range`,
an operation names itself `op_level_object_name` - and not one of those keys existed as an entry.
`GeneratorTextService` said so in its own header: *"Unity Localization isn't wired into this project
yet … switching to a real localization table later changes only the two methods here"*. So the work
is not "introduce localization"; it is to give those keys somewhere to resolve, and then to bring the
markup up to the same standard.

## 2. Why a root service

`HintService` was the project's only path from a key NAME to text in C#, and everything else bound by
numeric entry id in UXML. A string CHOSEN AT RUNTIME cannot be an id in markup - which generator is
selected, which rule fired, which operation is being undone - so every such string had no path at
all.

`LocalizationTextService` (`Services/Root/Services/`) is that path, and it takes over the three
things `HintService` had been doing on the side:

- **It owns the table reference**, once. The GUID used to be a `const` in `HintService` and a literal
  in every `.uxml`; a second consumer would have been a second copy.
- **It makes the honest miss check.** `GetLocalizedString` substitutes `NoTranslationFoundMessage`
  and never returns null, so only `GetTableEntry(...).Entry == null` reports a missing key. Every
  caller now gets that for free instead of re-deriving it.
- **It announces language changes** (`LanguageChanged`). Nothing else could: the language is owned by
  `Core`'s `LocalizationService` and mirrored into Unity Localization by `SettingsApplier`, so the
  moment both halves agree is the END of `SettingsApplier.UpdateLanguage`, not the moment
  `SelectedLocale` moved. Listening to Unity's own `SelectedLocaleChanged` would fire while level
  text was still on the previous language.

`HintService` now sits on top of it and knows only about hint KEYS - the two suffixes and the
Guidelines index, which it still derives from the table itself rather than from a second list.

**It is the one path from a key NAME to localized text in C#**, and it lives in `Services.Root`
because that is the layer that already reaches `UnityEngine.Localization` (`SettingsApplier` mirrors
the language into it), it outlives every screen swap, and all three screen assemblies reference the
interface it implements. UXML binds by numeric entry id and needs nothing from it; everything a
screen builds in CODE does - a generator's `NameKey`, an operation's `OperationNameKey`, a rule's
message, an enum dropdown's choices. `HintService` is one caller among many. It consults
`BuildSpecService` first and the string table second, which is how a build answers a key no other
build may contain (`Docs/Architecture/BUILD_SPECIFICATIONS.md`).

## 3. Why the contract lives in `Services.Shared`

An assembly fact decided this: `UnityEngine.Localization` is referenced by `Core` and `Services.Root`
ALONE (asmdef GUID `eec0964c48f6f4e40bc3ec2257ccf8c5`). No screen assembly sees it, and giving
`Services.GameEditor`, `.Menu` and `.Game` that reference just to read a string would spread the
package across every layer that draws text - the same mistake the project already avoids for
serialization and for input.

So `ILocalizedText` lives in `Services.Shared/Localization/`, the implementation in `Services.Root`,
and the root scope registers it `AsSelf().AsImplementedInterfaces()`. Screens resolve the interface;
only the root scope ever names the class (`SettingsApplier`, to push the change notification).

## 4. Alternatives that were rejected

- **A `LocalizedString` per element, with its `StringChanged` event.** This is the package's own
  answer and it is what the UXML bindings use. In code it means one object and one subscription per
  label - the editor screens build them in the hundreds - and, worse, it inherits the
  cannot-report-a-miss problem: a missing key paints `No translation found for '…'` into the label
  instead of failing. `LocalizedBinder` is one subscription for the whole application, holds its
  elements weakly, and resolves through the honest check.
- **A static facade (`Loc.Get(key)`).** Cheaper at every call site and wrong for this project: the
  convention is that services are registered in a scope and injected, and a static would have no
  honest lifetime for the language subscription. The cost is smaller than it looks - only the ~36
  files that build strings in code need the dependency at all; markup needs none.
- **Key NAMES in the UXML bindings instead of `entry="Id(n)"`.** Tempting, because it would make the
  markup greppable and let a tool write bindings without Unity minting anything. It gives up the one
  property the current scheme has: a key can be renamed and every binding survives. Renaming happens
  (the whole table was migrated off `menu__quit-window__title` once already), so the ids stay.
- **Resolving `UserLogger` text at log time.** Simpler, and it freezes each line in the language it
  was written in - a console that is half Russian after a language change reads as a bug. The entry
  keeps its key and arguments and the console resolves on render instead.

## 5. What is implemented (wave 0)

- `Assets/Code/Services/Shared/Localization/ILocalizedText.cs` - the contract.
- `Assets/Code/Services/Root/Services/LocalizationTextService.cs` - the implementation, the table
  reference, warn-once diagnostics, `LanguageChanged`.
- `Assets/Code/Services/Shared/Localization/LocalizedBinder.cs` - keeps C#-built text following the
  language; weak references, pruned on apply.
- `Assets/Code/Services/Shared/Localization/EnumKeys.cs` - `enum_<type>_<value>` in kebab-case,
  derived rather than authored, so a new enum member appears in the UI by existing.
- `Assets/Code/Services/Shared/Localization/LocalizedEnumDropdown.cs` - localized dropdown choices
  whose value is read back BY INDEX. This is not a convenience: 22 call sites do
  `Enum.Parse(typeof(X), dropdown.value)`, and every one of them throws once the choices are
  translated - in the language nobody develops in.
- `HintService` rewritten on top of the service; `SettingsApplier` pushes the change; `RootScope`
  registers both service and binder.
- `Services.Shared.Tests/LocalizedBinderTests.cs` - 9 tests, including the language-change
  regression for the dropdown.

## 5a. The UXML harvest, and the four ways it was wrong first

The harvest is worth recording in full, because every one of its defects looked like it worked.

- **Two attributes on one element are ONE block.** A Button with `text` and `tooltip` is two rows
  landing on the same offset, and writing them independently inserted two `<Bindings>` blocks and two
  closing tags. Eight files became invalid XML. Rows are now grouped by element before anything is
  written.
- **A `<Bindings>` block is a direct child, not necessarily the first one.** `SettingsScreen`'s tabs
  carry theirs AFTER a ScrollView holding thirty elements. Two cheaper tests both failed: "within
  four characters of the tag" missed every block in the project (these files indent sixteen deep, so
  all 78 existing bindings read as unbound), and "the first `<Bindings>` ahead" then matched a
  CHILD's block and called the parent bound. The children are now walked with a depth counter.
- **`File.ReadAllText` decodes the BOM away**, so asking the decoded string whether it starts with
  U+FEFF always answers no, and the first run silently stripped the mark from eight files that had
  one. The BOM is read from the bytes now.
- **UI Builder writes both `.../>` and `... />`.** Replacing "the last two characters" left `... >`
  behind; the replaced span now starts at the slash and walks back over spaces.

None of the four is visible in a spot check of one element - the pilot on `GameScreen.uxml` passed
cleanly while three of them were still live. What caught them was parsing all 67 files with an XML
parser and diffing every touched file against HEAD for lost lines and changed BOMs. That check is the
harvest's real acceptance test and belongs in any future run of it.

Result: **780 attributes bound across 45 files, 0 skipped, 0 malformed, 0 lost lines, 0 BOM changes**,
and the table grew from 309 entries to 1089.

## 5b. Where the key grammar and the SDK collided

`rule_min`, `rule_max` and `rule_finite` break the project's ">= 3 segments" grammar. Renaming the
KEYS alone failed a test nobody had reason to look at: `RuleCoverageTests
.TestEveryRuleNameKeyMatchesTypeName` pins `RuleNameKey` to the type's own name (`RuleMinAttribute` ->
`rule_min`), so the two rules are jointly unsatisfiable for any two-word rule name.

The TYPES were renamed instead - `RuleMinValueAttribute`, `RuleMaxValueAttribute`,
`RuleFiniteNumberAttribute` - which satisfies both rules and reads better at the call site
(`[RuleMinValue(0)]`). It is a breaking change to the SDK's public surface, taken deliberately: 48
usages, all mechanical, and the alternative was to weaken a grammar the whole table was migrated to.

Eight other two-segment keys had no such constraint and were simply renamed: `gen_geometry_*` (five
generators), `mod_span_stagger`, `op_level_group`, `graph_rule_none`.

## 6. What the migration actually did

| | Before | After |
|---|---|---|
| Table entries | 309 | **1594** |
| Entries with no Russian | 1308 | **0** |
| UXML attributes bound | 78 | **906** (828 harvested, Controls included) |
| Keys declared in code with no entry | 342 | **0** |
| Keys breaking the grammar | 14 | **0** |
| Generator hints written | 0 | 22 |

**Code paths migrated**: `GeneratorTextService` (names and section headers resolve, humanizing only
as the fallback), the undo/redo console lines (`editor_history_undo/redo`, Smart Format over the
operation's own localized name), 30 `UserLogger` messages (key + args, resolved at RENDER time so
the console follows a language change), 39 `field_common_*` captions across ~30 inspector views,
9 placeholder states, and the Settings language dropdown, which is now built from the locales the
project actually ships rather than from a hardcoded list of fourteen codes - twelve of which were a
language the player could pick and never see.

**Deliberately not localized**, each for a reason recorded above: technical identifiers
(`Json`/`Bson`, `x2/x4/x8`, `MSAA`/`FXAA`, BCP-47 codes, key and device names), the 497 shape names
(the words they are built from are the localizable part), generator FIELD labels, `BHLogger` and
exception text, the conversion report, `X`/`Y` on `Vector2Fields` (it lives in `GameEditor`,
which cannot see `Services.Shared` and should not start to), and the `Resolve<T>` fallback captions
in `FrameKeyView`/`FrameSpanView`, which only ever appear when a UXML element is missing.

## 7. The locks

`Services.Shared.Tests/LocalizationCoverageTests` fails on authored text in `.uxml` with no binding,
and on any key literal in this project's source that breaks the grammar. It reads FILES rather than
the table, which is why it needed no reference to anything.

The "every declared key has an entry" half stayed with `Tools/Localization/Audit Keys` for a while,
because opening the collection needs `UnityEditor.Localization`. It is a test now - see section 14.

It has already earned itself: the first run caught five identical `tooltip="Snapping"` buttons whose
bindings had all landed on the first of them, because the harvester matched by tag-and-text alone.
The row's LINE is now what disambiguates.

## 8. The three things that were left, and how they went

- **Russian.** All 1308 untranslated entries were translated by VALUE rather than by key - 959
  distinct English strings - so one word gets one translation wherever it appears. Technical
  identifiers (`TextureId=1`, `path`, `https://...`, axis letters) deliberately translate to
  themselves.
- **The Controls screen.** 48 attributes, harvested with everything else. Their keys were rewritten
  before applying: `root_controls-common-panel_controls-cursor-visible` says "controls" three times,
  `settings_controls-common_cursor-visible` says it once and matches how the table already reads.
- **Enum dropdown VALUES.** Eleven dropdowns across seven views now go through
  `LocalizedEnumDropdown<T>`, so their selection is read back BY INDEX and their choices are
  localized (51 `enum_*` entries). What still parses text is out of reach or deliberate: the seven
  `GameEditor/Composites/Values` type pickers (that assembly cannot see `Services.Shared`), Raw's
  own codec (the escape hatch validates nothing on purpose) and `GeneratorFormBuilder`'s field
  writer, which converts a control's payload rather than a translated caption.

### Two defects the last pass turned up

Both were mine, both were caught by the audit rather than by looking:

- **A generator's `?` is a WINDOW button**, so what it reads is the `_header`/`_body` pair - which
  already existed and was already translated. The 22 bare `hint_gen_*` entries seeded earlier
  resolved for nobody and were removed; the audit's derived-key rule now asks for the pair, and for
  the bare key only where the `?` is a TOOLTIP (a form section).
- **Renaming a generator's key orphaned its hints.** `gen_fractal` -> `gen_geometry_fractal` left
  `hint_gen_fractal_header` behind. Twelve entries were RENAMED rather than recreated, which is what
  keeps their existing translations: an id survives a rename, and that is the whole reason the
  bindings are addressed by id.

## 9. What was planned

1. **Editor tooling** (`Services.Editor/Localization/`, beside `HintKeyValidator`): harvest UXML
   literals into entries and rewrite the markup with the minted ids; audit code-declared keys against
   the table; report C# literals. Every key validated against `LocalizationKeyFormat` before it is
   written; entries carrying `{0}` marked `IsSmart`.
2. **Strings built in code**: the SDK's own keys (generators, rules, graph, publishing), the 108
   operation names, the 45 palette commands, `UserLogger` entries, the 54 + 35 literals, and the
   shape display names (built from ~30 localized words rather than 497 keys).
3. **The markup**: ~900 attributes, screen by screen, Menu → Settings → Game → GameEditor.
4. **Cleanup**: the language dropdown built from `AvailableLocales` rather than from a hardcoded list
   of 14 codes, and one `push` to the sheet per wave.
5. **A lock against regression**: a test that fails on an unbound `text=` in `.uxml`, and one that
   fails on a code-declared key with no entry.

Boundary, decided with the author: technical identifiers (`Json`/`Bson`, `x2/x4/x8`, `MSAA`/`FXAA`,
BCP-47 codes, key and device names) stay as they are; generator FIELD labels keep their camelCase
humanization; `BHLogger`, exception text and the conversion report stay English so a bug
report stays readable; `UserLogger` - the in-game editor's console - does not.

## 10. The sync, and the one thing it caught

Table -> CSV -> Sheet, in that order, because the table is what the game reads and was the only copy
that had the new work. Two details are worth keeping:

- **The export has to name its columns.** `Csv.Export`'s default mapping omits the **Id** column, and
  that column is what carries the sheet's id NOTES - the mechanism that lets a key be renamed without
  breaking a single UXML binding. Exporting without it would have stripped every note.
- **`values differ` is the safety line, and it was not empty.** Two generator-section hints
  (`hint_gen_section_main`/`_additional`) had been WRITTEN AND TRANSLATED in the sheet, while this
  session's seeder had derived its own English for them in the table. The sheet is where humans
  write, so its text was copied back into the table before pushing. A push made without reading that
  line would have replaced a person's work with a tool's guess.

After the push: sheet 1594 keys, csv 1594 keys, `only in sheet: none`, `only in csv: none`,
`values differ: none`, and every one of the 1594 rows carries an id note matching the CSV. A snapshot
of the pre-push sheet was kept under `Helpers/LocalizationSync/Backups/` (gitignored, deleted with
the tool).

**The sheet was retired on 2026-09-25** (`Docs/Plans/PUBLIC_STRINGS_PLAN_COMPLETED.md`). The edited
copy moved to `DocsPublic/game/<code>.yaml` - public and MIT, so a translator works through a pull
request instead of a spreadsheet share, and a hint body reads as prose in a review - with
`Tools/Localization/Import Strings`/`Export Strings` as the only sync. Three copies became two, and
with them went the OAuth client and its 7-day token expiry, `sheet_sync.py`, `Strings.csv` and every
trap that was about id notes and `removeMissingEntries`. At the switch the table held 2985 keys in
both locales and the exported YAML matched it and the last `Strings.csv` with 0 differences, read
back both by `StringsYaml` and by PyYAML. The OAuth client secret had been tracked in git
(`Google Sheets Service.asset`); deleting the file does not remove it from history, so it is revoked
in Google Cloud Console (project `bullet-hero-506219`) - **pending the author at the time of
writing**.

## 11. The bug the migration shipped: a caption that writes itself into the setting

Reported as "switch the language and it goes back to English". It did, and it was the localization
work that caused it - the first defect this migration created rather than found.

**What happens.** `BaseField<T>.label` writes through to `labelElement.text`. `TextElement.text` is
not a plain field: it is implemented as `((INotifyValueChanged<string>)this).value`, and that setter
DISPATCHES a `ChangeEvent<string>` whenever the element sits on a panel. `ChangeEvent` bubbles, so
the event reaches the field the caption belongs to, where a `ChangeEvent<string>` callback has no way
to tell it from the player having picked a new value - and reads the CAPTION as the value.

**Why it only appeared now.** A caption changes when the language does, and an authored English
`label="Language"` equals its own English entry, so `if (m_Text != value)` was false and nothing was
dispatched. The moment a second language existed, the settings screen's own language dropdown wrote
its Russian caption into `GeneralSettings.Language`, i.e. `lang: "Язык"`. That matches no locale, so
`ApplyUnityLocale` fell back to `en`, which repainted every caption in English, which wrote
`lang: "Language"` - the value found in the user's `settings.json`. The revert was the system working
exactly as written.

**The fix is one registration per panel**, `UIElementsExtensions.StopLabelValueEchoes`, called from
`ScreenPanel` when a screen's tree arrives: a trickle-down `ChangeEvent<string>` handler on the panel
root that kills the event when its target is a `Label`. At the root and in trickle-down, so the event
dies before reaching the caption or any ancestor - no subscriber in the tree has to know this exists,
including the raw `RegisterValueChangedCallback` calls that a filter inside `SubscribeCallbackValue`
would have left exposed. `Label`, not `TextElement`: the element inside a `TextField` or a
`DropdownField` is a plain `TextElement`/`PopupTextElement` and reports the control's real value, so
stopping every `TextElement` would silence typing.

The blast radius was wider than the language dropdown - every `ChangeEvent<string>` handler in the
in-game editor (object names, every enum type dropdown) sat behind a localized caption and would have
taken the caption as its new value on a language change. The author's own `// TODO bug on start, it
changes on loading, also for all other enums` in `SettingsValues` was this, seen from the other end
and years earlier.

Two smaller things went in with it: `ApplyUnityLocale` now WARNS when the requested code matches no
shipped locale instead of falling back silently (that silence is what made this take a session to
find), and the `Shared.Tests` lock asserts the rule the guard depends on - a field's caption is a
`Label`, its input is not.

## 12. The placeholders the harvest bound, and the one place terms now live

Seventeen findings from one review pass, and they fall into four groups rather than seventeen.

### The harvest bound text that is not a caption

**76 bindings were wrong, and two mechanisms produced all of them.**

- **A row template's dummy text.** `LevelResourceItem.uxml`'s `<ui:Label text="Label">` is filled by
  the view for every row; the binding repainted "Подпись" over the name the moment the panel bound,
  which is why the real name was visible for exactly one frame. The same shape hit the level
  explorer's cards, the frame hierarchy, the timeline's clips and lanes, the rules list, the log, the
  modification list and every library row. The fix is to drop the binding and mark the element
  `runtime-text` - a class read with `ClassListContains`, never matched by USS, exactly like
  `safe-area-bleed`. Both the harvester and the coverage lock skip it, so the element keeps its
  design-time dummy text for UI Builder without being mistaken for text somebody forgot to bind.
- **`placeholder-text` read as `text`.** `AttributeValue` matched the attribute with `\b`, and a word
  boundary sits between a hyphen and the word after it - so `\btext` matched inside
  `placeholder-text`. Twenty-seven `TextField`s therefore carried a binding on `text`, which is the
  field's **VALUE**: the level's own name, description and every url were overwritten with
  "Enter name..." on every language change. They are `placeholderText` bindings now, the lookahead is
  `(?<![\w-])`, and `placeholder-text` is a first-class row in the harvester's attribute table.

### A status line the view writes has to be localized in the view

Twenty-five labels were bound in markup AND written from C#, so the two fought. Dropping the binding
is only half the fix - the other half is that the code was writing English literals. Those now
resolve through `ILocalizedText`: the level rules tab (`Not analyzed`, `All clear`, the per-severity
counts), the clipboard's five buffer lines, the raw editor's state line, the beat tap counters, the
shape/theme/effect editors' id and stats lines, the metadata logo line, the game result, the age
rating, the keybinding capture prompt, the prefab timeline's title and the theme-ref index.

**A count and its noun are ONE entry, never a number glued to a word.** Russian picks one of three
forms by the number in front of it, so `$"{n} objects"` cannot be translated at all; the clipboard's
lines are `{0:plural:пусто|{} объект|{} объекта|{} объектов}` and Smart Format picks the form.

### The search stack said everything in English

`PickerTitle`, `ActionLabel`, `TypeLabel`, every fixed option ("None", "Prefab Root", "Camera") and
both filter-chip enums were literals. They are keys now. `BaseSearchProvider` takes its resolver by
**method injection** rather than a constructor parameter, and that is arithmetic rather than taste:
eleven leaves each carry their own constructor, and threading one more argument through all of them
to reach code that lives only in the base would put the same line in eleven files. A domain's own
type label falls back to `EnumKeys.Key(Domain)`, so a new domain names itself.

### Terms: one file, a generated glossary, and an audit

`bit` was translated as «бит», `keyframe` as «ключевой кадр», `tap tempo` as «отбивка» - and each was
spelled a slightly different way in a different hint. Correcting that by search-and-replace is how it
drifts again, so the terms became data:

- **`Assets/Code/Services/Editor/Localization/Terms.tsv`** is the one place. One row per term: its
  English, its Russian, a line of what it means, and the spellings it must no longer be written as.
- **`Tools/Localization/Rebuild Glossary`** writes each row into a `term_glossary_<id>` entry and
  REGENERATES the `hint_editor_glossary` window from them. The Guidelines tab lists that window by
  existing (`HintService.GetWindowHints` derives the index from the table), so the glossary a player
  reads is never edited by hand and cannot drift from the terms.
- **`Tools/Localization/Audit Terms`** reports every entry still carrying a retired spelling, in
  either language. It REPORTS and never rewrites, for the reason every tool here gives: a term inside
  a sentence declines, and a machine substituting the nominative into all three cases would produce
  text nobody proofread.

Also in this pass: the Guidelines tab's group headings were raw key segments (`gen`, `mod`,
`editor-settings`) and are entries now; the "Localized text" hint, the only one under a `common`
area, is deleted along with that area; `Raw` is `Raw Data` / «Сырые данные» everywhere including the
console lines; `Home` reads «Домашняя страница»; the editor's two `Quit` buttons say `Exit to Menu`,
since that is what they do.

### The Id column, again

`Csv.ImportInto` does NOT set `IsSmart`, so every entry created by an import carries its braces as
literal text. 54 new placeholder entries needed one repair pass. Anything that round-trips the table
through CSV has to re-apply it - the same class of trap as the Id column the export omits by default.

The table is 1676 entries, en and ru both complete, and the sheet agrees on all three lines.

## 13. The last four: notes, enum dropdowns, the rating toggles, and generator order

### Notes became hints (Core and Metadata)

Five inline paragraphs - the framerate warning, the level id, both seeds, the logo - were `Label`s
sitting under the field they described, in a smaller font and a different colour, permanently taking
the room the field needed. They are `HintTooltipButton`s beside their field now, and their entries
were RENAMED to `hint_level_*` rather than recreated, so every Russian sentence survived the move.

The two notes on other tabs are deliberately left: `raw-disclaimer` is a permanent in-tab banner by
design (see `Docs/Editor/EDITOR_VIEWS.md`, "The Raw tab" - the Raw tab has no confirmation checkbox precisely
because the warning is always on screen), and the Font Cache tab's is outside the two tabs this pass
covered.

### Every enum dropdown a player reads

`Enum.Parse(typeof(X), dropdown.value)` was the shape that made this a migration rather than a
translation: once "Loop" reads «Зациклить» that parse throws, and only in the language nobody
develops in. Twenty-two call sites had it; the last seven were the value-variant dropdowns in
`GameEditor/Composites/Values`, and they were last because the DOMAIN assembly could not reach the
resolver - which is what moved `ILocalizedText` down into `Shared` (§12).

All seven now take `ILocalizedText` and go through `LocalizedEnumDropdown`, which writes the choices
from keys and reads the value back BY INDEX. Threading the resolver to them touched 35 call-site
files and 22 constructors; the compiler found every one.

**A new same-type guard came with it, and it is not cosmetic.** Rebuilding the choices on a language
change reassigns `index`, which UI Toolkit reports as an ordinary value change - so without
`if (newType == _currentType) return;` switching language committed a variant switch on every open
inspector field.

What stays untranslated is the list the plan drew at the start: `x2/x4/x8`, `Json`/`Bson`, the
typical-license names, and every enum shown in the **Raw** tab - that tab exists to show the model as
the file stores it, and renaming its values there would be inventing a second name for something the
format already names.

### The rating toggles

`ContentDescriptor`'s nine toggles were built from `LicensingDisplayUtils.GetDescriptorLabel`, which
humanizes the CLR member name. They take their caption from `EnumKeys.Key(descriptor)` now, with the
humanized name as the fallback, so a descriptor added later names itself either way.

### Generator order is a property of the generator

The level-creation list was alphabetical by `NameKey`, which put the rare starts ahead of the common
ones. The fix is `IGenerator.ListOrder` (SDK), sorted before `NameKey`: Empty at -20, Audio File at
-10, everything else at the default 0. A list kept in the UI would have
been the same result and the wrong shape - a generator's place has to travel with the generator, so
adding one is one number in one file rather than an edit to a screen that has never heard of it.

## 14. The audits became tests, and the first run found something

Two of the four localization checks reached a human only through the Unity console, which is the
same as saying nobody ran them until something was already wrong. Both are asserted by the EditMode
suite now:

| Failure | Test |
|---|---|
| A key declared in code with no entry | `LocalizationTableTests.EveryKeyDeclaredInCode_HasAnEntry` |
| A hint key malformed, missing, or used as both kinds | `LocalizationTableTests.EveryHintKeyInMarkup_IsValidAndOfOneKind` |

**The references went in through the AssemblyBuilder asset**, not by hand-editing the asmdef's GUID
list: `Assets/Code/Architecture/Services/Tests/Services.Shared.Tests.asset` gained `Unity.Localization`,
`Unity.Localization.Editor` and `Services.Editor`, and `BaseAssemblyBuilder.Build()` regenerated the
asmdef (16 -> 20 references). `Services.Shared.Tests` was already `includePlatforms: ["Editor"]`, so
nothing else had to move.

**The tests CALL the tools rather than rescanning.** `LocalizationKeyAudit` and `HintKeyValidator`
own the rules about which literals count as keys, which paths are skipped and which keys are derived
at runtime; a second copy of that in a test would be exactly the drift the tools exist to prevent,
and would pass while the menu item the author runs failed. `HintKeyValidator` was split into
`CollectProblems(out summary)` plus a menu item that logs it, so both callers see one answer.

**The first run failed on a real defect**, and on one that had been red for a while without being
read: the generators panel's `?` (`EditorScreen.uxml:1755`) carries no `key` attribute. `Validate
Hint Keys` had been reporting it through `Debug.LogError`, and the console line - "127 hint buttons,
123 distinct keys, across 67 uxml files" - reads exactly like a summary unless you notice which
branch printed it.

It turned out to be legal: `GeneratorsView` assigns `HintKey` per selected generator, so an authored
key would be a lie. The element says so with a `runtime-key` class the validator skips - the same
shape `runtime-text` already had for a Label a view fills.

**Both tests were then proved able to fail.** A hint key broken to `"Hint Settings General"` produced
`SettingsScreen.uxml:21: 'Hint Settings General' - needs at least 3 segments, has 1`; a
`private const string TemporaryProbe = "editor_probe_no-entry"` produced
`editor_probe_no-entry (SettingsValues.cs)`. Both named the file and the menu item that fixes it.
A lock nobody has watched fail is a lock nobody knows the shape of.

Orphan entries and retired term spellings stay reports, deliberately: an entry can be used from
somewhere no scanner looks, and a wording call is not a defect. A red build on either would teach
people to switch it off.

## 15. The final sweep: what the four locks could not see

The four tests were green and the localization was still incomplete, which is the whole finding of
this section. They read five `.uxml` attributes and they check that a key DECLARED in code has an
entry - neither of which says anything about a string BUILT in code. An audit of every `.cs` under
`Services/**`, `Specifics/**`, `Core/**` and `GameEditor/**` found around 400 user-visible literals
that never reached the table, almost all of them in the surfaces nobody harvested because they were
never markup: keybindings, the effect inspectors, the clipboard, file-picker captions, generator
status lines, search subtitles, resource rows, refusal messages.

**297 entries were added**, in both locales, taking the table from 2657 to 2952.

### Three defects the sweep exposed, each bigger than the strings it hid

**`Enum.Parse(dropdown.value)` had spread back into Settings > Controls.** Twelve dropdowns there
filled themselves with `Enum.GetNames` and read the value back by parsing the row - the exact defect
`LocalizedEnumDropdown<T>` was built to end, reintroduced because `BaseControlsPanelView` had its own
`FillEnumChoices`/`ParseEnum` pair that looked like the local idiom. Both helpers are DELETED rather
than left unused: leaving them is what lets the next panel reach for the familiar name. The device
MODE dropdown could not become a `LocalizedEnumDropdown` (its rows are per-device, from
`ControlDeviceCatalog`) so it keeps a parallel `List<ControlMode>` and reads by index.

**`ShortcutEntry.LabelKey` had been computed since day one and read by nothing.** Every row and
section header in Settings > Keybindings drew raw English from the catalog. The keys were already
correct; the view simply never asked for them. Categories got literal keys instead of derived ones,
because 37 derived row keys are a price paid once for ids that already name their shortcuts, and
eight headers have no such excuse - a literal is what lets `Audit Keys` fail on a header nobody
wrote text for.

**The grammar test and `LocalizationKeyAudit` were scanning different worlds.** The test's root was
`Assets/Code` alone, its skip list was stale, and its scope list had
neither `guide_` nor `editor-settings_` - so 37 guide keys and 91 SDK keys were never grammar-checked.
Aligning it needed one other fix first: the audit walked `obj~/generated`, because `System.IO` does
not honour Unity's tilde convention, and the generated models' JSON WIRE NAMES (`menu_seconds`,
`level_id`, `game_editor`) are shaped exactly like keys of ours. Those eight were the whole of the
report's long-standing "8 malformed keys" - not keys at all, and renaming them would have been an
on-disk format change. `IsSkipped` gained `path.Contains("~/")`; the count went to zero.

### What stays English, and why it is written down

The author decided each of these; the reason lives in a comment at the site, so the next audit does
not re-find them:

| Cluster | Reason |
|---|---|
| DSP parameters and audio effect titles (`Dry Mix`, `Cutoff Freq`, `Chorus`, `Param EQ`, …) | the names every mixer and tutorial uses; a calque names nothing an author can look up |
| The twelve post-processing lane names | they match URP, which is how an author finds the lane they mean |
| Key and button names in the control masks | the label printed on the hardware |
| `StatsOverlayView` | a diagnostics HUD, pasted into bug reports where English makes two reports comparable |
| `ErrorReportService` body | read beside a stack trace that is English regardless |
| `InteropTextService` / the conversion report | already §6; the code and its sentence are the converter's own |
| The Raw tab and `RuleIssueFormatter` | they name the MODEL - `(null)`, `Count = 12` - beside a model path |
| `LaunchArgsParser` | log-only, and the argument it describes is typed in English |
| Default content names (`New Shape`, `New Theme`, `New Effect`) | they are saved INTO the level, so they are content an author edits, not UI |

**One translation is deliberately not a translation**: `Rect` reads «Пустой» in Russian. The type is
what an author reaches for as an empty group node, and «Прямоугольник» describes a shape it does not
draw. The English stays `Rect` - the term is wired into `Terms.tsv`, the key grammar and the SDK.

That pairing is a TERM, not five separate translations, so it lives as the `rect` row in `Terms.tsv`
and reaches the player through the generated glossary like every other one. Five entries name the
type and now all read the same way - `enum_search-content-kind_rect`, `cmd_editor_add-rect`,
`editor_context-menu_create-rect`, `op_game_create-rect-object` and the shared-fields sentence in
`hint_editor_inspector-object_body`. The `wrong` column stays EMPTY on that row, which is the whole
subtlety: «прямоугольник» is the correct word for a marquee, an effect's rectangular spawn volume,
the grid generator's area and an object's own bounding rect, so listing it as a retired spelling
would make `Audit Terms` fire on the thirteen entries that use it correctly.

### The four tooltips that proved `runtime-text` is too wide

`runtime-text` exempts an ELEMENT, and it means "the view fills this element's TEXT". Four elements
carried a static English `tooltip` and no binding behind it - `prefab-mode-status`,
`multi-select-status`, `search-picker-create` and Settings' `version` label. They are bound now, and
the class stays: removing it would make the coverage test demand a binding for the design-time dummy
text, which is the defect §11 exists to name. `SettingsScreen.uxml`'s `graphics-resolution` already
ships that exact combination. The cost is stated rather than fixed: the coverage test cannot protect
those four bindings, and narrowing the marker from the element to the ATTRIBUTE is what would - three
more findings, measured, if anyone takes it.

## 16. Contracts the code comments no longer carry

- **`EnumKeys`.** An enum value shown in a dropdown used to have no key, because `Enum.GetNames` WAS the
  display text. The key is derived (`enum_<type>_<value>`, kebab-case, e.g. `CurveWrapMode.PingPong` ->
  `enum_curve-wrap-mode_ping-pong`), so a value added to an enum appears in the UI by existing while
  its text becomes translatable. Renaming a member renames its key, the trade every derived key makes.
  An underscore in a member name becomes a hyphen (`_` is the grammar's segment separator, so
  `cc_by_4_0` would read as six segments). A boundary is a capital after a lower-case letter or digit,
  or the last capital of a run before a lower-case one, so an acronym stays one segment.
- **`ILocalizedText` lives in `Shared`** because `UnityEngine.Localization` is referenced by `Core` and
  `Services.Root` alone; a screen asks this contract and Unity Localization stays behind one
  implementation. `TryGet` is the primitive since `GetLocalizedString` cannot report a miss.
- **The raw-entry member returns one key in a language that is not on screen.** It exists for content
  that is itself multilingual: a level's name is an `IString` with one string per language, and a copy
  must suffix each in its own language (else an English session turns a Russian name into "Моё имя
  (copy)"). A language that does not resolve is a miss, not an error: the project ships two locales
  while a level may carry any number, and an unselected locale's table may not be loaded. The entry
  comes back AS AUTHORED, placeholders unexpanded: `"{0} (copy)"` is a Smart entry, and resolving it
  with no arguments formats `{0}` into nothing, which named a copied level " (copy)" in every language.
- **`LanguageLabels`.** Two pickers (Settings > General and the quick setup) disagreed, one listing bare
  codes and the other native names. A language is named in itself ("Русский (ru)") whatever the UI
  language, so the row a player hunts for is readable in a language they cannot read; `System` is the
  one localized row and its code is the locale drawn right now.
- **`LocalizedEnumDropdown.SetValue` notifies on purpose; `SetValueWithoutNotify` is the quiet one.**
  `ReactiveProperty.Value =` raises on every distinct write (UniRx has no silent setter), so "without
  notify" had only ever covered the `DropdownField` while every subscriber of `Value` was told the
  player had chosen something. The Settings pushes were written against the opposite belief; each wrote
  the model back and saved the file, harmless where the pushed value is the stored one and a corruption
  where it is not: `ShowScreenOrientation` displays the window's MEASURED shape on desktop, so dragging
  a window across 1:1 wrote a screen orientation the player never picked, saved it, raised
  `OnSettingsChanged` and had `DisplayApplier` re-apply the window mid-drag. `SetValue` is protected on
  `ReactiveProperty` for exactly this, and a late subscriber still gets the current value on Subscribe.
- **`LocalizationKeyAudit` scans SOURCE TEXT**, not loaded types: half the keys are string constants no
  interface exposes (`EditorCommandIds`, `GeneratorHints` section keys, `GraphRuleKeys` switch arms),
  reflection would need every assembly loaded and every abstract member instantiated, and a regex costs
  milliseconds and cannot crash the Editor. A key BUILT at runtime is invisible to it, so two shapes are
  handled by rule: a generator's hint key and a window hint's header/body pair (a generator's `?` is a
  WINDOW button, so the PAIR must exist and the base key is never read; deriving the base key asked for
  22 entries nothing resolves). Orphans are reported and nothing is deleted. Skipped sources: test
  fixture keys, keys quoted as examples in the tool's own folder, the SDK's `Interop` ROOT (a
  conversion report's slugs and another format's wire names; matching the segment anywhere also hid a
  generators folder), `Versions` (a passed generation's snapshot quotes its json keys as literals, and
  some look like a key: `level_serialize_mode`), and any tilde folder (`obj~`, `Tests~`: 441 files Unity
  never compiles, whose generated models hold wire names such as `menu_seconds` and `level_id`; they
  were the whole of an early "8 malformed keys" report, and renaming them would have been an on-disk
  format change). `StripComment` handles line comments only: a `//` inside a string truncates early,
  which can lose a key but never invent one.
- **The tools' shape.** Reports go to `Logs/Localization/` (gitignored) with one console line, because
  the console truncates, cannot be diffed and buries other messages. `LocalizationTable` is the single
  accessor, entries are created and never deleted (`StringsSync.RemoveMissing` is the one deleting
  path), and `SetValue` is the authored counterpart of `SetValueIfEmpty`: a DERIVED English value is a
  placeholder that loses to a written one, while a TRANSLATION loses to neither. `MissingEntrySeeder`
  derives the English value from the key, which is honest for operation, command, generator and rule keys
  (named as labels) and wrong for hints, which are never seeded (`hint_gen_bullet_wave` would read "Gen
  Bullet Wave", worse than a `?` that `HintService` hides). A key whose text is a sentence cannot be
  derived, so it comes from an optional `seed-overrides.tsv` (`<key>`, a tab, `<text>`) beside the
  reports; keys built at runtime, such as an enum value's, are created when that file names them.
- **`StringsYaml` is not a YAML parser.** It reads exactly the three line shapes its writer produces, so an
  export then an import changes nothing; anything else is a `FormatException` naming file and line, since
  a general parser would accept a plain scalar, folded block or flow map that the writer then rewrites
  differently. The block form (`|-`) is used only where YAML reads it back identically: it strips the
  final newline, takes its indentation from the first line, and editors strip whitespace-only and
  trailing-space lines. The YAML is where text is EDITED and the table what the game READS (it alone
  carries the numeric ids), so Import only adds and rewrites.
- **`UxmlHarvester` is two steps on purpose.** Report proposes a key per attribute into a TSV and touches
  nothing; Apply reads THAT file back. A proposed key is a guess and a bad key is permanent (it reaches the
  YAML, the translators and every future grep), so a human edits a column or deletes a row in between.
  Apply reads the report rather than re-scanning and finds an element by its anchor, not its line (five
  identical `tooltip="Snapping"` buttons exist; the line is only a preference). The key is
  `<scope>_<domain>_<leaf>`, except where the file's own name IS the scope, where the leaf's last hyphenated
  word becomes the leaf (`console-tab` -> `editor_console_tab`). It proposes from the element's NAME when
  it has one. `placeholder-text` differs from its property, and matching `text` with a word boundary
  harvested every TextField's placeholder as its `text` (27 fields had their value overwritten with
  "Enter name..." on every language change). A `runtime-text` row template is skipped by the harvest and
  the coverage test.
