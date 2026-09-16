# Naming audit: JSON keys and the members behind them

> **Status:** built and shipped; recorded 2026-09-08. The standing policy it produced is
> `Docs/NAMING.md` - read that one before naming a key.

The design record for the one deliberate break of the on-disk key names. It exists because the
format's keys were never audited as a **set** — each was chosen where it was written, against the
model it sat on, and the drift only becomes visible when all of them are listed side by side.

**This is the history. The standing policy is `Docs/NAMING.md`** — read that one before naming or
renaming a key; this file is why it says what it says.

It took three passes, and the second and third are where the useful thinking is:

1. **By frequency** — a measured threshold, the misspellings and the capitals.
2. **By class** — SINGLE vs MULTIPLE, which replaced the threshold with a rule a person can apply
   without a profiler, and then took the underscores out of the MULTIPLE half.
3. **By absence** — teaching the format to say "this is not here" cheaply, which is what the first
   two passes made necessary and possible.

## How this was measured

Nothing here is an impression. `Models/Names.cs` holds ~950 `const string`s, and every
`[JsonProperty]` in the SDK resolves to one of them; that mapping was extracted mechanically (209
models, 853 attribute sites, 573 distinct keys) and joined against a **key-frequency count over the
real corpus** — `TestLevels/BotCorpus`, volcano (16.5 MB, 1 365 856 keys) plus weathergirl (3.4 MB,
267 554 keys).

Two facts from that measurement shape everything below:

- **Keys are 9.82 MB of the corpus' 18.93 MB — 52% of a level file is property names.** Every
  argument about size in this document is an argument about that half.
- **`.blob` is positional.** `ModelBlobEmitter` writes no names at all, so key length costs exactly
  nothing there. Renaming is a `.json`-only trade, and `.json` is the format the longevity promise
  is about (see the root CLAUDE.md) — which is why it is worth spending a break on.

## The rules this was audited against

1. JSON puts **readability above size** — except where rule 4 overrides it, which the author
   settled explicitly: at the top of the frequency distribution, size wins.
2. `snake_case` always, one word where a word will do.
3. An abbreviation must carry a readable meaning, unless rule 4 forces it shorter.
4. **The more objects there are, the shorter the name** — down to one or two letters.

Rules 1 and 4 collide head-on at the top of the distribution, and the resolution is a **frequency
threshold**, not a judgment per key: a key appearing more than ~10 000 times in a real level is
compressed to 1-3 characters; everything else is spelled out. That is what makes the answer
reproducible instead of a matter of taste, and it is why the frequency column below is load-bearing.

## Scope of the break

**One break, not a staged one**, and **no migration for it** — root `CLAUDE.md` Rule 11: the game is
in development, nothing on anyone's disk is worth preserving, so the format changes in place and no
`[DataVersion]` moves. Every domain stays exactly where it was (`UserSettings` 2.0,
`PostProcessingEvents` 1.1, everything else 1.0). Those two-part numbers are what the format used at
the time; a generation is one integer now (`[ModelGeneration]`,
`Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`), and every domain reads generation 1.

That decision is worth recording with its alternative, because the alternative was built and then
thrown away. **A versioned snapshot cannot express a rename below a root**: a snapshot restates
the ROOT's own properties and types everything beneath it with the CURRENT class (`Versions/
README.md` states that as a rule), so a renamed key on `RectObject` or `Keyframe` — neither of which
is a root — would be read by the current reader, find nothing and fall back to a default. Carrying
this properly therefore meant a key-rewrite pass over the payload plus a version bump on all twenty
domains, which is a second description of the format to keep in step. Not worth it before there are
players; mandatory after.

**The cost is real and silent**, so it is stated rather than discovered: a level, `settings.json` or
statistics file written before this pass reads back with defaults wherever a key moved — nothing
throws. `TestLevels/BotCorpus` is exactly such content and has to be regenerated.

Out of scope, and deliberately: `Interop/AfterBeat/ABNames.cs` (184 sites) mirrors another game's
format and is not ours to name, and the `Versions/V0_0` snapshots must never track current naming —
that is the whole point of a snapshot, and it is why they still spell their placeholder keys the way
their own generation did.

`Versions/V1_0/` went with the same decision: it held the only two real snapshots this repo had, and
both existed to migrate versions that no longer exist. Every domain reads `(1, 0)` again.

## What the author settled

Four conventions, each applied everywhere rather than case by case:

- **`src` everywhere** — `Resource.Sources` wrote `src` while `ResourceMeta` and `PublishProfile`
  wrote `sources`, for one concept.
- **`fps` everywhere** — `fps`, `fps_target`, `fps_fixed`; the members follow (`LevelSettings.Fps`,
  `FpsTarget`, `FpsFixed`).
- **min/max is always a PREFIX** — `min_anc`/`max_anc`, `min_start_velocity`, `minor_radius`,
  matching the `min_aspect`/`min_size`/`minx` already there.
- **`cursor_` leads its own keys** — `cursor_hide_abs`, not `hide_cursor_abs`.
- **The member is right where the key says something DIFFERENT** (a wrong number, a dropped word,
  another term). Deliberate rule-4 abbreviations and the singular key on a plural keyframe track
  (`pos` ← `Positions`) are not disagreements and stay.
- `anchor` became the atom **`anc`** everywhere it appears.

---

> **The six Tiers below record the FIRST pass and are not the current state.** Several of their
> decisions were superseded — the frequency threshold by the SINGLE/MULTIPLE rule, and a number of
> the spellings by the two passes after it (`crv_mstr` is `crvmstr`, `intensity` is `intns`). They
> are kept because the reasoning is what the later passes were argued against. For what a key looks
> like today, read `Docs/NAMING.md`.

## Tier 0 — defects

These are not naming preferences. Each is wrong on its own terms and would be fixed with or without
the rest of this document.

| What | Where | Why |
|---|---|---|
| `Angular = "aglular"` | `Names.cs:156`; keys `aglular_velocity_min` / `_max` on `EffectObjectForces` | misspelling baked into the on-disk format |
| `Tilling = "tilling"` + `UVKey.Tilling` | `Names.cs:248`, `UVKey.cs`, 9 further sites in `Assets/Code` | misspelling of `tiling`, in the key **and** the C# member |
| `Subling = "sbl"`, `SublingIndex = "sbl_index"` | `Names.cs:236,867` | misspelling of `sibling`, and referenced by nothing — delete rather than fix |
| `Logo = "Logo"` | `LevelMeta.LevelLogo` | the only capitalised whole-word key in the format |
| `K` / `V` | `DictionaryAsPairListConverter.cs:17-18` | capitals, no `[JsonProperty]`, bypasses `Names` entirely — **5 578 occurrences in weathergirl alone** |
| `clr_B` `clr_T` `clr_L` `clr_R` `clr_BL` `clr_BR` `clr_TL` `clr_TR` | `Color4X4Key`, `ColorVerticalKey`, `ColorHorizontalKey` (`Alignment* = "B"/"TL"/…`) | capitals inside otherwise-lowercase keys |
| `EffectObjectCore.Loop` serialised as `"local"` | its own doc comment calls the key legacy | the key states a meaning the field does not have |

## Tier 1 — frequency (rule 4)

Compressions, ordered by measured saving over volcano + weathergirl. `e` is free (`EndShort` is
declared and used nowhere); `a`, `l` are likewise already declared (`ActiveShort`, `LayerShort`) and
`LayerShort` has never been used, so `RectObject` spells out what a constant already abbreviates.

| now | proposed | occurrences | saved |
|---|---|---:|---:|
| `ease` | `e` | 216 156 | 633 KB |
| `vec2` / `vec3` / `vec4` | `v` | 114 581 | 336 KB |
| `texture_res_id` | `tid` | 18 540 | 199 KB |
| `theme_idx` | `ti` | 25 112 | 172 KB |
| `anchor_min` / `anchor_max` | `amin` / `amax` | 24 705 ×2 | 290 KB |
| `flt` / `int` / `bool` | `v` | 61 802 | 121 KB |
| `active` | `a` | 24 707 | 121 KB |
| `clr` | `c` | 58 786 | 115 KB |
| `layer` | `l` | 24 705 | 97 KB |
| `pivot` | `pv` | 24 708 | 72 KB |
| `shader` | `sh` | 18 276 | 71 KB |
| `in_t` `out_t` `in_w` `out_w` | `it` `ot` `iw` `ow` | 3 347 ×4 | 33 KB |
| `h_alignment` / `v_alignment` | `ha` / `va` | 1 051 ×2 | 18 KB |
| `font_res_id` / `effect_id` / `prefab_id` | `fid` / `eid` / `pfid` | small | 17 KB |

**Total: 2.26 MB of 18.93 MB — 11.9% of a level file**, and 23% of the bytes its keys occupy.

Two notes on the collapse of `flt`/`int`/`bool`/`vec2`/`vec3`/`vec4` into one `v`:

- It is **safe by construction**. A keyframe's concrete type comes from the declaring track's static
  type (`RectObject.Rotations` is `List<FloatKey>`), never from which key is present; the
  polymorphic values inside are tagged positionally (`"rot":[{"flt":[0,{"v":0.0}],…`, the `0` being
  the type tag). No reader infers a type from a property name.
- It costs the self-documenting payload type, which the tag already carries. That is the readability
  rule 1 protects, and it is the one place the author has ruled size wins.

What is deliberately **not** compressed: `name` (25 179) is human content, and `f` / `x` / `y` / `r`
/ `g` / `b` / `sp` / `id` / `pid` / `shid` / `cid` are already at the floor.

## Tier 2 — glued words (rule 2)

Split where the split reads better; leave the settled technical terms alone, and keep the
coordinate atoms glued because splitting them costs 146 KB on the corpus for nothing.

**Split:** `fontsize` → `fsize`, `wordwrap` → `wrap`, `drymix`/`wetmix` → `dry_mix`/`wet_mix` (the
same model already carries `dry_level` and `mix_level`), `decay_hfratio` → `decay_hf`,
`roomhf`/`roomlf` → `room_hf`/`room_lf`, `hfref`/`lfref` → `hf_ref`/`lf_ref`.

**Keep glued:** `minx` `miny` `minz` `minw` `maxx` `maxy` `maxz` `maxw` (36 479 ×4), `minr` `ming`
`minb` `mina` and their `max*` twins — coordinate/channel atoms, read as units.

**Keep as domain terms:** `highpass`, `lowpass`, `fftsize`, `parameq`, `pitchshifter`,
`postprocessing`, `makeup_gain` — these are the spellings the audio APIs use, and inventing a
project-local variant of a term an author will look up elsewhere is worse than the glue.

## Tier 3 — abbreviations (rules 3 + 4)

The decision here is **compress everywhere, and fix the ones that read as a different word**. The
post-processing settings singleton keeps its three-letter keys — uniformity with the keyframe side
beats the handful of bytes a settings file spends — but three abbreviations currently name something
they are not:

| now | reads as | proposed |
|---|---|---|
| `rnd` (`VignetteKey.Rounded`) | random | `rou` |
| `tmp` (`WhiteBalanceKey.Temperature`) | temporary | `tem` |
| `smt` (`VignetteKey.Smoothness`) | nothing | `smo` |

Left as they are, now consistent with the settings side: `shw` `mtn` `hlt` (shadows / midtones /
highlights), `blm` `chr` `vgn` `lns` `grn` `mbr` `ccv` `lgg` `smh` `wbl` `agl` `dgl`, `wm` `tm`,
`iface`, `aa`, `f_dur`, `sens`, `abs` / `rel`, `vts` / `idxs`.

## Tier 4 — one meaning, two spellings

Every row is the same concept written two ways in two models. Each needs one answer, applied both
places.

- `src` (`Resource.Sources`) vs `sources` (`ResourceMeta.Sources`, `PublishProfile.Sources`)
- `fps` (`LevelSettings.Framerate`) vs `framerate_target` / `fixed_framerate`
- min/max ordering, four conventions in one format: `min_aspect` (prefix), `anchor_min` (suffix),
  `minx` (glued), `radius_major` (suffix), `top_radius` (prefix)
- `h_alignment` / `v_alignment` vs `horizontal_shake` / `vertical_jump`
- the value payload: `flt` `int` `bool` `vec2` `clr` (keyframes) vs `v` (`FloatValue`, `IntValue`,
  `StringValue`, `Alignment`) — resolved by Tier 1, which merges both into `v`
- word order: `cursor_visible` / `cursor_recenter` vs `hide_cursor_abs` / `hide_cursor_rel`
- the dropped preposition: `open_menu_on_lose` keeps "on", `dash_double_click` and
  `calibrate_start` drop it
- the dropped "by": `deaths_bucket`, `deaths_checkpoints` vs `deaths_before_checkpoints`

## Tier 5 — key disagrees with its member

Neither side is authoritative here; each pair needs the two brought into line.

| key | member |
|---|---|
| `checkpoints_restarts` | `CheckpointRestarts` |
| `deaths_before_checkpoints` | `DeathsBeforeCheckpoint` |
| `clears_streaks` / `max_clears_streaks` | `CurrentClearStreak` / `LongestClearStreak` |
| `level_created` / `level_deleted` | `LevelsCreated` / `LevelsDeleted` |
| `max_played_level` / `last_played_level` | `MostPlayedLevelId` / `LastPlayedLevelId` (the `_id` is lost) |
| `sca_x` / `sca_y` | `ScaleA` / `ScaleB` |
| `max_*` in keys | `Longest*` / `Most*` in members |

## Tier 6 — C# names, no format impact

- `ColorCurveses`, `ShadowsMidtonesHighlightses` (double plural), `Visibles`
- acronym casing, three conventions: `Msaa` `Hdr` `Bpm` vs `UI` `VSync` vs `FFTSize` `RoomHF`
  `ParamEQ` `PickInvisibleAABB`
- redundant type prefixes inside their own class: `LevelMeta.LevelName` / `LevelDescription` /
  `LevelLogo` / `LevelVersion` / `LevelLicense` / `LevelAuthors` / `LevelAgeRating` /
  `LevelContentDescriptors` / `LevelTags` / `LevelDuration`; `ResourceMeta.ResourceTitle` and its
  siblings; `CustomLicense.LicenseName` / `LicenseUrl` / `LicenseText`
- `Assets/Code/Core/Models/Levels/BuiltinLevelIndex.cs` is the only place in the project with
  literal `[JsonProperty("…")]` outside `Names`, and its `MetaFormat` → `"meta"` /
  `LevelFormat` → `"level"` name the file rather than the format the field holds

## Execution notes

- `Names.cs` is the single edit point for nearly all of this, but **not all**: `Modification` has a
  hand-written converter (`WritePropertyName(Names.Key)`, `case Names.Key:`) and
  `DictionaryAsPairListConverter` names its pair fields in C#, so both need real code edits.
- Every touched aggregate root needs its `VX_Y` snapshot and migrator per `Versions/README.md`;
  `PostProcessingEvents` (1.1) is the precedent that this has been done before.
- The `.json` acceptance test is the corpus: read → write → `Level.Equals`-identical, and the
  migrator path exercised from the pre-rename files kept for it.

## The second pass: single vs multiple

The first pass compressed by MEASURED FREQUENCY. The author's follow-up replaced that with a rule a
person can apply without a profiler, and it is now the standing policy in **`Docs/NAMING.md`**:

> **A key's length is a function of how many of them a level can contain, and of nothing else.**
> One instance per file - spell it out. Thousands - abbreviate to the Linux-command register.

That is a stronger rule than the threshold it replaces, because it answers a key that does not exist
yet. It also reclassified whole neighbourhoods the frequency count had left alone: the twelve
post-processing key types, the eleven audio effects and their parameters, and the particle system are
all MULTIPLE, and all of them were still spelling `intensity`, `multiplier`, `pitchshifter`,
`particle_count` in full. 124 more constants moved.

**Which class an atom belongs to was computed, not guessed.** Every `Names` constant was joined
against the models that carry it: 252 are owned only by MULTIPLE models and could be shortened in
place, 311 only by SINGLE ones and were left alone, and **25 are shared by both**. Those 25 are the
whole reason the pass needed care — compressing `Active` for a track would have turned a settings
key into `a_default` — so each of them grew a short variant that only the numerous model points at
(`Active`/`ActiveShort`, `Mode`/`ModeShort`, `Type`/`TypeShort`, `Render`/`RenderShort`,
`Loop`/`LoopShort`, `Level`/`LevelShort`, `Threshold`/`ThresholdShort`, `Pitch`/`PitchShort`).

**A MULTIPLE key then lost its underscores too**, in a third round: `crv_mstr` -> `crvmstr`,
`clr_bl` -> `clrbl`, `sca_a` -> `scaa`, `min_asp` -> `minasp`, `lift_clr` -> `liftclr`. 41
constants. The separator is a reading aid and nobody reads these by eye, and what it buys is worth
more than the byte: **an underscore in a key now means "a human is meant to read this one"**, so the
two classes are distinguishable at a glance inside the file itself. A SINGLE key keeps every one of
its underscores for exactly that reason.

Two defects fell out of applying it, both of the same kind and neither visible to the first audit,
which read `[JsonProperty]` attributes:

- **`Resource.Type` had no attribute at all**, so it was serialized under its C# name and wrote
  `"Type"` - a capital - into every resource of every level. `MemberSerialization.OptIn` does not
  filter here (the contract resolver sets it after the property list is built), so a member with no
  attribute silently joins the format. Every serialized member now declares its key.
- **`IJsonModel.WriteEnvelope`/`ReadEnveloped` hard-coded `"version"` and `"value"`**, so the
  generated codec kept writing the old envelope while `VersionedEnvelopeConverter` wrote the new one.
  Both now read `Names`.

## The third pass: null, and the key that is not written at all

Compressing the names raised the question they could not answer. The format had **no affordable way
to say "this is not here"**, so it said it with values: a sentinel per case, and where no sentinel
existed, a default object written out in full.

`LevelTrackEffects` was the worst of it and the reason this pass happened. Eleven DSP effects, one
slot each, all always present, with `MixLevel = -80 dB` standing in for "off" — **806 bytes per
track of pure default**, in every track of every level, whether or not one effect was in use. The
sentinel had to be invented, which is the smell the policy now names.

### Null is cheap only if an absent key costs nothing

So the generated writer learnt to omit a null sub-model **whole, name included** — writing
`"crvmstr":null` eight times per `ColorCurves` keyframe had made the third state cost more than the
sentinel it was meant to replace. Three decisions shape it:

- **Only sub-models are skipped, never collections.** An empty list and a missing one are different
  states the blob codec keeps apart (`BlobFormat`'s own header says so), and dropping a null list
  would make JSON the one format that cannot say which it had.
- **The reflective path had to learn the same rule**, or `JsonParityTests` — which compares the two
  writers byte for byte — would have failed. The test is "the member's type is an `IModel<T>`",
  which is exactly what the generator calls a Model or a PolymorphicModel: every concrete model
  implements it and so does every polymorphic value interface, while `List<T>` and `Dictionary<,>`
  do not. One rule, expressed twice, in the only two places that write JSON.
- **A member that may be null must be CONSTRUCTED null.** Absent reads back as whatever the
  constructor left, so a nullable member with a non-null default cannot round-trip its null. That is
  a design constraint on the model, not an implementation detail of the writer.

### What null is for, and what it is not

The criterion the pass settled on, now in `Docs/NAMING.md`:

- **Two states take a sentinel.** The field has a natural "off" inside its own domain —
  `ShapeId.Null` draws nothing, `ColliderId.Null` is decoration, `LevelRules.NullSeed` is 0 because
  0 was never a legal seed. Cheap, and already the convention.
- **Three states take null.** "The author never touched this" is distinct from every legal value and
  the consumer must supply its own default. No value can encode it. `ColorCurvesKey`'s eight curves
  were already this, correctly, before any of the rest.

`LevelTrackEffects`' eleven slots are born null now. **`MixLevel` deliberately stayed a sentinel** —
−80 dB is the bottom of a real range, and it answers "how loud", where null answers "is it here at
all". Keeping them separate is what preserves the behaviour an author expects: an effect dialled in
and then switched off keeps its object and its settings, while one never touched is simply absent.

The consumer side came out smaller than it looked. Every reader treats a null slot as the default
instance, and that is **provably** the old behaviour rather than approximately it:
`AudioRules.MixLevel_Default` *is* `MixLevel_Disabled`, so a default-constructed effect is the off
state field for field. Eleven `Audio*State` structs gained one `value ??= new X();` line each;
`AudioGroup` and the eleven editor operations were not touched at all. The inspector shows an absent
effect as its default and the author's first edit is what puts a real object in the chain.

Measured, on one track:

| | bytes |
|---|---:|
| untouched track, whole chain | `"eff":{"vlm":[],"stpan":[],"a":false}` |
| one effect dialled in | +35 — only that one is written |
| all eleven present | 955 |
| **saved per untouched track** | **806** |

Round trip checked: null reads back null, `Equals` holds, and an effect that was dialled in survives
with its settings while its ten neighbours stay absent.

## What it actually cost, measured

Computed from the corpus' own key histogram and the rename table - arithmetic over the files that
were the audit's input, with no reader in the loop:

| level | file | key bytes before | after | saved |
|---|---:|---:|---:|---:|
| volcano | 16 472 KB | 8 375 KB | 6 604 KB | **11.0% of the file** |
| weathergirl | 3 298 KB | 1 680 KB | 1 292 KB | **11.7%** |
| smoke | 1.9 KB | 1.2 KB | 1.0 KB | 11.4% |

**2.11 MB over an 18.9 MB corpus - 11.1%**, and 21% of the bytes its keys occupied. The second pass
added 1.6 points of that, and **where it added them is worth knowing**: on this corpus almost all of
it is `size` -> `sz` (19 836 occurrences) and the two anchors. `intensity` appears 1 052 times,
`curve_master` and `hue_vs_hue` **zero** - these three levels carry almost no particle or grading
content, so the audio, effect and post-processing compressions are nearly free here and would
dominate on a level built out of them. The rule is about what a level CAN hold, not what these
three happen to.

**The third pass is not in that number, and on this corpus it beats it per track.** Dropping the
eleven default DSP effects is 806 bytes on every track — these levels carry one track each, so it is
a rounding error here and would be 80 KB on a level with a hundred. The two measurements answer
different questions: the rename shrinks what a level DOES contain, null removes what it never
contained in the first place.

A LARGER number was measured once and is deliberately not quoted. While a key-rewrite migration
existed (since removed under Rule 11), reading the corpus through it and writing it back gave 74.1%
and 66.2% of the original size - but that path had a defect: `Vector2Rect` values came back as
default `Vector2Value`s, so all 36 479 of volcano's `minx`/`miny`/`maxx`/`maxy` groups vanished and a
`sca` of (1,1) read back as (0,0). Part of that "saving" was lost data. **A round trip comparing
before against after cannot catch this** - a key dropped on read is also absent on write, so the
second read matches the first. That is the trap worth carrying forward from this pass.

`.blob` did not move by one byte, as predicted: the layout is declaration order and no member was
reordered. The hard constraint that goes with it - **do not reorder a member while renaming it** -
outlives this pass.

Two tests were rewritten rather than relaxed, and both were right to fail. `EveryModel_
WritesTheMembersItsContractDeclares` caught a default `ColorCurvesKey` no longer writing its eight
null curves — it now excludes properties that are null on the very instance under test AND carry
`NullValueHandling.Ignore`, which is what the reflective writer would do, so the assertion stayed
strong and grew to cover the new rule. `AFourComponentColour_WrittenBeforeThis_StillReadsBack`
pinned `lift_clr` as a literal "to pin a file somebody already has on disk"; under Rule 11 there is
no such file, and what the test is actually worth — a payload carrying one component too many still
reads back — survives with the keys taken from the constants.

One test came within 1% of failing and is worth watching rather than fixing:
`DeserializeEnvelope_Blob_IsSeveralTimesFasterThanJson` asserts `.blob` reads more than 3x faster
than JSON and measured 2.96x once in a full run (it passes on its own and in later full runs). The
cause is real rather than noise - shorter keys make the JSON path faster, which narrows exactly the
ratio that test asserts. If it starts failing, the threshold is what moved, not the codec.
