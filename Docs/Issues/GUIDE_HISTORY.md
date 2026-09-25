# The author's guide - plan and history

> **Status:** Closed on 2026-09-25: the in-game guide was removed, the guide is
> `DocsPublic/<lang>/docs/2_editor`; hints link to its pages on the site. Waves 8+ cancelled.

The Guidelines tab in Editor Settings, rebuilt from an auto-derived hint index into a written guide
for level authors. This file is the plan the waves are cut from, so a wave picks the next section
off it rather than reinventing the list

## Why the old tab was replaced

It listed every `hint_*_header` entry in the string table, grouped by the key's second segment and
sorted alphabetically. That made it an index of the CONTEXTUAL hints, and a contextual hint away
from its own panel says nothing: `hint_gen_test_odd`, `hint_editor_inspector_ease` and
`hint_mod_test_rename` are correct text in the wrong place, and 76 of them in one alphabetical list
is not a guide

What an author actually needs is the opposite kind of text - what a level IS, which resources it
needs, what the licensing policy asks of them, how to work faster. None of that belongs to any one
panel, so no `?` button can ever hold it

## Shape

- `guide_` is its own key scope. Three entries per article: `_header`, `_summary`, `_body`. The
  summary is the line under the title in the LIST and never appears in the window
- A section heading is `guide_section_<name>`, one plain entry, the only bare key in the scope
- `Services.GameEditor`'s `GuideCatalog` is the list, hand-written in code, because reading order is
  editorial and no rule derived from a key can produce it. Every key in it is a key declared in
  code, so `Audit Keys` and `LocalizationTableTests` fail the build on an article never written
- The window is `HintWindowView`, unchanged - it resolves `<key>_header`/`<key>_body` for any key
- Article text is written in the author's own voice (`Docs/Skills/kostya-churakov-style`), in both
  languages at once, through `Strings.csv` and the sheet. The existing `hint_*` bodies predate that
  and do not follow it yet
- Target length is 2 to 4 minutes of reading, which came out at roughly 2000 to 2300 characters per
  body in wave 1

## The 26 articles

### 1. `guide_start_*` - Getting started

| key | what it covers |
|---|---|
| `what-is-level` | A level is a folder: `level.json`, `metadata.json`, the track and images beside them. Why the format is open and MIT. The three file formats. How a level travels |
| `first-level` | The route from an empty folder to the first playtest, without touching individual fields |
| `mental-model` | Object, frame, span, layer, parent, key. Shape and collider are two fields. Empty keyframe collections are normal |
| `frames-and-time` | Level frames against screen frames, the fps range and its default, the level's length against the track's, content past the end |

### 2. `guide_resources_*` - Resources

| key | what it covers |
|---|---|
| `what-you-need` | The minimum is a track. The game ships no texture of its own. Folder size |
| `audio` | Which formats load and which do not, what to convert to, silence at the head, normalisation, latency and offset |
| `images-fonts` | What loads, sensible sizes, transparency, why a built-in shape beats an image nearly every time, the level's font cache |
| `folder-and-backups` | What is in the folder, what not to touch by hand, versions, when the Raw tab is the answer |

### 3. `guide_licensing_*` - Rights

| key | what it covers |
|---|---|
| `overview` | Nothing is checked on a level that stays on your device. Levels are CC BY-NC. The game is free and unmonetised, which is where most of the model comes from |
| `two-options` | An acceptable licence, or the rights holder's own permission. A permission turns a refusal into a review, never into a pass |
| `where-to-take` | The trusted-source roster and its grades. Why YouTube, SoundCloud and Spotify are named as refusals rather than left out |
| `resource-meta` | Filling a resource record: url, licence, attribution, age rating, hashes. Unfilled means unknown, and unknown is refused |
| `publish-readiness` | Error, Warning, Advice. Client blocks, server moderates. Policy is a file, so channels differ. Why a metadata-only report is never "ready" |
| `permission-letter` | The request template, what counts as proof, what to do with a private exchange |

### 4. `guide_craft_*` - Craft

| key | what it covers |
|---|---|
| `readability` | Telegraphs, reaction time, contrast against the background. Hitbox against art as a tool rather than a bug |
| `rhythm` | Working with the beat map: segments, holes, tap tempo. Sections, build-up, rests |
| `difficulty` | Calibrating, playtesting with other hands, the author who has played their own level 200 times |
| `composition` | The frame, where meaningful content must not go, cutouts and edges on phones, camera motion |
| `color-themes` | Theme references instead of literal colours, readability across themes, where Bloom and Glitch stop being style |

### 5. `guide_workflow_*` - Working in the editor

| key | what it covers |
|---|---|
| `pipeline` | What to do before what, and what is most expensive to redo |
| `reuse` | Prefabs, overrides, copying, generators, modifiers - which tool for which job |
| `speed` | What is worth rebinding, the command palette, search, arrow navigation, multi-select. Press matches modifiers exactly, Hold matches them as a subset |
| `safety` | What undo does not cover, dangerous actions, the Raw tab as a last resort, copies of the folder |

### 6. `guide_performance_*` - Performance and platforms

| key | what it covers |
|---|---|
| `budget` | Orders of magnitude on phone and on PC. Overdraw rather than object count. Opaque against transparent, and what `Auto` promises |
| `mobile` | Touch instead of a mouse, target sizes, the safe area, what sinks a weak phone first, MSAA against FXAA and why there is no TAA |
| `afterbeat-import` | What crosses, what does not, what to repair by hand, the export back |

### 7. `guide_reference_*` - Reference

| key | what it covers |
|---|---|
| `glossary` | Every term in one list. Header and body are GENERATED from `Terms.tsv` by `Tools/Localization/Rebuild Glossary`; only the summary is written by hand |
| `metadata` | Name, description, authors, tags, preview. A level's own strings are inline per language with no keys. How to hand a level over |

## Waves

### Wave 1 - done

The mechanism plus sections 1 and 7's glossary row

- `LocalizationKeyFormat.Summary` beside `Header`/`Body`
- `Models/GuideArticle`, `Models/GuideSection`, `Models/GuideCatalog`
- `GuidelinesView` rewritten off the catalog, rows are now a title plus a summary
  (`.guidelines-row__title`/`__summary` in `EditorSettingsStyle.uss`)
- `HintService.GetWindowHints` and `Services.Root/Models/HintIndexEntry` deleted - the derived index
  had one consumer and it is gone
- `LocalizationKeyAudit` learned the `guide_` scope and its derivation, so an unwritten article is a
  red test rather than a blank window
- The glossary moved scope: `GlossaryTool.GlossaryKey` is `guide_reference_glossary` now, and the
  orphaned `hint_editor_glossary_header`/`_body` were deleted. No `?` button anywhere carried that
  key, so after the rewrite it had no declarer at all
- 16 entries added, 7 `editor_guidelines-area_*` retired, 2 rewritten. Table went 1741 to 1749

### Wave 2 - done

Sections 2 (Resources), 4 (Craft) and 6 (Performance), 12 articles, 39 entries. Table went 1749 to
1788

The craft section was written against `Docs/Other/geometrydashleveldesignguidelines.md` (a summary
of GD Creator School another agent produced) and re-grounded in this game's own facts. The
differences that had to be written out rather than carried over:

- **One mode, no portals, no orbs, no pads.** Most of GD's "movement design" axis does not exist
  here - the player is one avatar that moves freely. What replaced it as the craft subject is the
  shape/collider split, reaction time against real numbers, and camera work
- **No triggers, no conditions, no counters.** Nothing in a level reacts to the player. Everything
  is authored on the timeline and plays identically every run, and randomness is addressed rather
  than drawn. So a level cannot be reactive, and it also cannot become unfair by accident
- **Lives, speed and checkpoints are the PLAYER's launch options**, not the author's. Defaults are
  3 lives, speed 1.0, checkpoints on (`LevelPlayerInfo.Default`). GD advice that assumes one-hit
  death does not transfer
- **The audio-visual side is far wider**: several audio tracks with their own effect chains, themes
  with references instead of literal colours, keyframed post-processing including two glitches,
  VFX-graph effects, prefabs, generators and modifiers
- **Sources work the other way round.** GD hands you a Newgrounds whitelist and 10000 built-in SFX.
  This game ships nothing at all - not one texture, not one sound - so every resource is the
  author's own file, and licensing applies at publish

Numbers the articles now state, all verified against the code rather than guessed:

| Fact | Value | Where it came from |
|---|---|---|
| Player radius | ~0.25 world units | `AvatarController.Settings` avatarScale 0.5 x collisionScale 0.5 |
| Move speed | 10 units/s | same |
| Dash | 50 units/s, 0.2 s, 0.5 s cooldown | same |
| Knockback | 0.3 s with no control | `damageTime` |
| Invulnerability | 1 s | `AvatarRules.DamageTimeout` |
| Launch defaults | 3 lives, speed 1.0, checkpoints on | `LevelPlayerInfo.Default` |
| Image memory | width x height x 4 bytes, no mips | `FileResourceLoader` decodes to RGBA32, mipChain false |
| Max texture size | hardware only, no cap in code | `SystemInfo.maxTextureSize` (32768 on the dev PC) |
| Audio formats | ogg/oga, mp3/mp2, wav, aiff, mod/xm/it/s3m; no flac | `ResourceUtils.GetAudioTypeFromFileExtension` |
| Font formats | ttf, otf, ttc | `ResourceUtils.GetFontTypeFromFileExtension` |
| Budget | phone 1k/2k, weak PC 5-10k/20-40k, average PC 50k/100k | the author, 2026-08-24 |
| Text cost | 2 to 100 shapes per object | the author, 2026-08-24 |
| Effect cost | 10 shapes + 0.1 per particle | the author, 2026-08-24 |

### Wave 3 - done

Sections 3 (Licensing) and 5 (Workflow) plus `guide_reference_metadata`, 11 articles, 35 entries.
Table went 1788 to 1823. All 26 planned articles now exist

The licensing articles are written against `SDK/Docs/UGC-LICENSING-POLICY.md` (the author-facing
rule book) and `Docs/LICENSING-STRATEGY.md` (the operator-side one), re-checked against the code.
Three places where the two documents and the code did not agree, and what the articles say:

- **The allow-list is the STANDARD PROFILE's**, not the policy document's. `PublishProfile
  .CreateStandard()` accepts CC0, CC BY 4.0/3.0, CC BY-NC 4.0/3.0, SIL OFL 1.1, MIT, Apache 2.0 and
  Unlicense. The policy document also lists GPL, which is NOT in the profile - anything reaching an
  iOS build has to stay MIT/Apache-shaped. The article states the profile and explains the absence
- **Nothing in `Assets/Code` runs `PublishReadinessAnalyzer` yet.** There is no publish button, so
  `guide_licensing_publish-readiness` opens by saying the machinery exists and the screen arrives
  with the services
- **The services do not exist yet**, per the author (2026-08-24). `guide_licensing_overview` and
  `guide_reference_metadata` both open with that note and are otherwise written as if they do

### Wave 4 - done

The style pass over the text that predates the house style. Two passes, because only one half is
decidable without reading the sentence

**Pass A, mechanical** - 451 cells across 250 entries: em and en dashes to a spaced hyphen (a range
between digits takes a bare one, a dash opening a line is a bullet), guillemets to straight quotes,
and the full stop closing a line removed. Guards: an ellipsis and an abbreviation keep their dots,
and two entries are excluded outright because their em dash is the project's own "no value" glyph
(`settings_level-settings_shape-editor-point-index` and `..._theme-editor-color-index`, the table
half of `MixedValueUI.Dash`)

**Pass B, by hand** - 39 edits. Semicolons split three ways: a clause join became a full stop or a
spaced hyphen, and `hint_editor_timeline-events_body`'s inline list of six became the bulleted list
it already was in both languages

Two defects the pass found that have nothing to do with style:

- **XML entities harvested into the table verbatim.** 16 entries carried `&amp;`, `&apos;` and
  `&quot;` from the UXML attribute text they were harvested out of, and a binding writes the value
  through unchanged - so "Save &amp; Close" and `&quot;level&quot; File Format` were what a player
  read. Decoded. The key `settings_editor-settings_quot-level-quot-file-format` is the fossil of it
- **Angle-bracket placeholders eaten by rich text.** `hint_editor-settings_artist-permission_body`'s
  permission template used `<TRACK>`, `<link to the original>` and `<HOW YOU WANT TO BE CREDITED>`,
  every one of which the rich-text parser treats as an unknown tag. Now `[TRACK]` and so on -
  `guide_licensing_permission-letter` was written with square brackets for the same reason

`Terms.tsv` was fixed too (62 notes: dashes, one semicolon, the closing full stops), and
`GlossaryTool.BuildBody`'s separator is a spaced hyphen now, so a rebuild cannot reintroduce the
em dash

Result: 3646 non-empty cells in the table, 0 style violations outside the two deliberate ones

### Wave 5 - done

Seven corrections from the author, applied to all 26 articles at once and written down as
`Assets/Addressables/TEXT-STYLE.md` so the next text does not need them repeated

1. **No first person.** "I keep my levels in Json" became "keep levels in Json". Where the project
   itself has to be named it is "the developers", plural
2. **Labelled paragraphs.** Five kinds, coloured, one label per paragraph with a concrete purpose -
   Recommendation, Tip, Worth knowing, Warning, Caution
3. **The selection colour.** A selectable Label selects a word on the first click, and UI Toolkit's
   stock selection blue swallowed the text under it. `HintWindowView` sets `selection.selectionColor`
   to the project's focus blue at a third of its strength - there is no USS property for it
4. **Links and technical names.** `<link="key">` is clickable (`PointerUpLinkTagEvent` exists in
   `UnityEngine.UIElements.Experimental`), so every article ends with two or three cross-references
   and `HintWindowView` opens them. Technical names are coloured instead of monospaced, because
   `<font="...">` is NOT supported and renders literally
5. **No history.** Every "it used to be X" was cut - that belongs here, not in a guide
6. **Colour.** Eight roles, recorded in `TEXT-STYLE.md` with the cost stated: a colour written into a
   string cannot be re-themed, so changing one is a search and replace over the CSV
7. **No claims of being better.** Comparisons kept only where they make the reader understand this
   game faster

**What was measured rather than assumed.** The rich-text tag list in `TEXT-STYLE.md` section 6 comes
from comparing the rendered width of a tagged string against the same string plain, on this Unity
version, in this project. `<font>` was the only one of twenty that failed

**The new lock**: `Services.Shared.Tests`' `LocalizationStyleTests` - punctuation over every value,
balanced rich-text tags, links that resolve to a real window, guide summaries staying plain. Two
exemptions, both recorded in the test: `MixedValueUI.Dash`'s two label entries, and the two
permission templates, which are letters meant to be pasted into an email

### Wave 6 - done

The two systems joined, plus three corrections from the author

- **66 window hints now link into the guide.** One `More:` line at the foot of each, pointing at the
  article that answers the question the panel raises. The `hint_gen_test_*` and `hint_mod_test_*`
  families point at nothing on purpose - they are generator fixtures, not content an author places,
  and a link to something loosely related teaches that the links do not mean anything
- **`hint_editor-settings_artist-permission` shrank to a pointer.** It restated most of two articles
  at greater length, and two copies of a licensing rule is the drift the guide exists to remove
- **`<link>` now carries an address as well as a key.** `HintWindowView` tells them apart by the
  scheme and hands an http(s) one to the browser. 64 addresses across the guide: the SDK repository,
  the eleven licence pages, and every resource site the policy names with one
- **Every address is copied out of this repository**, never looked up - the licence pages from the
  SDK's `TypicalLicenseType`, the sites from `SDK/Docs/UGC-LICENSING-POLICY.md`, the repository from
  the root `CLAUDE.md`. A site the policy names WITHOUT an address stays plain text. The one
  exception is Google Fonts, which the policy names without a url and which is flagged in the script
- **The Russian permission article carries the English letter too.** A localised template that has
  to be translated back before it can be sent is a template nobody uses, and most of the sites the
  guide points at are English
- **The focus state is pinned in USS.** `HintStyle.uss` now spells out `:hover`, `:focus`, `:active`
  for `.hint-window-body` and `.hint-window-title`, all three back to the resting appearance - the
  same way `.btn1` spells out its own. The selection TINT still has to be set from C#, because UI
  Toolkit exposes no USS property for it in this version (`StylePropertyId` carries `Cursor` and
  nothing else of the kind)

**English against Russian was verified structurally**, not by eye: paragraph count, line count,
bullet and numbered-item count, the sequence of labelled paragraphs, the sequence of link targets,
`<b>` count and technical-name count, per article. 25 hand-written bodies, 0 mismatches. The only
differences the check reports are unit translations - `0.2 s` against `0.2 с`, `64 MB` against
`64 МБ`

### Wave 7 - done

The visual language extended to the hints, ADDITIVELY - the wording was left alone

- **84 labelled paragraphs across 50 window hints**, at most two per hint. A third label stops
  reading as emphasis and starts reading as decoration
- **295 technical names coloured** across the whole table, from a vocabulary of tokens that cannot be
  anything else in a sentence: file names, formats, licence names, shortcut combinations, generator
  and modifier ids, file extensions. A UI control's name is deliberately NOT in it - those are
  already bolded where they are named, and colouring them too marks one thing twice
- Labels are applied by PARAGRAPH INDEX, which is only safe because all 76 window bodies have equal
  paragraph counts in both languages. That was checked before the pass ran, and the label sequences
  are checked to match afterwards

**One bug the pass introduced and the validation caught**: substituting token by token wraps a colour
inside a colour the moment two tokens overlap - `Json` inside `Json Pretty`, `.png` inside
`logo.png`. Four cells. The tokenizer is one alternation applied once per text run now, so a rerun
cannot repeat it

## Two factual corrections found while writing

Both were found by the text contradicting itself, not by looking for them

- **Autosave does not run.** `GameEditorSettings.Autosave`, `AutosaveRate` and `MaxAutosaveFiles`
  exist, default to on / 60 s / 25 files, and are bound to the Settings screen by `SettingsValues` -
  and **nothing else in the project reads them**. There is no timed save anywhere.
  `hint_settings_game-editor` claimed the feature works, three guide articles claimed the setting
  does not exist, and both now say what is true: the policy is configured and not acted on yet.
  **This is a real gap, not a documentation problem** - a visible, on-by-default toggle that does
  nothing is worse than no toggle
- **`hint_level_resources-textures` carried a changelog phrase** ("Shapes are not textures any
  more"), which TEXT-STYLE.md section 1 forbids. Now "Shapes are not textures"

### Wave 8 and after - not started

- Nothing checks that an address still answers. A dead link in the roster looks exactly like a live
  one until somebody presses it
- The tooltips (single-entry hints) carry the technical colour now but no labels, which is correct -
  a tooltip is one or two sentences. If they ever grow, they need the same treatment

## Notes carried into the remaining waves

- **The official server and the site do not exist yet.** `guide_reference_metadata` and the
  publishing articles are to be written as if they do, with a note at the top saying they arrive at
  release. The author's call, 2026-08-24
- **Level content is still framed against the whole screen**, so a phone cutout can cover a
  projectile. `guide_craft_composition` and `guide_performance_mobile` both say so rather than
  hiding it. When `SafeAreaService.NormalizedSafeArea` gets a gameplay consumer, both need editing
