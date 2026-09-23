# Final analysis of the level model

> **Status:** done, 2026-09-20 — **§B, §C and §D are all closed, nothing here is open work.**
> **Closed for good on 2026-09-23, with the 1.0.0 release:** the format no longer changes in place,
> so anything this file left for "before release" is now a bump with a migrator (root `CLAUDE.md`
> Rule 11).
> §C was refused whole (§C1/§C2 by measurement at 2.3% and 1.1% of a real corpus, §C3 on the
> fragment-shader budget, §C4 withdrawn, §C5 settled with **`LayerKey` deleted**). §A not current,
> the surface stays. **§D1, the guard and the 75% warning are BUILT**; only the compaction
> generator is deliberately left designed and unbuilt, and §D2 says why. **§B1 and §B2 are BUILT**:
> curve tangents and weights are authorable and `TextureResourceUV` has a surface.
> Answers `Docs/FIXES_3.md`'s Hard item *"Final analysis of the level model"*. Successor to
> `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`, which is closed.

`PRE_RELEASE_STRUCTURAL_ANALYSIS.md` swept the **systems** — the simulation step, forward
compatibility, colour space, purity, text indexing. It explicitly excluded "a new field, a new enum
case, a new polymorphic variant" on the grounds that those are cheap. This pass sweeps what it left
out: **the model itself, field by field**, asking one question of each of the 833 serialized
properties under `Models/`.

The question is not "is this good". It is:

> **After release, is this still changeable — and if not, is it right?**

## The filter, which is sharper than the previous pass's

Rule 11 buys freedom until release. What it buys is not uniform, and the whole value of this
document is in the split:

| Change | Cost now | Cost after release | In scope here |
|---|---|---|---|
| **Add** a field with a neutral default | free | a generation bump, no migrator (the field simply reads as its default) | only when the SHAPE around it has to move |
| **Add** an enum case, a polymorphic variant, a `[ModificationField]` number | free | free — all three families are append-only by design | no |
| **Rename** a key, **retype** a field, **change what a value means** | free | impossible; every file on disk says the old thing | **yes** |
| **Remove** a field, a model, an enum member | free | the number/key is burnt forever and must decode to nothing | **yes** |
| **Reorder** blob members | free | impossible — the codec is positional | **yes** |

So additive work is *not* urgent, and three of the SDK's own post-alpha entries (per-object tags,
difficulty metadata, timed sounds) are correctly parked: each is one member with an empty default.
What IS urgent is everything below, and it sorts into five groups.

Every finding was measured over the tree, not recalled. The method for each is stated with it, so a
later session can re-run it rather than re-trust it.

---

## A. Dead format surface — CLOSED, not a question

> **The author's call, 2026-09-20: this group is not current and needs no decision.** The surface
> stays as it is. Nothing here is burnt, nothing is wired, and a later session should not reopen it
> as an oversight — it was looked at and left deliberately.

The measurement is kept below because it is what makes the *rest* of the document trustworthy: the
same sweep produced §B, and a reader checking §B's numbers needs to see the sweep that found them.
It is also the record that these four are known, so the next person to notice `BytesResource` in the
open SDK finds an answer instead of filing it again.

**Method.** Every `[JsonProperty]` property under `Models/` (833 of them) cross-referenced against
every `.cs` in `Assets/Code` (1 854 files, 13.8 MB) by identifier. 15 properties are mentioned
nowhere in the consuming game; each was then traced by hand.

### A1. `BytesResource` and `TextResource` cannot appear in a level at all

`LevelResources` holds **seven** dictionaries — Textures, Fonts, Audios, CompositeShapes, Themes,
Effects, Prefabs. There is no dictionary for either of these. `BytesResource.ByteResourceId` and
`TextResource.TextResourceId` are referenced by **nothing** outside their own declaration, their id
primitive and `Names.cs`; `ResourceType.Bytes = 0` and `ResourceType.Text = 1` occupy the first two
members of that enum, and `BytesResourceId`/`TextResourceId` are full members of the
`TypedResourceId` family.

So the format carries two resource categories, two generated models, two id types and two enum
members that no level can contain and no consumer can load. **Left as they are**; they are the slot
a text resource and a bytes resource would land in (the SDK's own TODO wants the second for
"JPG/PNG/SVG importing"), and wiring them is additive whenever that happens. Note for whoever does:
`ResourceType.Bytes = 0` and `Text = 1` come FIRST in that enum, so they cannot be removed later
without moving `Texture`/`Audio`/`Font` — which is the one thing that would have had to be decided
before release, and the answer is that they stay.

### A2. Five keyframe classes belong to no track

**Method.** Every concrete class under `Models/Keyframes/` (27), searched for a `List<T>` member
anywhere else in `Models/`. Behind a polymorphic interface counts (`Color4X4Key`,
`ColorHorizontalKey`, `ColorVerticalKey` under `List<IColor4X4Key>`; `FontSizeKey`,
`AutoFontSizeKey` under `List<IFontSizeKey>`) — those are reachable and are not findings.

Unreachable: **`IntKey`, `LayerKey`, `Vector2Key`, `Vector3Key`, `Vector4Key`.**

Two different things wear one costume here:

- **`LayerKey` is DELETED** (2026-09-20) — settled in §C5: an animated draw order was never
  planned. Gone with it: the two `FloatKeyState`/`IntKeyState` constructors that took one,
  `RectObject.Layer`'s *"LayerKey animates it where a track is wired up"* clause (replaced by the
  reason it never will), and the `LayerKey` mentions in `Names.cs` and `ValueRules`. Note the
  side effect: `RuleIIntInRange` now has no model carrying it — its header says so, and it keeps
  its tests, since `IInt` is a live family.
- **`IntKey`/`Vector2Key`/`Vector3Key`/`Vector4Key` are generic scaffolding** for a trigger/event
  system that `TRIGGER_SYSTEM_ANALYSIS.md` deliberately defers past release. **Kept**: they cost
  four generated models and their codecs and nothing else — no enum member, no wire key of their
  own — so there is no deadline on them at all.

`Vector4Key` has a second problem of its own: **`IVector4` has no editor view at all.** There is a
`Vector2ValueView` and a `Vector3ValueView` under `GameEditor/Composites/Values/` and no
`Vector4ValueView`, so `Vector4Rect.MinW`/`MaxW` — the W half of a random 4-vector — is
unauthorable by construction. That is consistent (nothing can hold an `IVector4` today) and it is
exactly what would have to be built first if anything ever did.

### A3. `PermissionGrant` is a format slot no tool can fill

`ResourceMeta.ResourcePermissions : List<PermissionGrant>` and all five of `PermissionGrant`'s own
members (`Grantor`, `GrantedAt`, `ExpiresAt`, `ProofText`, `ProofUrl`) are referenced by exactly
one non-test consumer: `Publishing/PublishReadinessAnalyzer`, which **reads** them. Nothing writes
one — not the editor, not the importer, not a generator.

This is the licensing half of the pre-release blockers (`Assets/Plugins/BulletHeroSDK/TODO.md`,
`Docs/LICENSING-STRATEGY.md`), and the model is not where it is blocked: the shape is already
there and is the right shape. What is missing is the authoring surface, and the SDK's own
*"I confirm I have rights to all external resources at this level"* checkbox is the first half of
it. **Not a model change. Listed here so the next licensing session does not re-derive the model.**

### A4. `PlayerEvents.Velocities` / `VelocityPoints` and `AvatarSkin` are already decided

Reserved deliberately, recorded in their own headers and in `Docs/TODO-TRIAGE.md` §3. `Velocities`
is written by the Afterbeat importer (`event_player_force`) and read by no player;
`VelocityPoints` is written by nothing at all; `AvatarSkin` is referenced only by a comment in
`Assets/Code/Services/Shared/Avatars/AvatarRingStyle.cs`. **No action.** They appear in the same
measurement as A1–A3 and are named here only so a reader of that list does not treat them as new.

---

## B. The format says things the editor cannot author

**Method.** The same 833 properties, restricted to the level/meta model (569 of them, excluding
`UserSettings` groups and `Statistics`), cross-referenced against `Assets/Code/GameEditor` +
`Assets/Code/Services/GameEditor` (5.4 MB, `.cs` and `.uxml`).

**541 of 569 have an editor surface. 28 do not**, and after removing A1–A4 and the derived fields
(`LimitHints.ShapesOpaque`/`ShapesTransparent`, `LevelMeta.MinGeneration`, `AudioIdCounter` — all
written by a service, correctly invisible to the editor), **two remain.**

### B1. `CurveKeyframeValue` — six of its eight members can only arrive from outside the game — BUILT, 2026-09-20

A curve editor DOES exist: `Inspector/Contextual/CurveEditorView` (a modal) over
`ViewsUnmanaged/Resources/CurveEditCanvas` (a Painter2D drag-the-points graph), plus Pre/Post wrap
dropdowns and numeric Time/Value fields for the selected key. What it does not touch is stated in
its own header, as a scope decision rather than an omission:

> *"Tangent/weighted-mode handle editing is out of scope - every key stays Free tangent/None
> weighted, matching the row-list UI this replaces."*

So `TangentMode`, `WeightedMode`, `InTangent`, `OutTangent`, `InWeight`, `OutWeight` — six of
`CurveKeyframeValue`'s eight members — are never written by in-game authoring. They are not dead:
`Core`'s `LevelValuesExtensions.ToCurveKeyValue` converts a Unity `AnimationCurve` into one with its
real tangents, which is how the game's own effect presets (`EffectInstancesGroup`, from a
ScriptableObject) get theirs. **Every curve an author makes is Free/None; every curve that came from
Unity is not.**

Two places pay for it, and they are not the same size:

- **Effects** (`CurveValue`'s original purpose — particle angle/scale over life, sampled on
  normalized 0..1 particle progress). A dragged-point curve is a reasonable authoring surface here.
- **`ColorCurvesKey`** — URP's eight grading curves, `Master`/`Red`/`Green`/`Blue` plus the four
  Hue/Sat/Lum ones. Grading curves are exactly where a straight line between two points is not what
  anyone wants, and its own header carries the LutBuilder formula that justified storing eight of
  them.

**Not a model change** — that was the reading at the time, and building it turned out to need one
small additive field after all. What shipped:

- **`CurveEditCanvas` draws and drags both tangent handles** of the selected key, at the Bezier
  control point rather than at a fixed pixel length. That is what makes a WEIGHT draggable: the
  handle's distance from its key IS the weight.
- **`CurveMath` honours `WeightedMode`.** It had ignored it, which was harmless while nothing could
  author one and a lie the moment something could — playback goes through a real Unity
  `AnimationCurve` (`LevelValuesExtensions.ToCurve`), which has always honoured weights, so the
  editor's preview would have drawn a different curve from the one that plays. The unweighted
  Hermite branch stays, because at `DefaultWeight` (one third) the two forms are provably identical.
- **`CurveWeightedMode` is `[Flags]` now**, which it always was in shape and was not in declaration,
  and its rule moved from `RuleEnumValid` to `RuleEnumFlagsValid` accordingly.
- **One additive field: `CurveKeyframeValue.BrokenTangents`** (`"brkt"`), false by default. This is
  the part that was not foreseen. `InTangent` and `OutTangent` were always two separate numbers, so
  a broken key was already REPRESENTABLE — `ToCurveKeyValue` reads Unity presets that have one, and
  the Afterbeat importer derives per-side slopes from neighbouring segments. What was missing is
  whether the author MEANT them to differ, and without it an editor dragging one handle has to guess:
  mirror and silently straighten an imported corner, or never mirror and make a smooth key
  impossible to keep smooth. `CurveTangentMode`'s own header had already prescribed this shape — a
  separate bit, never a fifth enum member, because brokenness is independent of how a tangent is
  derived.

`TangentMode` itself is still written as `Free` by every producer. It is authored INTENT for a
re-edit, and until an auto/linear/constant mode exists there is nothing to record.

### B2. `TextureResource.TextureResourceUV` has no surface, and it is live — BUILT, 2026-09-20

`Vector4Value` — tiling `xy`, offset `zw`, i.e. the texture's own `_BaseMap_ST`. It is **not
cosmetic and not dead**: `RegistryManager` registers it alongside the texture, and
`BuildInstancesJob` passes it into `FrameMath.GetGlobalUV` as `defaultUV` (via
`GetDefaultUV(ShapeInstances, textureId)`). `GetGlobalUV` opens with `if (slice.Length == 0) return
fallbackValue`.

So the two UV concepts stack exactly like every other empty-track fallback in the format:

| The object's `UVs` track | What the shape samples |
|---|---|
| empty | **the resource's `TextureResourceUV`** — its tiling and offset, for every object using it |
| any key | fully overridden per instance; the resource's value is not consulted at all |

That makes it the per-resource default mapping — "this sprite sheet's cell is the top-left quarter"
said once instead of on every object — and **no editor surface writes it**. Every texture imported
in-game therefore sits at the constructor's `(1, 1, 0, 0)` forever, and the only way a level holds
anything else is an Afterbeat import or a hand-edited file. `MockData` sets `(2, 2, 0.1, 0.1)`,
which is the only place in the repo that exercises it at all.

Two answers, and this one IS a model question because the second is a removal:

1. **Give it a surface** in the texture-resource inspector — four floats beside `Kind`/`Alpha`/
   `Sampling`/`Compression`/`WrapU`/`WrapV`, which is where an author already answers everything
   else about the picture. Cheapest, and it makes `WrapU`/`WrapV` mean what they were added to mean:
   a tiling that repeats needs a tiling value to repeat, and today nothing can set one in-game.
2. **Drop the field**, declaring the per-object track the only place UV is authored — and accept
   that "this texture is a sheet" must then be restated on every object that uses it.

(1) is additive and free whenever. (2) is a removal and therefore free only now. Leaving it as it is
means shipping `WrapU`/`WrapV` with no in-game way to produce a tiling value for them to wrap.

**(1) shipped.** Four `FloatField`s in the texture-resource row's Import foldout, beside
`Kind`/`Alpha`/`Sampling`/`Compression`/`WrapU`/`WrapV`, all four sent as one edit so a UV rect is
one entry in history. Two things came with it:

- **It is the one texture field that does NOT reimport.** Every other authored image field is an
  input to LOADING, which is why the others route back through `TextureDecoder` — one writer. A UV
  rect writes nothing on the `Texture`: it is the default mapping `TextureRegistry` hands out, so
  the registry is its only writer and `OpLevelTextureResourceUV` moves it directly
  (`TextureRegistry.SetTextureUV` + `ShapeInstancesGroup.SetTextureUV`), with no file read and no
  `BatchMaterialID` moving under the render path.
- **It is bounded like `UVKey` now** — `RuleIVector4InRange(MinUv, MaxUv)` instead of
  `Vector4Value`'s generic ±1e6, which it had inherited while nothing could author it. Same
  quantity, same bound; a tiling of a million across one object is legal data nobody means.

---

## C. What real content needs and the format cannot say

**Method.** `Docs/Issues/AFTERBEAT_ISSUE.md` §5 is a per-feature record of what a real Afterbeat
level loses on import, measured over five workshop levels. Every row whose cause is *"this format
has nowhere to put it"* — rather than a cap, a rounding or an editor-bookkeeping field — is a
statement that the model cannot express content that exists.

Four rows qualify, plus one this analysis adds.

### C0. C1 and C2 are REFUSED, by measurement, 2026-09-20

Both were raised here as "real content needs this". **Measured against the real corpus, real content
mostly does not**, and `RectTransform2D.Apply` is not changed.

Counted over the five workshop `.vgd`s in `BH_AFTERBEAT_CORPUS`, per object, with the parent taken
from `p_id` (not `p` — that key does not exist on an object):

| Level | objects | parented | `p_t` written | `p_t` ≠ `"111"` | `p_o` ≠ 0 |
|---|---:|---:|---:|---:|---:|
| 3209265116 | 1 019 | 965 | 388 | 4 | 0 |
| 3378679400 | 423 | 322 | 147 | 7 | 0 |
| 3726035214 | 311 | 120 | 101 | 0 | 0 |
| 3744731550 | 12 241 | 11 684 | 10 240 | **320** | **163** |
| 3781241588 | 1 587 | 1 117 | 1 126 | 0 | 0 |
| **total** | **15 581** | **14 208** | 12 002 | **331** | **163** |

- **Per-axis inheritance: 331 of 14 208 parented objects, 2.3%** — and 320 of those 331 are in one
  level. Three of the five levels use it four times, seven times and never.
- **Parent time offset: 163 of 14 208, 1.1%** — and **all 163 are in that same one level**. The
  other four use it zero times.

Neither is a feature this format is missing. Both are one author's habit in one level, and the
import already reports each as a named loss (`parent_channel_mask`, `parent_time_offset`), which is
the correct outcome: the level arrives, it is stated what changed, and nothing else in the engine
moves. **`Apply` is not opened for a 2.3% case, and the frame pipeline is not opened for a 1.1%
one.**

What follows is kept as the record of what each would have cost, so the refusal has a price attached
and a later session does not re-derive it.

### C1. Per-axis parent inheritance (`parent_channel_mask`) — refused above

Afterbeat's `p_t` is a three-character mask: a child may inherit position only, or scale and
rotation but not position. **This format inherits all three together**, so the mask is dropped on
import and the object moves where the author did not put it.

**Where it lands is one function.** `RectTransform2D.Apply(parent)`
(`UnityExtensions/Transforms/`) is the whole composition, and it is not a matrix multiply — it is
seven explicit steps:

```csharp
rotation += parent.rotation;
scale    *= parent.scale;
size     += parent.size * (anchorMax - anchorMin);
// position: parent pivot -> parent centre -> own anchor -> own offset,
//           each step applying parent.scale and parent.rotation
layer    += parent.layer;
```

Two things follow, and both are the actual design question rather than the implementation:

- **Afterbeat's mask has three channels; this format has five.** `p_t` is position/scale/rotation.
  Here `size` also flows down (through the anchors, which Afterbeat has no equivalent of), and so
  does `layer`, and so does `Active` (`ActiveMath`, a separate walk). A three-bit mask copied over
  is not this format's answer — it is the importer's. Deciding the channel list IS this item.
- **Position is not separable from rotation and scale.** The position block consumes
  `parent.rotation` and `parent.scale` at three points. "Inherit position, not rotation" is
  therefore not "skip a line" — it means composing the offset with `parentSin/parentCos` forced to
  identity while still using `parentCenterPoint`. Each combination is a real branch in a function
  that runs per object per depth level inside a Burst job (`BuildInstancesParentingJob`, up to
  `MaxChildInherit` = 16 iterations each).

**Additive in the file** (one `[Flags] byte` on `RectObject`, all bits set = today), so the FIELD is
cheap forever and could be added at any point if the need ever appears. What is refused is the
second half — branching `Apply`, which is a finished, deliberately shaped function, for 2.3% of one
corpus.

### C2. Parent time offset (`parent_time_offset`) — refused above

Afterbeat's `p_o[3]` lets a child **lag its parent in seconds**, per channel. There is no
equivalent: a child here is evaluated on the same frame as its parent.

The format already has the neighbouring idea and solved it once —
`PrefabObject.PlacementOffset` is exactly "how many frames into the template this placement starts",
and a per-object `ParentOffset` looks like the same number one level down. **It is not, and this is
the trap in this item.**

`PlacementOffset` shifts content at MATERIALIZE time: the copies are given spans that are already
offset, so by the time a frame is built every object is on one timeline again. A parent time offset
cannot do that — it asks for the ancestor's transform **at a different frame than the one being
built**, and the pipeline has exactly one frame in flight:

- `BuildInstancesJob` writes `LocalTransforms[i]` for **this** frame, one entry per object.
- `BuildInstancesParentingJob` then walks the parent chain composing those entries
  (`stackalloc int[MaxChildInherit]`, `Apply` per level).

There is no frame-(n−k) transform anywhere to compose against. Honouring an offset means
re-evaluating that ancestor's own keyframe tracks at the shifted frame — per child, per offset,
per depth level — which is a second (and third, and fourth) local build inside the parenting job.

So: **one field in the file, and a structural change to the frame pipeline.** That asymmetry is why
this one is refused even harder than C1 — 1.1% of one corpus, concentrated in a single level, would
buy a second and third local transform build inside the parenting job for everybody.

If it is ever wanted, the variant to weigh first is **resolving the offset at edit time** the way
`PlacementOffset` does: shift the child's own keyframes by the delta and store nothing. It costs the
live link (editing the parent stops dragging the child's timing), which is most of the point — but
it needs no runtime change at all.

### C3. Radial gradients — REFUSED, 2026-09-20. The shader is the budget, not the format

**The author's call, and it is about the fragment shader rather than about the model.** Level
content draws through exactly two materials, and the corner-colour fill is **three lerps** — that is
the ceiling, chosen after enough fighting with mobile GPUs. A radial fill is a distance-from-centre
term per fragment on top of it, on the one platform class that is first-class here and least able to
pay. The format could hold the variant cheaply; the thing that would have to draw it cannot.

So the flat bake stays, `gradient_radial` stays a reported import loss, and `Color4X4KeyType` keeps
its four members. **Do not reopen this as "it is only one enum member"** — the enum member was never
the cost.

The measurement is kept because it prices the refusal: this is what is being given up, knowingly.

`IColor4X4Key` covers flat, horizontal, vertical and per-corner. Afterbeat's `gt` 3 and 4 are
radial, and there is nowhere to put one: the importer bakes them flat, landing on the start colour
59% of the time, the end colour 29% and somewhere between 12%.

**Counted over the same five workshop levels, by object `gt`:**

| `gt` | meaning | objects | this format |
|---:|---|---:|---|
| absent | no gradient, flat tint | 14 472 | `Color4Key` |
| 1 | linear | 634 | `ColorHorizontalKey` / `ColorVerticalKey` |
| 2 | linear, the other axis | 30 | same |
| **3** | **radial** | **145** | **nothing** |
| **4** | **radial** | **300** | **nothing** |

So radial is 2.9% of all objects — but **445 of the 1 109 objects that use a gradient at all, 40%**.
That is the denominator that matters: among authors who reach for a gradient, two in five reach for
a radial one, and every one of those arrives here as a flat fill of roughly the right colour.

In the FORMAT it would have been the cheapest change class there is — one `Color4X4KeyType` member,
one class, one case in `Color4X4KeyConverter`. That is exactly why the refusal has to be written
down: every future reader will reach the same "it is one enum member" conclusion and be wrong about
where the cost sits. It sits in **`plus the consumer's fill`**, four words that mean a per-fragment
radial term in the one shader every object on screen goes through.

### C4. The screen gradient — WITHDRAWN, 2026-09-20. Nothing is missing

**`GameEvents.Backgrounds` is correct as it is and is not the subject.** It is the camera's clear
colour over time, one `Color3Key` per keyframe, themeable — it works, and retyping it was the wrong
idea. Withdrawn before it became a decision anybody owed.

What Afterbeat's `events[10]` actually is: a **separate full-screen gradient overlay**, two colours
plus a rotation, drawn as its own layer rather than as the clear colour. So it was never the same
field, and the comparison that produced this item was wrong about which thing it compared.

**And the format can already express it**, with no new member at all: a `ShapeObject` with
`AnchorsMin`/`AnchorsMax` stretched across its parent, a `ColorHorizontalKey` (or
`ColorVerticalKey`) for the two colours, a `Rotations` track for the angle, and a `Layer` behind the
content. Every one of those is authorable today. The only thing a dedicated track would add is not
having to place the object — which is an editor convenience (a generator, at most), never a format
change.

Corpus, for completeness: of the five levels, three leave `events[10]` at its single default
keyframe and two author it, with 15 and 6 keyframes. The importer reporting it as `event_gradient`
is still right — it does not build the stand-in object — but that is an importer feature, not a
model gap.

### C5. An animated `Layer` — SETTLED, 2026-09-20: never planned, and it must stay that way

**The author's call: an animated per-object `Layer` was never a goal.** Option 3 below is taken and
**`LayerKey` was deleted the same day** — a type with that name in an open-source SDK reads as a
promise that a layer track is coming. Headless `dotnet test` after the deletion: 2169 passed, 0
failed.

The rest of this section is why the refusal is *load-bearing* rather than merely a scope call: an
animated layer would not just be unbuilt, it would quietly break randomness if anyone ever built it.
That is worth keeping on record next to the decision.

`LayerKey` exists (§A2) and nothing uses it. Afterbeat animates depth; so does *Geometry Dash*.

The reason it cannot simply be added is one line, `RandomKey.NextUInt`:

```csharp
public uint NextUInt(int channel) => HashRandom.Hash(Seed, Frame, Layer, StartFrame, Track, channel);
```

`RandomSource.Layer` is the **effective** layer (own plus every ancestor's,
`LayerMath.GetGlobalLayer`) and it is constant for one object today. Animate `Layer` and that
argument changes every frame, so **every random value under that object re-rolls on every frame the
layer moves** — a `RandomMinMax` size stops being a size and becomes noise. Silent, and only on
objects that happen to use randomness, which is the worst combination to ship.

It is worth noticing that this is not an accident: the whole reason randomness is keyed on
(layer, start frame) rather than on `ObjectId` is that those are two numbers **the author types**,
so a run is reproducible by reproducing the layout. Making one of them animated takes that away.

Three ways out were on the table:

1. Key the hash on the **authored static** `Layer` even where a track exists, and accept that the
   key no longer names something the author can see moving.
2. Drop the layer from `RandomKey` and widen the rest of the key to keep collisions apart.
3. **TAKEN** — an animated layer is not a feature of this engine, and `LayerKey` is deleted so
   nothing says it is.

Option 2 was the only one with a deadline (it changes what every existing random value rolls, so it
is free exactly until release); taking option 3 removes that deadline entirely, which is the second
reason to take it now rather than leave the question open.

**Done, and what it touched:** `Models/Keyframes/LayerKey.cs` (the `Names.Int` key itself stays —
it is `"v"`, shared with `IntKey`), the `FloatKeyState(LayerKey, int)` and `IntKeyState(LayerKey,
int)` constructors in `Core`, and the doc comments in `Names.cs` and `ValueRules` that named it.
`RectObject.Layer`'s summary lost the *"LayerKey animates it"* clause — that sentence was where the
promise was actually written down — and carries the random-key reason in its place.

---

## D. One number that answers two questions

### D1. `LevelSettings.ObjectIdCounter` is bounded by how many objects may EXIST — FIXED, 2026-09-20

```csharp
[RuleInRange(ObjectId.MinLevelValue, LevelRules.MaxObjects)]   // 262 144
public int ObjectIdCounter { get; set; }
```

`MaxObjects` is a cap on `GameLevel.Objects` — what a loader pays for. The counter is a different
quantity: **ids are never reused** (its own summary says so, deliberately, *"so a stale reference
can't silently point at a different object"*), so the counter measures how many ids have ever been
minted over the level's whole authoring life, and nothing anywhere decrements it.

Every id-minting path feeds it: hand creation, paste, duplicate, `OpRunGenerator` (a generator
writes hundreds to thousands per run), and `PrefabMaterializer`, which mints one outer id **per
materialized child per placement**. A level of a few thousand objects edited over months with
generators can plausibly cross 262 144 while holding almost nothing.

**What happens then is worse than the warning it looks like.** `RuleInRange` is
`RuleGroup.Error` (the base class default — the attribute declares no `Group`), and its `Fix`
clamps to the nearer bound. So the repair writes the counter **back down to 262 144**, and the next
object created takes an id that is already live. The invariant the never-reuse rule exists to
protect is broken by the rule meant to protect the file.

The tell is one line below it: `AudioIdCounter` carries `[RuleMinValue(AudioId.MinValue)]` and no
ceiling at all. The two counters are the same kind of thing and are bounded differently.

### How it was fixed

**The ids themselves are already unbounded above**, which is what makes this a one-attribute change
rather than a format question. `RuleObjectIdValid` only asks that an id be in user space
(`value >= ObjectId.MinLevelValue`); `ObjectId` is a bare `int` with no upper constant. Nothing but
the counter's own attribute ever mentions 262 144 in this context.

1. **Give the counter its own constant** in `Rules/LevelRules.cs`, next to `MaxObjects` and with a
   comment saying why they are two numbers rather than one:

   ```csharp
   /// <summary> Upper bound of GameLevel.Objects. </summary>
   public const int MaxObjects = 262_144;

   // NOT MaxObjects, and the difference is the whole point. MaxObjects is how many objects may
   // EXIST - what a loader pays for. This is how many ids have ever been MINTED, and ids are never
   // reused (see LevelSettings.ObjectIdCounter) so nothing ever gives one back: a generator run, a
   // paste, a prefab materialize and an undone creation all consume from here permanently. The two
   // quantities diverge with editing time, not with level size, and binding the counter to the
   // collection's cap made a long-lived level fail validation while holding almost nothing.

   /// <summary> Upper bound of LevelSettings.ObjectIdCounter. </summary>
   public const int MaxObjectIds = int.MaxValue;
   ```

2. **Point the attribute at it**, in `Models/SettingGroups/LevelSettings.cs`:

   ```csharp
   [RuleInRange(ObjectId.MinLevelValue, LevelRules.MaxObjectIds)]
   public int ObjectIdCounter { get; set; }
   ```

   Keep `RuleInRange` rather than dropping to `RuleMinValue`: the floor still matters (a counter
   below `MinLevelValue` hands out `Null` or a reserved negative on the very next create), and the
   ceiling now says the true thing — an `int` cannot hold more.

3. **A test that states the invariant**, in `Tests/Rules/` beside the other rule fixtures: a
   `LevelSettings` whose `ObjectIdCounter` is `MaxObjects + 1` validates clean, and — the half that
   actually bites — `GetNextObjectId()` called on a counter above `MaxObjects` returns an id that is
   not already a key of `Game.Objects`. The second one is the regression, not the first.

**Why widening is safe in every direction.** It invalidates nothing already authored — it only
allows what could not be said before, the same argument `MaxThemeEvents` (128 → 512) and
`MaxPrefabs` (64 → 256) were raised under. No generation moves, no migrator, and a level written
under the old bound reads back identically because its counter was always inside the new one.

**What NOT to do:** do not "fix" this by compacting ids on save. See §D2 — compaction is a real
answer, but it is an explicit, rare, whole-file action, never a silent one.

---

### D2. What happens at the REAL ceiling, and why ids are sparse

Raising the bound moves the wall from 262 144 to 2 147 483 647; it does not remove it. Three
questions follow, and the measurements answer them in a way that decides the design.

**Why the ids are sparse.** An id is spent per *create gesture*, not per surviving object.
`CreateObjectOperation.Redo` mints through `GetNextObjectId()` only on its FIRST execution — after
that `_objectCache` hands back the same instance, so **undo → redo does not spend a second id**.
What does leave a hole is branching: create (id 5 006), undo, do something else, and the operation
graph drops that branch while the counter stays at 5 007. Add generators, which spend thousands per
press. That is exactly the pattern of "a few thousand ids for a few hundred objects".

**The one path that spends ids without a gesture is bounded.** `PrefabMaterializer` mints per
materialized child per placement — but `Resync` reuses what `placement.ObjectIds` already holds and
mints **only for an inner object that is genuinely new** (`PrefabMaterializer.cs`, the `else` branch
at the inner-object loop). Editing a template's existing objects spends nothing. Adding one object
to a template placed twenty times spends twenty. Honest and proportional.

**Sparseness costs nothing at runtime, and that is the decisive measurement.** Every id-keyed
structure in `LevelState` is a `NativeHashMap<ObjectId, …>` sized by instance COUNT, never an array
indexed by the id — `RectInstancesGroup` (Instances/ObjectTypes/Actives/Layers), `ShapeInstancesGroup`
(Shapes/Colliders/Textures/Shaders), `EffectInstancesGroup.Instances`, `IdsGroup.Id2ParentId`. An id
of 5 000 000 costs exactly what an id of 5 costs. The blob is fixed-width `Int32`, so it costs
nothing there either.

The only real cost is **JSON digits**: an id is written once as an identity, once per parent
reference, once per `ObjectIds` pair and once per `ModificationKey`. Seven digits instead of two,
over a few thousand objects, is tens of kilobytes on a large level. Small, and it is the whole of it.

**So compaction is a safety valve and never an optimization.** Do not build it for file size.

#### What should happen when a level actually reaches the ceiling

Not wrapping, and not going negative — the negative range is game-space objects and the three
reserved parents, and handing one out is a silent collision with `Camera`/`LocalPlayer`/`PrefabRoot`.
Not reusing a freed id either; that is precisely what the never-reuse rule buys.

**Refuse, in the shape this codebase already refuses things.** Two operations do it today and both
do it the same way — `OpLevelObjectPrefabId` refuses a prefab cycle and `OpLevelObjectParent`
refuses a depth breach, each as a **no-op `Redo`**, which stays consistent under `Undo` because
nothing was written. A counter at its ceiling is the third instance of that pattern, not a new
mechanism:

- `GetNextObjectId()` gains a guard, or its callers do — the ceiling is `LevelRules.MaxObjectIds`.
- A creation refuses before writing anything, with a message naming the compaction tool.
- **A bulk create must reserve up front.** A generator producing N objects has to check that N ids
  are available *before* it starts, or it commits half a run and then refuses — which is the one
  failure mode worse than refusing outright.
- A validation **warning** well before the wall (say at 75% of the range) turns "the editor refused
  and I do not know why" into something the author was told about months earlier. Cheap, and it is
  the only part of this that a player would ever actually see.

#### The compaction generator — what it must remap, together, atomically

The author's instinct is right: renumbering every id in the file and resetting the counters is the
correct escape hatch, and "more than two billion objects" is not a thing. What makes it dangerous is
not the renumbering, it is **missing one of the places an `ObjectId` appears**. The complete list:

1. **Every `RectObject.ObjectId`** — and `GameLevel.Objects` and each `Prefab.Objects` are
   **separate id spaces with separate counters**. Each scope compacts on its own; they must not be
   merged into one numbering.
2. **Every `ParentObjectId`**, with `Camera` (−1), `LocalPlayer` (−2) and `PrefabRoot` (−3) passed
   through untouched. `PrefabRoot` is an identity as well as a parent (`Prefab.Root`), and it is a
   fixed number — it is never renumbered.
3. **Every `PrefabObject.ObjectIds` entry, BOTH sides** — the key is a template-inner id (remapped
   in that template's space) and the value is an outer materialized id (remapped in the host's).
   Two different maps applied to the two halves of one pair; using one map for both is the mistake
   this design invites.
4. **Every `ModificationKey.ObjectId`** — and since `ModificationKey` is the dictionary KEY of
   `PrefabObject.Modifications`, that dictionary must be **rebuilt**, not mutated in place.
5. **`LevelSettings.ObjectIdCounter` and every `Prefab.ObjectIdCounter`**, each set to its own
   scope's new maximum plus one.

Anything holding an id outside the file also has to be dealt with: the editor's selection, the
timeline's per-object state, and `LevelState`'s own maps. The honest answer there is **rebuild
`LevelState` wholesale and remap the selection through the same map** rather than patching either
incrementally.

**Recommendation on shape:** a generator (`OpRunGenerator` already makes a generator run one
undoable operation), carrying the old→new map so the graph stays invertible, followed by a full
`LevelState` rebuild. If making it invertible turns out to cost more than it is worth — and it might,
since this runs approximately never — then a tool action that **clears the undo history** is the
acceptable fallback, and is far cheaper to get right than a half-correct undo.

**What it must NOT be: automatic on save.** An `ObjectId` is what a prefab override is addressed by
and what any third-party tool reading this format addresses. The SDK is open specifically so such
tools exist; silently renumbering a level underneath them is the exact class of change that breaks
other people's data.

**And one option worth naming so it is not proposed later: widening `ObjectId` to 64 bits.** It is a
bare `int` in a struct that every job and every `NativeHashMap` is keyed on, plus the wire format and
the blob layout. That is a large, invasive change bought against a ceiling nobody reaches. Refused.

#### What was built, 2026-09-20

1. **The §D1 bound fix.** `LevelRules.MaxObjectIds` (`int.MaxValue`) and `PrefabRules.MaxObjectIds`
   beside it, each with the comment saying why it is a different number from `MaxObjects`. Both
   counters point at it; `RuleInRange` stays, since the floor still matters.
2. **The guard and the refusal.** `IObjectIdCounter` gained `CanMintObjectIds(count)` and
   `GetRemainingObjectIds()` — deliberately METHODS, so the model generator does not see them as
   serialized properties — and `GetNextObjectId()` asserts rather than wrapping into the reserved
   negatives. The polite half is `Core`'s `ObjectIdBudget.TryReserve`, called before anything is
   written by: `CreateObjectOperation` (1), `OpLevelPasteObjects` and `OpLevelObjectSplit`
   (`source.Count`), `OpLevelObjectPrefabPack` (`source.Count + 1`, the placement included),
   `PrefabMaterializer` (a placement's whole template, and on resync only the genuinely-new inner
   objects), `RawCollectionOps.TryMintKey` (through its existing `out string error`) and
   `OpRunGenerator`. `CreateObjectOperation` carries a `_refused` flag so **Undo is a no-op too** —
   a refusal has to be a no-op on both halves, or undoing a creation that never happened looks for
   an object that was never cached.
3. **The bulk reservation a generator needs.** A generator is the one bulk create that cannot count
   itself first, so `OpRunGenerator` reserves `ObjectIdBudget.BulkRunReserve` — a whole scope's
   object budget, the most a single run may legitimately add — before the run starts. Until a
   counter is within that budget of the end of the id space this costs nothing.
4. **The 75%-of-range validation warning.** `GraphRule.IdCounterNearExhaustion`, `RuleGroup.Warning`,
   raised by `LevelGraphAnalyzer.AnalyzeIdCounter` per scope (the level and every template). It is
   checked BEFORE that method's objects-empty early return on purpose: an emptied-out level whose
   counter sits near the ceiling is precisely the case the warning is for.
5. **The compaction generator — designed here, deliberately NOT built.** Building an escape hatch
   for a case that needs 2.1 billion create gestures to reach is work spent on nothing; what was
   missing was the *design*, and it is above. Build it the day a level is actually near the wall.

Covered by `BH.SDK.Tests`' `ObjectIdCounterTests` (the bound, the reservation edges, the throw
instead of a wrap, the warning) and `GameEditor.Tests`' `ObjectIdExhaustionTests` (the refusal, the
no-op Undo, the last id still working, the partial run refused).

---

## E. Already settled — do not reopen without new measurements

Listed so this document is usable as the single pre-release model checklist.

| Question | Where it was answered |
|---|---|
| Fixed simulation step / swept collision | `PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §1 — settled, all three cures rejected |
| Modification addressing by key spelling | §2 — built, `MODIFICATION_FIELD_IDS_HISTORY.md` |
| Forward compatibility, unknown generations | §3 — built, `FORWARD_COMPATIBILITY_HISTORY.md` |
| Flattened prefab placements in the file | §4 — built, `PREFAB_VIRTUALIZATION_HISTORY.md` |
| Gamma colour space | §5 — settled, `COLOR_SPACE_HISTORY.md` |
| Level purity / a trigger system | §6 — settled, deferred past release, `TRIGGER_SYSTEM_ANALYSIS.md` |
| UTF-16 indexing of text | §7 — built |
| `RandomTracks` band overlap | §8 — settled, bands moved and pinned |
| JSON key naming and length | `Docs/NAMING.md`, `NAMING_HISTORY.md` — audited |
| Frame origin, spans, anchors | `FRAME_ORIGIN_HISTORY.md` |
| Where the player's layer sits | `Docs/FIXES_3.md`, Hard, settled 2026-09-19 |
| A composite shape's own pivot | rejected in `CompositeShape.cs`'s header |
| `ScreenAspect` orientation metadata | rejected, `ORIENTATION_HISTORY.md` |
| Per-object tags, difficulty metadata, timed sounds | additive; correctly parked post-alpha |

---

## What this pass did NOT look at

- **`UserSettings` and `Statistics`.** Both are `[ModelGeneration]` roots like the level, and both
  were excluded from B's measurement on purpose: neither is content an author ships, so neither
  carries the "a file on someone's disk says the old thing" cost that this whole document is about.
  A separate sweep would be a different document.
- **The audio chain.** `LevelTrackEffects`' two open TODOs (an `Inverse` effect, `float` → `IFloat`
  for the track speed) are already triaged post-alpha on the author's call, and the second is a
  retype — i.e. it is in this document's class and was decided out of it anyway. Named, not
  re-opened.
- **Whether any of this is worth building.** Nothing here is a plan. Each item that survives a
  decision becomes one in `Docs/Plans/`, one per item, which is what `Docs/FIXES_3.md`'s Hard
  bucket already says.

## Suggested order

**Nothing on this page is open work.** §C was closed by refusal, §A by the author's call, and §B
and §D were built on 2026-09-20. What this section used to be — an order of work — is kept as the
record of what that order turned out to be.

### §D, as built

1. **The bound fix (§D1).** The only item on this page that was a live defect rather than a
   decision, and the one that mattered: it turned a wall an ordinary author reaches today into one
   nobody does.
2. **The guard and the refusal (§D2)**, including the bulk reservation a generator needs — which is
   what makes the failure loud instead of silent.
3. **The 75%-of-range validation warning**, the only part of this a player would ever see.
4. **The compaction generator — designed in §D2, deliberately not built.** Reaching the new ceiling
   takes 2.1 billion create gestures.

### §B, as built

- **B2** was the one with a consequence in the shipped build: `WrapU`/`WrapV` went in to make tiling
  mean something and nothing in-game could author a tiling for them to wrap. It has four fields in
  the texture-resource row now, and `TextureResourceUV` is bounded like `UVKey`.
- **B1** turned out to be model work after all, by one additive field — `BrokenTangents`, which is
  what stops the editor straightening an imported corner on the first drag. Tangents and weights are
  both draggable, and `CurveMath` honours weights so the preview and playback agree.

### Closed on 2026-09-20 — not work, and not to be reopened without new measurements

| | Why |
|---|---|
| §A | not current, the surface stays — the author's call |
| §C1, §C2 | 2.3% and 1.1% of a real corpus, both concentrated in one level; `RectTransform2D.Apply` and the frame pipeline stay shut |
| §C3 | the fragment-shader budget, not the format — three lerps is the ceiling on mobile GPUs |
| §C4 | withdrawn; a stretched `ShapeObject` with a two-corner colour key already expresses it |
| §C5 | never planned; `LayerKey` deleted, and the reason it must stay unplanned is in `RectObject.Layer`'s header |

### Built on 2026-09-20 — the record is above, the code is the source of truth

| | What shipped |
|---|---|
| §B1 | tangent and weight handles in `CurveEditCanvas`, weighted evaluation in `CurveMath`, one additive field (`CurveKeyframeValue.BrokenTangents`) |
| §B2 | four UV fields in the texture-resource row, `OpLevelTextureResourceUV`, and a `UVKey`-sized bound on `TextureResourceUV` |
| §D1 | `LevelRules.MaxObjectIds` / `PrefabRules.MaxObjectIds`, both counters repointed |
| §D2 | `ObjectIdBudget` + `CanMintObjectIds` at every minting path, `GraphRule.IdCounterNearExhaustion` at 75% |
