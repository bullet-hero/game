# Featured resource credit — the music line on the level card

**Status:** COMPLETED (opened and executed 2026-09-20). Taken from `Docs/Plans/FIXES_4_PLAN.md`,
Hard bucket, "Credit the authors of external resources, not only of levels". **Verification
outstanding:** the by-hand list at the end is undone - it needs Play mode and a level with an audio
resource.

Every step landed as written. Tests: **3110 passed, 0 failed, 98.8 s** (EditMode, `BH.SDK.Tests` +
`Core.Tests`, `1_very_easy` … `4_hard`), of which the 14 new cases are
`ResourceMetaFeaturedTests` (4) and `ResourceCreditUtilsTests` (10). The SDK half also runs headless:
`dotnet test Assets/Plugins/BulletHeroSDK/Tests/BH.SDK.Tests.csproj --filter
FullyQualifiedName~ResourceMetaFeaturedTests` reported 4 passed with no Unity involved.

Two notes on how it landed:

- **The minted string ids** are `level_credit_music` = 34453506580676608,
  `hint_menu_level-music` = 34453506610036736,
  `settings_level-settings_resource-meta-featured` = 34453506610036737. The last one is what the
  toggle's UXML binding carries.
- **The line uses a spaced hyphen**, not the em dash step 4 spelled - `Music: Title - Author`. An em
  dash is forbidden in every text this project ships (`kostya-churakov-style`), and the line is
  player-facing text like any other.
- **The Google Sheet has NOT been pushed.** The three keys and the guide paragraph are in
  `Strings.csv` and in the table; pushing them to the sheet is a `sheet_sync.py diff` + `push` away
  and was left for a session that can confirm the OAuth token is still alive.

## Goal

A level card (`LevelView`) states who made its MUSIC, on its own line beside the level's own authors,
read from `metadata.json` alone — and a resource record carries an explicit flag saying it is the one
worth naming there.

## Context

Attribution data is already complete: `ResourceMeta` (`Models/Meta/ResourceMeta.cs`) holds
`ResourceAuthors`, `ResourceTitle`, `ResourceUrl` and a license per user-defined resource, and
`ResourceMetaSync.Ensure` creates a record the moment a resource is imported. What is missing is
REACH: those authors appear only inside `LevelLicensesView`, a modal behind a button, mixed with
every licensing asset the game itself ships. A player deciding whether to play never sees the
musician's name; competitors state it on the card.

**The design question this plan answers is not "where", it is "which resource".** `metadata.json`
cannot know which track is the music — tracks live in `level.json` (`AudioLevel.Tracks`), and reading
the level to present it is exactly what the meta/level split exists to prevent (`LevelView.cs` header
comment). Picking "every `ResourceType.Audio` record" breaks on a level whose sfx are resources too.
So the record itself says so: a new boolean on `ResourceMeta`.

The flag is **generic on purpose** — any resource family can be featured — while the only consumer
this plan builds is the music line. Cover art, fonts and the browser card are separate items in
`FIXES_4_PLAN.md`.

**Rule 11 applies and is the reason this is cheap:** the format changes in place. No `VX_Y/`
snapshot, no migrator, **no `[ModelGeneration]` bump**. Its stated cost holds too — every
`metadata.json` written before this reads back with `featured = false`, silently. The single-audio
fallback in step 4 is what keeps those levels showing the line anyway.

**Do NOT run the `roslyn-rebuild` skill.** Nothing under `BulletHeroSDK/Roslyn/` is touched; the
model contract regenerates on an ordinary compile.

## Files

Created:

- `Assets/Plugins/BulletHeroSDK/Tests/ResourceMetaFeaturedTests.cs`
- `Assets/Code/Core/Utils/ResourceCreditUtils.cs`
- `Assets/Code/Core/Tests/ResourceCreditUtilsTests.cs`

Modified:

- `Assets/Plugins/BulletHeroSDK/Models/Names.cs`
- `Assets/Plugins/BulletHeroSDK/Models/Meta/ResourceMeta.cs`
- `Assets/Code/Core/Utils/CLAUDE.md`
- `Assets/Code/Services/Menu/Views/LevelView.cs`
- `Assets/Code/Services/Menu/CLAUDE.md`
- `Assets/UI Toolkit/UXML/Levels/LevelView.uxml`
- `Assets/UI Toolkit/UXML/Levels/LevelViewStyle.uss`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/ResourceMetaEditorView.cs`
- `Assets/UI Toolkit/UXML/Editor/LevelSettingsScreen.uxml`
- `Assets/Addressables/Strings/Strings.csv` (+ the two string-table assets, through the skill)
- `Docs/Plans/FIXES_4_PLAN.md`

## Steps

### 1. The key

`Names.cs`, beside `Authors`/`Credit` (around line 815 — the single-names block):

```csharp
/// <summary> ResourceMeta.ResourceFeatured. </summary>
public const string Featured = "featured";
```

`ResourceMeta` is a SINGLE model (`Docs/NAMING.md`) — a level holds a handful of records — so the key
is a full `snake_case` word, not an abbreviation.

**Check:** the constant exists and no other `Names` member already holds `"featured"`.

### 2. The member

`ResourceMeta.cs`. Declared **LAST**, after `ResourceAuthors` — the blob writes members in
declaration order and that order is append-only (`.claude/rules/sdk-format.md`). Inserting it
anywhere else silently reinterprets every trailing byte of an existing `.blob`.

```csharp
// WHICH RECORD A CARD NAMES, decided by the author rather than guessed by the client. Which track
// is "the music" is a fact of level.json, and a level's presentation may never open that file - so
// the record says it about itself. Generic rather than an audio-only field: cover art and a display
// font are the same question asked of another family, and a flag costs one key per record either way.

/// <summary> Whether this resource is worth naming on the level's card, not only inside the
/// full credits. False is ordinary - most records are paperwork, not a headline. </summary>
[JsonProperty(Names.Featured)]
public bool ResourceFeatured { get; set; }
```

Both constructors: the default one leaves it `false` explicitly (`ResourceFeatured = false;`, for
`Reset` parity with every other member there), and the full one takes
`bool resourceFeatured = false` as its LAST parameter, after `resourceHashes`.

**Check:** the project compiles; `ResourceMeta.Model.g.cs` under `obj~/generated/` regenerates with
`ResourceFeatured` present in `Copy`, `Reset`, `Equals`, `Write`/`Read` and `WriteJson`/`ReadJson`.

### 3. SDK tests

New `Assets/Plugins/BulletHeroSDK/Tests/ResourceMetaFeaturedTests.cs`, modelled on the neighbouring
`AuthorTests.cs` — which exists for the same reason (a field added after the model shipped) and
carries the same shape of case. Rule 8: `[Author(Metadata.Author.Vertoker)]`, `[Category(
Metadata.Category.Self)]` and a difficulty category on every method; `Metadata.cs` already exists in
that folder.

Four cases:

1. `Defaults_AreNotFeatured` — `new ResourceMeta().ResourceFeatured` is false.
2. `ConstructedWithoutTheFlag_IsNotFeatured` — the full constructor called the way every site called
   it before the field existed still compiles and yields false.
3. `RecordWrittenBeforeTheField_ReadsBackNotFeatured` — a JSON object with no `"featured"` key
   deserializes to false (mirror `AuthorTests`' own "written before the field" case for the JSON
   plumbing it uses).
4. `Featured_SurvivesAJsonRoundTrip` — true survives write→read.

**Check:** `run_tests(mode: "EditMode", test_names: ["BH.SDK.Tests.ResourceMetaFeaturedTests"])`
reports 4 passed. If the count is 0, the new `.cs` never joined its assembly — refresh Unity, wait
for the domain reload, and re-run before assuming anything else.

### 4. The selection, as pure code

New `Assets/Code/Core/Utils/ResourceCreditUtils.cs`, namespace `BH.Core.Utils`, `public static`.
Two entry points, split so the choice can be tested without a localization service:

```csharp
public static bool TryGetFeaturedMusic(LevelMeta meta, out ResourceMeta record)
```

1. The FIRST record with `ResourceType == ResourceType.Audio && ResourceFeatured` wins. First in list
   order, deterministically — two featured audio records is authored data, not an error, and the card
   has one line.
2. Otherwise, when the level holds **exactly one** Audio record at all, that one.
3. Otherwise false.

Rule 2 is what makes every level authored before this flag existed still name its musician; without
it the feature would be invisible until someone reopened each level and ticked a box.

```csharp
public static string BuildMusicLine(ResourceMeta record, LocalizationService localization,
    ILocalizedText text)
```

Returns, with `role = text.Get("level_credit_music")`:

- title and authors → `"{role}: {title} — {a1, a2}"`
- authors only → `"{role}: {a1, a2}"`
- title only → `"{role}: {title}"`
- neither → `string.Empty`

Names resolve through `localization.Resolve(author.Name)`; blank ones are skipped, exactly as
`LevelView.BuildAuthorsLine` already does. A null record returns empty. **Empty is the answer, not a
placeholder** — this screen hides a fact it does not have rather than writing "unknown" (see how the
cover is handled in `LevelView.ShowImpl`).

Add one mention of the new class to the `Utils/` inventory line in `Assets/Code/Core/Utils/CLAUDE.md`.

**Check:** the file compiles and references no `UnityEngine.UIElements` type.

### 5. Core tests

New `Assets/Code/Core/Tests/ResourceCreditUtilsTests.cs`, three attributes per case as above.
Minimum set:

- a featured Audio record is picked over an unfeatured one declared earlier;
- one Audio record and nothing featured → that record (the fallback);
- two Audio records and nothing featured → false;
- a featured TEXTURE record is never picked as music;
- the four `BuildMusicLine` shapes, including the empty one.

**Check:** `run_tests(mode: "EditMode", test_names: ["BH.Core.Tests.ResourceCreditUtilsTests"])`
passes.

### 6. The strings

Three new keys. Go through the `localization-sync` skill, and read `Assets/Addressables/CLAUDE.md`
first — it is the only authority on which of the three copies is edited and in what order.

| Key | English | Russian |
|---|---|---|
| `level_credit_music` | `Music` | `Музыка` |
| `hint_menu_level-music` | see below | see below |
| `settings_level-settings_resource-meta-featured` | `Show on the level card` | `Показывать на карточке уровня` |

`hint_menu_level-music` is a player-facing hint, so its text is written with the
`kostya-churakov-style` skill, not drafted flat. What it has to say: this line names the author of
the level's music as its own metadata records them, and the Credits button holds everything else.

Also extend the existing `guide_licensing_resource-meta` article by one sentence, in the same voice,
saying that a record can be marked to show on the card and that the music is what that is for.
Without it the new toggle is a control nothing explains.

**Check:** the three keys are present in `Strings.csv` AND resolve at runtime (a missing table entry
shows the key itself, which is the symptom to look for on the card in step 8).

### 7. The authoring control

`ResourceMetaEditorView` already edits a DRAFT copy and commits it on Apply — follow that shape
exactly, do not write into the live record.

- `LevelSettingsScreen.uxml`: a `ui:Toggle name="resource-meta-featured"` directly after the
  `resource-meta-url` field, with its label bound the way the neighbouring `Sources` / `Original
  Page` labels are — a `UnityEngine.Localization.LocalizedString` binding carrying the entry Id that
  the CSV import assigned to `settings_level-settings_resource-meta-featured` in step 6. Take the Id
  from the imported table, never invent one. `.claude/rules/ui-toolkit.md` decides where the
  declaration lands.
- `ResourceMetaEditorView.cs`: `_featured = Root.Q<Toggle>("resource-meta-featured");` in the
  constructor beside `_url`; `_featured.SetValueWithoutNotify(_draft.ResourceFeatured);` in `Open`
  beside the `_url` line; `_draft.ResourceFeatured = _featured.value;` in `OnApplyClicked` beside the
  `_draft.ResourceUrl` line.

**Check:** in the editor, opening a resource's record, ticking the box and pressing Apply leaves the
box ticked when the record is reopened; Cancel leaves it as it was.

### 8. The line on the card

- `LevelView.uxml`: a new `level-hero-row` between the authors row and `rating-container`, holding
  `<ui:Label name="music-line" class="text2 runtime-text level-music-line"/>` and a
  `HintTooltipButton key="hint_menu_level-music"` — same pair every other row in `hero-facts` is.
- `LevelViewStyle.uss`: `.level-music-line` copying `.level-authors-line` (grow/shrink, `min-width:
  0`, `white-space: nowrap`, `text-overflow: ellipsis`) at a smaller `font-size: 18px`. The
  hierarchy is the point: the level's own authors stay the loudest fact, the resource credit reads as
  a second line under it — merging the two visually is what `LevelAuthorsView` and `LevelLicensesView`
  were split apart to avoid.
- `LevelView.cs`: a `_musicLine` field and a `_musicContainer` (its row) beside `_authorsLine`; in
  `ShowImpl`, build the text through `ResourceCreditUtils` and **hide the whole row when it is
  empty** (`_musicContainer.style.display`), the way `_logo` is hidden; clear it in `HideImpl` along
  with the other labels and show the row again there so the next level starts from a known state.

**Check:** a level whose single audio record has an author shows the line; a level with no resource
records at all shows no empty row and no gap.

### 9. Close out

- `Docs/Plans/FIXES_4_PLAN.md`: tick the item and append
  `Done: Docs/Plans/FEATURED_RESOURCE_CREDIT_PLAN_COMPLETED.md.`, matching how the Paste and Autosave
  items are closed there.
- `Assets/Code/Services/Menu/CLAUDE.md`: extend the `Views/LevelView.cs` bullet with the music line —
  what it reads (a featured Audio `ResourceMeta`, falling back to a lone one), that it hides itself
  when empty, and that the full credits stay in the modal.
- Rename this file to `FEATURED_RESOURCE_CREDIT_PLAN_COMPLETED.md`.

Rule 2: do not commit. The author commits.

## Verification

Final run, Pinpoint assemblies (`Docs/TESTING.md`):

```
run_tests(mode: "EditMode",
  assembly_names: ["BH.SDK.Tests", "Core.Tests"],
  category_names: ["1_very_easy", "2_easy", "3_normal", "4_hard"])
```

Expected: no new failures against the pre-change baseline, and a total that has RISEN by the number
of cases steps 3 and 5 added. A total that did not move means the run used a stale assembly — refresh
Unity, wait for the domain reload, run again. A total that FELL means a `Write` overwrote an existing
file; check `git status` for `M` where `??` was expected.

With no Editor connected, the SDK half runs headless: `dotnet test` on
`Assets/Plugins/BulletHeroSDK/BH.SDK.csproj`. The `Core.Tests` half needs Unity.

By hand, in this order:

1. Editor → open any level → Level Settings → a user-defined audio resource → its metadata record →
   fill an author, tick **Show on the level card**, Apply, save the level.
2. Menu → Levels → that level. The hero shows `Music: <title> — <author>` under the level's authors,
   at a smaller size, with a working hint button beside it.
3. Open Credits: the same author is still listed there in full, with the url. The modal is unchanged.
4. Open a level with no resources at all: no music row, no blank gap where it would be.
5. Open a level with exactly one audio record and nothing ticked: the line appears anyway (the
   fallback), which is what makes every pre-existing level benefit.

## Out of scope

- **The browser card** (`LevelPreview.uxml`) and **the in-run splash** (`Services.Game`) — both are
  their own items in `FIXES_4_PLAN.md`. This plan touches the level card only.
- **Cover art, fonts and text resources.** The flag is generic and they may carry it; nothing reads
  it for them yet.
- **Afterbeat imports gain nothing here and need no work.** `ABMetaImporter` puts the artist in
  `LevelMeta.LevelAuthors` with `Credit = "Music"`, and that already shows on the authors line; the
  importer creates no audio resource at all, so there is no record to feature. Do not add a
  `Credit`-text heuristic to compensate — `Author.Credit` is a deliberately open, localizable
  vocabulary and matching on its words would fail the moment a level is authored in another language.
- **A validation rule about featured records.** Two featured audio records is legal authored data;
  the selection is documented as "first wins" instead. `GraphIssue` carries no repairs by design.
- **Re-saving `TestLevels/BotCorpus`.** Nothing there loses data: the missing key reads as false and
  the fallback covers the single-audio case.
