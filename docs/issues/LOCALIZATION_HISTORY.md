# Localization — making every visible string come from the table

Status: DONE, and all three copies agree. Every string the game shows resolves from the table, in
BOTH shipped locales - 1594 entries, 0 without English, 0 without Russian - and the table, the CSV
and the Google Sheet are in sync (`sheet_sync.py diff` ends in three `none` lines).

Read `Assets/Addressables/CLAUDE.md` first — it owns the key grammar, the three copies of the data,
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
| Table entries by scope | hint ~227, settings 47, menu 26, game 8, root 1 | — |

The interesting half of that table is the third column against the first: the SDK had already been
written key-first — a generator names itself `gen_bullet_wave`, a rule names itself `rule_in_range`,
an operation names itself `op_level_object_name` — and not one of those keys existed as an entry.
`GeneratorTextService` said so in its own header: *"Unity Localization isn't wired into this project
yet … switching to a real localization table later changes only the two methods here"*. So the work
is not "introduce localization"; it is to give those keys somewhere to resolve, and then to bring the
markup up to the same standard.

## 2. Why a root service

`HintService` was the project's only path from a key NAME to text in C#, and everything else bound by
numeric entry id in UXML. A string CHOSEN AT RUNTIME cannot be an id in markup — which generator is
selected, which rule fired, which operation is being undone — so every such string had no path at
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

`HintService` now sits on top of it and knows only about hint KEYS — the two suffixes and the
Guidelines index, which it still derives from the table itself rather than from a second list.

## 3. Why the contract lives in `Services.Shared`

An assembly fact decided this: `UnityEngine.Localization` is referenced by `Core` and `Services.Root`
ALONE (asmdef GUID `eec0964c48f6f4e40bc3ec2257ccf8c5`). No screen assembly sees it, and giving
`Services.GameEditor`, `.Menu` and `.Game` that reference just to read a string would spread the
package across every layer that draws text — the same mistake the project already avoids for
serialization and for input.

So `ILocalizedText` lives in `Services.Shared/Localization/`, the implementation in `Services.Root`,
and the root scope registers it `AsSelf().AsImplementedInterfaces()`. Screens resolve the interface;
only the root scope ever names the class (`SettingsApplier`, to push the change notification).

## 4. Alternatives that were rejected

- **A `LocalizedString` per element, with its `StringChanged` event.** This is the package's own
  answer and it is what the UXML bindings use. In code it means one object and one subscription per
  label — the editor screens build them in the hundreds — and, worse, it inherits the
  cannot-report-a-miss problem: a missing key paints `No translation found for '…'` into the label
  instead of failing. `LocalizedBinder` is one subscription for the whole application, holds its
  elements weakly, and resolves through the honest check.
- **A static facade (`Loc.Get(key)`).** Cheaper at every call site and wrong for this project: the
  convention is that services are registered in a scope and injected, and a static would have no
  honest lifetime for the language subscription. The cost is smaller than it looks — only the ~36
  files that build strings in code need the dependency at all; markup needs none.
- **Key NAMES in the UXML bindings instead of `entry="Id(n)"`.** Tempting, because it would make the
  markup greppable and let a tool write bindings without Unity minting anything. It gives up the one
  property the current scheme has: a key can be renamed and every binding survives. Renaming happens
  (the whole table was migrated off `menu__quit-window__title` once already), so the ids stay.
- **Resolving `UserLogger` text at log time.** Simpler, and it freezes each line in the language it
  was written in — a console that is half Russian after a language change reads as a bug. The entry
  keeps its key and arguments and the console resolves on render instead.

## 5. What is implemented (wave 0)

- `Assets/Code/Services/Shared/Localization/ILocalizedText.cs` — the contract.
- `Assets/Code/Services/Root/Services/LocalizationTextService.cs` — the implementation, the table
  reference, warn-once diagnostics, `LanguageChanged`.
- `Assets/Code/Services/Shared/Localization/LocalizedBinder.cs` — keeps C#-built text following the
  language; weak references, pruned on apply.
- `Assets/Code/Services/Shared/Localization/EnumKeys.cs` — `enum_<type>_<value>` in kebab-case,
  derived rather than authored, so a new enum member appears in the UI by existing.
- `Assets/Code/Services/Shared/Localization/LocalizedEnumDropdown.cs` — localized dropdown choices
  whose value is read back BY INDEX. This is not a convenience: 22 call sites do
  `Enum.Parse(typeof(X), dropdown.value)`, and every one of them throws once the choices are
  translated — in the language nobody develops in.
- `HintService` rewritten on top of the service; `SettingsApplier` pushes the change; `RootScope`
  registers both service and binder.
- `Services.Shared.Tests/LocalizedBinderTests.cs` — 9 tests, including the language-change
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
exception text, the Afterbeat conversion report, `X`/`Y` on `Vector2Fields` (it lives in `GameEditor`,
which cannot see `Services.Shared` and should not start to), and the `Resolve<T>` fallback captions
in `FrameKeyView`/`FrameSpanView`, which only ever appear when a UXML element is missing.

## 7. The locks

`Services.Shared.Tests/LocalizationCoverageTests` fails on authored text in `.uxml` with no binding,
and on any key literal in this project's source that breaks the grammar. It reads FILES rather than
the table, which is what lets it live in a runtime test assembly - `Services.Shared` does not
reference `UnityEngine.Localization`. The "every declared key has an entry" half stays with
`Tools/Localization/Audit Keys`, since only the Editor can open the collection.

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
humanization; `BHLogger`, exception text and the Afterbeat conversion report stay English so a bug
report stays readable; `UserLogger` — the in-game editor's console — does not.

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
of the pre-push sheet is at `Helpers/LocalizationSync/Backups/sheet-before-push.csv`.
