# Theme slot names, per-value random, and the two missing value views

**Executed and verified 2026-09-20.** Closes the last three Hard items of `Docs/FIXES_3.md`.

## Goal

A theme slot can carry an author-written name; a random vector or colour can roll **one** number for
the whole value instead of one per component; and the two value editors that never existed
(`Vector4ValueView`, `IntValueView`) exist, so `Vector4Rect.MinW`/`MaxW` and the whole `IInt` family
become reachable. The hand-built level `3a3c260c-…` still opens, plays and re-saves with nothing
lost.

## Context

`Docs/FIXES_3.md`'s Hard bucket says one plan per item, never merged. The author waived that here:
two of the three change the model, and the third is "fix the level after the model changes land", so
splitting them would have meant executing the level item twice or not at all.

Rule 11 governed throughout — no snapshot, no migrator, no `[ModelGeneration]` bump. That waiver is
safe here specifically: the new enum members are APPENDED, so no file written by any earlier build
can carry the new tags, and an unknown tag is the only thing the blob reader could choke on.

### Four decisions the author took, and what they cost

**Theme slot names are AUTHOR-EDITABLE, stored on the model** — not a fixed built-in table. The
deciding evidence was a conflict already in the repo: `ThemeData.cs`'s band comment describes Project
Arrhythmia's layout (fallback / GUI / background / players / objects / parallax / effects), while the
shipped `Assets/Settings/PresetsThemes/Colors.md` names the same 64 slots by HUE and ignores the
bands entirely. A static table would have been wrong for the one preset that ships.

**Per-value random is spelled as APPENDED ENUM MEMBERS**, not as the shared base with a flag the item
itself proposed. Both were measured. A flag costs one key on every random keyframe in every file, a
new field in every `*State`/`*KeyState` struct, and is meaningless on `FloatMinMax`/`IntMinMax`. New
enum members cost nothing on the wire and nothing in the structs — the existing
`value1`/`value2`/`additional` layout already holds exactly what a uniform variant needs — and the
project already uses that vocabulary: `IEffectColor`/`IEffectScale` distinguish `RandomUniform` from
`RandomPerComponent`.

**Scope: vectors `Rect`/`RectStep` and colours `MinMax`.** `RandomCircle` is excluded — one shared
roll ties radius to angle and collapses a disc to a spiral line, which reads as a bug rather than a
feature. Float and int are unchanged: a single component already draws exactly one number.

**Both UI gaps closed in the same pass**, at the author's call.

## What landed

### The format

- `ThemeData.ColorNames` — key `clrn`, a nullable `List<string>` of `ValueRules.ThemeCount`, declared
  LAST (blob is append-only), `[RuleOptional, RuleCollectionCount(ValueRules.ThemeCount)]`,
  constructed null in every constructor.
- `VectorType` gained `RandomLerp = 4`, `RandomLerpStep = 5`; `ColorType` gained `RandomLerp = 3`.
- Eight new `sealed` models beside their box siblings: `Vector2/3/4Lerp`, `Vector2/3/4LerpStep`,
  `Color3/4Lerp`, each holding a `From` point and a `To` point. **No shared base**, deliberately — `sealed`
  is the generator's only "can anything override this" signal, un-sealing `Vector2Rect` would make it
  a polymorphic family ROOT while it is already a family MEMBER, and `ModelUtils.PullFrom` between two
  siblings through a common base is the documented no-op trap.
- Five converters extended (`Vector2/3/4Converter`, `Color3Converter`, `ColorConverter`).

### The resolver, and the invariant it may not break

`StateValuesExtensions` gained the uniform cases in `GetFloat2/3/4` and both colour impls. The whole
feature is one line — `var t = key.Next(ChannelX)` drawn ONCE and lerped into every component.

**Every existing per-component form keeps the channels it had.** That is the one thing this area may
not change: the channel space is an argument to the hash, so moving a channel rerolls every level
already authored. `GetFloat2_RandomRect_ReadsTheSameChannelsAsBefore` pins it against a fixed
seed/layer/startFrame/track/frame.

Two shapes that look like oversights and are decisions:

- **The step form quantizes PER AXIS.** The shared roll picks the point on the diagonal, the grid
  decides where it lands. Quantizing the shared `t` instead would make one step mean a different
  distance on each axis.
- **`Color4X4` stays per-CORNER.** Each corner resolves at `channelOffset = corner * CornerStride`, so
  four corners authored with one identical uniform range still draw four colours. Collapsing them
  would flatten every gradient rect written that way — the exact defect `CornerStride` exists to
  prevent. `GetColor4X4` has a comment saying so and a test making it executable.

### Three defects found on the way, each real

1. **The generated `Copy`/`Update`/`Pull` could not survive a null value list.** `ModelEmitter` emitted
   `new List<T>(src.X)`, which throws on null. `ModelUtils.CopyValueList` is the null-safe form and the
   generator emits it now, which is what makes a nullable collection a usable state at all.
   `ModelUtils.ListEquals` also said two absent lists were unequal, so a model could not equal its own
   round trip.
2. **`RuleWalk`'s three `Descend*` threw on a null collection.** `[RuleOptional]` short-circuits
   `Check`, but the generated walk calls `DescendList`/`DescendDictionary`/`DescendArray` INSTEAD of
   `Check` rather than after it, so it never reached that guard. All three answer null now.
3. **The two JSON codecs disagreed on the CASE of the id-remap pair keys.** `ModelJsonEmitter` wrote
   and read `"K"`/`"V"` case-sensitively while `DictionaryAsPairListConverter` declared
   `Names.KeyShort`/`ValueShort` = `"k"`/`"v"` — and `Docs/NAMING.md` already lists `K` and `V` among
   the capitals found and fixed. Invisible because each path read back exactly what it wrote. The
   generator writes lowercase and reads either case now; `JsonParityTests` pins both halves.

### The editor

`ThemeEditorView` gained a slot-name field that materializes the list on the first name typed and
collapses an all-empty list back to null on Save. `ThemeRefSelectorView` shows the slot name beside
the index; `IThemeRefPicker` gained `TryGetSlotName` so `Color3/Color4ValueView` can put it on the
ThemeRef button (`12 - background`). Slot names are written by the theme edit that already existed —
one undo step for one save of one modal, no new operation type.

The four value views gained the uniform entries, reusing their existing panels. `Vector4ValueView`
and `IntValueView` were created, registered on `EditorSettings` and wired into `GeneratorFormBuilder`.

**Assets touched: `Assets/Settings/GameEditor/EditorSettings.asset`, two new object references**
(`_vector4ValueView`, `_intValueView`), written through the running Editor rather than as YAML.

39 localization rows were added and imported; the CSV import silently cleared `IsSmart` on four
pre-existing entries carrying `{0}`, which was detected and re-applied in the same pass.

### The level

**Nothing had to be fixed by hand, and that is the useful half of the result.** Every change is
additive, so `3a3c260c-…` loads unchanged — verified by deserializing it against this build: 282
objects, 238 placements, 4554 id-remap pairs, 1 theme, and a re-serialize/re-read round trip that
comes back `Equals`. Its capital pair keys (and the same in all five `TestLevels/BotCorpus` levels)
are read correctly by the fixed reader and normalise on the next ordinary save. `mg` was not bumped.

## Verification

| Run | Result |
|---|---|
| `dotnet test Assets/Plugins/BulletHeroSDK/Tests/BH.SDK.Tests.csproj` | **2198 passed, 0 failed** |
| `dotnet test Assets/Plugins/BulletHeroSDK/Roslyn/Tests~/BH.SDK.Roslyn.Tests.csproj` | **46 passed, 0 failed** |
| Unity EditMode, `Core.Tests` + `GameEditor.Tests` + `Services.GameEditor.Tests` | **2108 passed, 0 failed** |
| Unity EditMode, every project assembly minus `5_extreme` | **7645 passed, 0 failed** |
| The hand-built level, deserialized and round-tripped against this build | counts unchanged, `Equals` true |

Tests added: `ThemeColorNamesRuleTests` (6), `ThemeColorNamesOperationTests` (3),
`ValueViewTemplateCoverageTests` (3), `JsonParityTests` (2), `SerializationTests` (2 × 2 formats),
`StateValuesExtensionsTests` (10), `RawValueCodecTests` (1).

## What the author still has to check by hand

Everything below needs the running game, which is the author's to start.

- **Level Settings → Themes → edit a theme.** A name field sits under the colour index. Type a name,
  Save, reopen — it is there. `Ctrl+Z` puts the old one back. Clear every name, Save, reopen — the
  palette is unnamed again.
- **Inspector → any colour → ThemeRef.** The button reads `index - name` when the active theme names
  that slot, and the index alone when it does not. The picker shows the same name under its index.
- **Inspector → an object's position → the type dropdown.** Two new entries. Pick
  "Случ. в рамке, равномерно" with a range of `(0,0)..(1,10)` and scrub: the point must travel the
  rectangle's DIAGONAL, not its interior.
- **A generator form with an `IVector4` or `IInt` parameter** now draws a real editor instead of a
  placeholder.
- **Open `3a3c260c-…` and play it end to end.** It must look identical — nothing here touches the
  channels its 72 existing `RandomRect` values read. Saving it once normalises its pair keys.

## The correction that followed, and why it was the real design

They shipped first as `*Uniform` - the same RECT, rolled once instead of per axis. The author read
that back and rejected the framing, and the second reading is the one in the code now: the object is
a **segment** between two authored points, and the shared roll is what makes it one. Renaming it was
not cosmetic, because two things fell out of the box framing that nobody had noticed:

- **`RulePropertyOrder` was on all eight.** Its `Fix` SWAPS the pair, so a segment running downwards
  (x up, y down) was quietly straightened back into an ascending one - the exact shape a correlated
  value exists for. The rule is off those eight models now, and each says in a comment why.
- **The step form clamped against `(from, to)` as authored.** `math.clamp` with a low above its high
  answers that low for every input, so a descending axis would have been pinned to its start. It
  clamps against the ordered pair now.

`RuleIVector2Ordered` also got STRICTER-and-looser at once: a rect has to compare its highest X
against its lowest Y, because the axes are independent, while a segment's components are both linear
in one roll, so checking the two ends is the complete condition rather than an approximation of it.
A segment whose axis spans overlap now passes where the rect with the same numbers must fail.

`FromX`/`ToX` reuse the `minx`/`maxx` KEYS: a key belongs to a slot in the file, the two models can
never coexist in one value, and renaming keys would have cost bytes for nothing.

### What the editor shows for it

A segment has its own panel rather than borrowing the rect's, since "min" and "max" read as an error
the moment nothing orders them - `panel-randomlerp` / `panel-randomlerpstep` per vector view, 39 new
localized labels harvested with `Tools/Localization/Harvest UXML`. The two colour views SHARE the
min/max panel and move its two captions instead: duplicating it would have duplicated two colour
wheels to relabel them, and the captions are rewritten on every refresh because they also carry a
localized binding for the box wording.

Every value field also grew a `?` beside its Type dropdown (`hint_editor_value-type-vector` /
`-color` / `-number`), which is what finally states in the product what each mode does - including
that a random value is addressed rather than drawn.

## Out of scope

- `Core/Models/ThemeMatrix.cs` gains nothing — it is an unmanaged fixed buffer Burst reads every
  frame, and a name is managed data no job reads.
- Game-defined theme presets carry no slot names: `ThemeMatrixPresetScriptable` holds a
  `SerializableGuid` and a `float4[]` and no `ThemeData`, so there is nowhere for one to live.
- The Afterbeat importer seeds no names. `Colors.md`, `ABThemeMap.cs` and the band comment are
  unchanged. The EXPORTER did gain the uniform variants, so a uniform range exports to its midpoint
  like its per-component sibling instead of falling to the default arm and losing the value.
- No per-entry string-length rule on `ColorNames` — no such rule attribute exists and `RuleStringMax`
  on a collection throws rather than reporting. The bound lives on the `TextField`.
- No segment sibling for `RandomCircle`, `FloatType` or `IntType`.
- **Partial correlation is not expressible** - one axis independent while the others share a roll. A
  degenerate range pins an axis, which is not the same thing. Doing it properly means a channel index
  per axis, i.e. a key per axis in the file, and it was not worth that.
- No migration, no snapshot, no generation bump.
