# Level difficulty

**Goal**: a level carries ONE integer difficulty in `metadata.json`; the author sets it, a moderator
overwrites it, every player sees it as a named icon. Today the scale reads `1-10`; anything above is
stored untouched and read as `10` until later scales are introduced.

## Context

- **One value, not two.** No separate "author's claim" and "moderator's verdict": the author writes the
  field, a moderator (a service operator re-publishing the level) overwrites the same field, the player
  reads whatever is there. Who may overwrite it is the publishing service's business, not the format's.
- **The scale grows with the community.** Geometry Dash's players split into those who want a coarse
  "how hard" and a part that competes on the very top (demons, then the demon list). Here the top is
  NOT designed up front: `10` is both the end of the first scale and the doorway to the next, and what
  lies past it is decided later from the levels people actually make. So the format stores any integer
  now, and a later scale is a reading change, not a format change.
- `LevelMeta` already holds the sibling fact the same way: `LevelAgeRating`, one value, set in Level
  Settings > Metadata, shown in the browser and the menu's level view. Every consumer of the age rating
  is the template here: `OpMetaLevelAgeRating`, `LevelMetadataView` (a `LocalizedEnumDropdown`),
  `LevelFacts`, `LevelBrowserView`, `Menu/Views/LevelView`.
- **This is a format change after 1.0.0** (root `CLAUDE.md` Rule 11): `LevelMeta` takes the next
  generation, `LevelMetaV2` is frozen, `LevelMetaV2ToV3` migrates. `Docs/VERSION-BUMP.md`, "After
  release: the full procedure" is the authority; the steps below name the files.
- Must not break: reading every existing `metadata.json` (generation 1 and 2); the browser's one-line
  type slot (`Docs/Architecture/LEVEL_BROWSER.md`, "Length and rating share the type slot").

## The scale

Stored: `int LevelDifficulty`, **no clamp in either direction** - every integer is legal on disk.
Read through `DifficultyRules.Read(int) -> DifficultyTier` (derived, never stored):

| Stored | `DifficultyTier` | English | Russian | Meaning |
|---|---|---|---|---|
| `<= 0` | `Undefined` | - | - | not rated; **nothing is drawn** |
| `1` | `Auto` | Auto | Авто | plays itself, no input needed |
| `2` | `Drizzle` | Drizzle | Морось | |
| `3` | `Rain` | Rain | Дождь | |
| `4` | `Downpour` | Downpour | Ливень | |
| `5` | `Hail` | Hail | Град | |
| `6` | `Barrage` | Barrage | Шквал | |
| `7` | `Onslaught` | Onslaught | Натиск | |
| `8` | `Deluge` | Deluge | Потоп | |
| `9` | `Inferno` | Inferno | Инферно | |
| `>= 10` | `Singularity` | Singularity | Сингулярность | the end of this scale, the start of the next |

- The names follow one image - bullets as weather, from a few drops to a collapse - so every language
  can carry it with ordinary words; no pun, no English-only idiom. Translators keep the image, not the
  literal word (a language whose "hail" reads as a greeting picks its own precipitation word), and
  record the choice in their `*-glossary.md`.
- `DifficultyTier : byte`, values `0-10` equal to the stored number they stand for. It lives in
  `Rules/`, not `Models/Enums/` (that folder is for enums whose numbers a file stores, `Models/CLAUDE.md`).
- **A larger integer is always at least as hard**, so sorting by the raw int is sorting by difficulty.
- **A stored value above `DifficultyRules.ScaleMax` (`10`) is kept as written.** The editor never
  rewrites it unless the author picks a different tier; a later build that introduces the next scale
  reads it properly with no migration.

## The icons

Eleven states, ten icons (`Undefined` draws nothing, like an absent age rating). One SVG each, single
colour so USS tints them, `64x64` viewBox, all sharing one central **core** - a small filled circle,
the hero - so the set reads as one family. The pattern around the core escalates; it is a form, not a
count to be read:

| Tier | Icon |
|---|---|
| Auto | the core inside a circular arrow - it moves by itself |
| Drizzle | the core, one small teardrop bullet above it |
| Rain | three short slanted strokes falling past the core |
| Downpour | dense parallel streaks across the whole square, the core in a gap |
| Hail | the core among a few chunky diamond bullets |
| Barrage | one even ring of round bullets closing on the core |
| Onslaught | a two-arm spiral of bullets winding into the core |
| Deluge | overlapping arcs of bullets, the core nearly swallowed |
| Inferno | jagged shards radiating outward from the core, flame-like |
| Singularity | the core collapsed to a ring with a hollow centre; a few bullets bent into orbit around it |

**Drawing them is part of this plan** (step 8), and they are drawn as the real set, not as
placeholders. The style every icon keeps:

- **Geometric, flat, one colour** (white fill, no stroke-only shapes thinner than `4` units, no
  gradients, no text, no digits). USS tints them, so colour carries nothing.
- **Readable at `24px`**: the browser corner draws them that small. Check each one by scaling the
  render down before calling it done; a detail that vanishes at `24px` is removed, not kept.
- **The core is identical in all ten** - same circle, same radius, same centre (`32,32`, radius `6`) -
  except Singularity, where it becomes a ring of the same outer radius. That shared core is what makes
  ten pictures one set.
- **Escalation reads from silhouette alone**: Auto to Rain are sparse and calm, Downpour to Barrage
  fill the square, Onslaught to Inferno break symmetry and get sharp, Singularity turns inward. Put the
  ten side by side in one image (step 8) - the order must be guessable without the names.
- Bullets are the game's own vocabulary: circles, teardrops, diamonds, short streaks - nothing a
  player has never seen in a level.

**The author grades the icons after the plan is executed.** Their verdict can send any icon back;
the plan is not `_COMPLETED` until the author accepts the set.

## Files

Created:

- `Assets/Plugins/BH.SDK/Rules/DifficultyRules.cs`
- `Assets/Plugins/BH.SDK/Rules/DifficultyTier.cs`
- `Assets/Plugins/BH.SDK/Versions/V2/LevelMetaV2.cs`
- `Assets/Plugins/BH.SDK/Versions/V2/Migrations/LevelMetaV2ToV3.cs`
- `Assets/Plugins/BH.SDK/Tests/DifficultyRulesTests.cs`
- a migration test beside the existing `LevelMetaV1ToV2` one (grep `LevelMetaV1ToV2` under `Tests/`
  and follow that file)
- `Assets/Code/GameEditor/Operations/OpMetaLevelDifficulty.cs`
- `Assets/Code/Services/Shared/Levels/DifficultyIcon.cs`
- `Assets/Art/Sprites/Vector/Difficulty/difficulty-<tier>.svg`, 10 files (`difficulty-auto.svg` ...
  `difficulty-singularity.svg`)
- `Docs/Plans/LEVEL_DIFFICULTY_ICONS.png` - the contact sheet the author grades, deleted on acceptance

Modified:

- `Assets/Plugins/BH.SDK/Versions/ModelGenerations.cs`
- `Assets/Plugins/BH.SDK/Models/LevelMeta.cs`, `Models/Names.cs`, `Models/CLAUDE.md`
- `Assets/Plugins/BH.SDK/Docs/RESOURCE_META.md`
- `Assets/Code/Services/Shared/Levels/LevelFacts.cs`, `LevelBrowserView.cs`
- `Assets/Code/Services/Menu/Views/LevelView.cs`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/LevelMetadataView.cs`
- `Assets/UI Toolkit/UXML/Editor/LevelSettingsScreen.uxml`, `Levels/LevelView.uxml`,
  `Utils/LevelPreview.uxml`, the browser cell's uxml (the one `LevelBrowserView.cs:511` binds), and
  the stylesheet `.claude/rules/ui-toolkit.md` assigns the icon classes to
- `DocsPublic/game/*.yaml` (every language) and their `*-glossary.md`; `DocsPublic/values.yaml`;
  the `DocsPublic/en|ru` pages listed in step 12

## Steps

### SDK

1. **Rules.** `DifficultyTier : byte` as in the table (`Undefined = 0` ... `Singularity = 10`).
   `DifficultyRules` (static): `Undefined = 0`, `Auto = 1`, `ScaleMax = 10`, and
   `static DifficultyTier Read(int value)` - `<= 0` is `Undefined`, `>= ScaleMax` is `Singularity`,
   otherwise `(DifficultyTier)value`. XML docs one line each; the "above 10 is kept, read as 10" fact
   is one `//` line above `Read`.
   *Check*: `dotnet build` on `BH.SDK.csproj` (headless, no Unity needed).
2. **Bump.** `ModelGenerations`: add `V3_LevelDifficulty = 3`, move `Current` onto it. Freeze the
   CURRENT `LevelMeta` shape as `Versions/V2/LevelMetaV2.cs` with
   `[ModelGeneration(ModelDomains.LevelMeta, ModelGenerations.V2_SimplifyEntrance)]`, conventions from
   `Versions/V1/LevelMetaV1.cs`; read `Versions/README.md` first.
   **Before this step**: check whether a gv carrying `V2_SimplifyEntrance` has reached a player
   (`CHANGELOG.md`, the git tags). If it has NOT, `VERSION-BUMP.md` allows `LevelMeta` to join the
   unshipped generation instead - **stop and ask the author** which; do not decide it.
3. **Field.** In `LevelMeta`, appended last, no `Rule*` attribute (every int is legal):
   `[JsonProperty(Names.Difficulty)] public int LevelDifficulty { get; set; }`, summary: "How hard the
   level is; zero or less when not rated. Set by the author, overwritten by a moderator - one value
   either way." Default `DifficultyRules.Undefined` in both constructors. Raise the class attribute to
   `ModelGenerations.V3_LevelDifficulty`. Reuse `Names.Difficulty` (`"difficulty"`, already serving
   `LevelStatistics.Difficulty`; one per file, so the full word is right per `Docs/NAMING.md`) and
   extend its `<summary>` to name both members.
4. **Migrator** `LevelMetaV2ToV3 : ModelMigration<LevelMetaV2, LevelMeta>`: every member carried as it
   is, `LevelDifficulty = DifficultyRules.Undefined`. One comment line: undefined, never a guess - a
   migrator cannot judge a level.
5. **Tests** (rule 8 attributes; `Tests/Metadata.cs` exists):
   - `DifficultyRulesTests`: `Read` of `int.MinValue, -1, 0` is `Undefined`; `1` is `Auto`; `2..9` map
     to their tiers in order; `10, 11, 47, int.MaxValue` are `Singularity`; every `DifficultyTier`
     value except `Undefined` equals the stored number it is read from.
   - migration: a generation-2 `metadata.json` (built with `MockData`, envelope `g = 2`) reads as a
     `LevelMeta` with `LevelDifficulty == 0` and every other member equal.
   - round trip JSON and `.blob` with `LevelDifficulty = 47` and `= -3`: both come back unchanged.
6. **Docs (SDK)**: `Docs/RESOURCE_META.md` gets a "Difficulty" section beside the age rating - one
   value, moderator overwrites; every int legal; `<= 0` undefined; above `ScaleMax` kept and read as
   the top tier; the tier names are the client's, the format holds only the number.
   `Models/CLAUDE.md`'s Meta line gains "difficulty is one unclamped int on `LevelMeta`, read through
   `DifficultyRules.Read`".
7. **Re-bake / re-save** per `VERSION-BUMP.md` step 6 - Editor actions: **ask the author** before
   running `BuiltinLevelBaker` or re-saving the BotCorpus.

### Game

8. **Draw the icons**: the ten SVGs from "The icons", by hand-written SVG paths, following every
   style rule there. Then:
   - render all ten into one contact sheet, `Docs/Plans/LEVEL_DIFFICULTY_ICONS.png`, in tier order,
     each at `64px` and again at `24px`, on a dark and on a light ground (any SVG rasterizer from the
     scratchpad - `cairosvg`, `resvg`, Inkscape CLI); this sheet is what the author grades;
   - force-reimport the `.svg` files in Unity (an icon reads back null until the svg itself is
     reimported) - an Editor mutation, **ask first**.
9. **`DifficultyIcon`** (`Services/Shared/Levels/`): a `VisualElement`, `[UxmlElement]`, with
   `int Value { set; }` that swaps one class `difficulty-icon--<tier>` (remove the previous one - cells
   are pooled) and sets `display: none` when `Read` gives `Undefined`. USS: `.difficulty-icon` sizing
   plus one `background-image` rule per tier; placement per `.claude/rules/ui-toolkit.md`.
10. **Show it** where the age rating shows:
    - `LevelFacts`: carry `int Difficulty` from `meta.LevelDifficulty`.
    - browser cell: the icon on the cover's corner, NOT in the type slot (one line of text, no room).
    - `Menu/Views/LevelView` + `LevelView.uxml`: icon beside `age-rating`, then the tier name from
      `EnumKeys.Key(DifficultyRules.Read(value))`. The raw number is never shown to the player.
    - `LevelPreview.uxml`: icon only.
11. **Edit it**: `LevelSettingsScreen.uxml`, next to `metadata-level-age-rating`, a `DropdownField`
    `metadata-level-difficulty` bound by `LocalizedEnumDropdown<DifficultyTier>` (all eleven entries,
    `Undefined` first), with a live `DifficultyIcon` beside it. Show `Read(meta.LevelDifficulty)`, so a
    stored `47` shows `Singularity`. On change, mirroring `OnAgeRatingChanged`: if the picked tier
    equals `Read` of the stored value, do nothing (this is what keeps a stored `47` from collapsing to
    `10`); otherwise write `(int)tier` through `OpMetaLevelDifficulty`
    (`UpdateValueOperation<int>`, `OperationNameKey => "op_meta_level-difficulty"`).
12. **Strings**, through the `localization-sync` skill after reading `Assets/Addressables/CLAUDE.md`:
    the eleven `enum_difficulty-tier_<tier>` keys (`undefined` reads "Not rated", the rest per the
    table), `settings_level-settings_difficulty` ("Difficulty"), `op_meta_level-difficulty`
    ("Meta Level Difficulty"), in EVERY `DocsPublic/game/*.yaml` (en, ru, zh, ja, ko, es, de, fr, pt;
    `zh-Hant` is generated), each language's choice recorded in its `*-glossary.md`.
13. **Public docs** per `DocsPublic/CLAUDE.md`, en and ru: the field in
    `docs/2_editor/7_reference/2_metadata-and-sharing.md` and `10_level-settings.md`; the tier table
    with icons in `docs/1_game/2_playing-levels.md`, saying the scale ends at Singularity for now and
    grows later. `ScaleMax` goes to `DocsPublic/values.yaml` as `difficulty.scale-max`; pages write
    `{{v:difficulty.scale-max}}`.

## Verification

- `dotnet test` on the SDK: the new cases green, total up by their count.
- `run_tests(mode: "EditMode", test_names: ["BH.SDK.Tests.ModelGenerationsTests",
  "BH.SDK.Tests.VersionedTypeRegistryTests", "BH.SDK.Tests.EnvelopeShapeTests"])` - green.
- Pinpoint assemblies (`Docs/TESTING.md`) for `BH.SDK.Tests` and `GameEditor.Tests`; then
  `run_tests(assembly_names: ["BH.SDK.Tests", "Core.Tests"], category_names: ["5_extreme"])` as
  `VERSION-BUMP.md` requires for a format change.
- The localization lock tests the `localization-sync` skill names - green.
- By hand (the author): open a level saved before this change - it opens, the dropdown says
  "Not rated", no icon anywhere. Pick Auto, then Inferno: icon and name change live, undo restores.
  Save, back to the menu: the browser cell's corner and the level view show the same icon. Hand-edit
  a `metadata.json` to `"difficulty": 47`: it shows Singularity everywhere; open the editor, change
  the level's NAME only, save - the file still says `47`.
- **The author grades the icons** from `Docs/Plans/LEVEL_DIFFICULTY_ICONS.png` and in the running
  game. Every icon sent back is redrawn, the sheet re-rendered, and graded again. The plan takes
  `_COMPLETED` only after the author accepts the whole set; the contact sheet is deleted then (the
  icons themselves are the record).

## Execution record (2026-10-15)

Executed and verified. The author accepted the icon set on 2026-10-15 after one review round; the
contact sheet was deleted then, and the SVGs under `Assets/Art/Sprites/Vector/Difficulty/` are the record.

- **Step 2 was decided by the author**: `V3_ImproveAppearance` had not shipped (gv 1.2.0 carries
  `V2_SimplifyEntrance`), so `LevelMeta` JOINED generation 3 instead of taking a new
  `V3_LevelDifficulty`. Snapshot `LevelMetaV2` and `LevelMetaV2ToV3` exist as planned;
  `LevelMetaV1ToV2` now produces `LevelMetaV2` (the chain is keyed by the source type).
- Corrections absorbed: the browser cell has no uxml - `SearchCell` is built in C#; `LevelPreview.uxml`
  is bound by no code today, the icon there is inert; `LevelSnapshotUtils.Apply` also copies the
  difficulty.
- **The author's first review changed two placements.** The browser icon moved off the cover into the
  facts line (`SearchCell.SetTypeIcon`, before the length): a logo is never covered. The editor field
  is no longer a `DropdownField` (its popup cannot draw a picture per row) but a large icon plus a
  button reading `<stored number> · <tier>`, opening the shared `ContextMenuView` with one row per
  tier, number and icon. Every icon was drawn larger.
- Pins that moved with the format: `LevelArchiveAiContextTests` archive hashes, `RawVersionUtilsTests`
  (`LevelMeta` is `v3`), the generation assert in `LevelMetaMigrationTests`.
- Step 7: `BuiltinLevelBaker.Sync` copies the author's persistentData working copies into the build,
  which is not a re-save; only `metadata.json` changed shape, so the three builtin and five corpus
  metadata files were re-saved in place through `SerializationService` (generation 3, unrated).
- Step 13 was written in every language (DocsPublic rule 4), not en and ru only; icons for the pages
  are `DocsPublic/assets/difficulty-<tier>.svg`, the same shapes filled grey.

## Out of scope

- **Scales past 10.** Their bands, names and icons are decided later, from real levels.
- **The moderation workflow**: who is a moderator, how a server overwrites and re-signs a level, any
  audit trail. The format holds one value; the server's own plan owns the rest.
- **Filtering and sorting the browser by difficulty** - a follow-up to
  `LEVEL_BROWSER_FILTERS_PLAN_COMPLETED.md`, its own plan.
- **A publish rule** asking for a difficulty: a `PublishProfile` change is its own bump.
- **Difficulty derived from play** (`DifficultyStatistics`, votes) - different data, different question.
