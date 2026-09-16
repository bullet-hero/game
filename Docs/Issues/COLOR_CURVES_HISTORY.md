# Colour curves — design record

> **Status:** built and shipped, 2026-09-07.

What `ColorCurves` was, what it is, and which of the things that look like choices here are
actually forced. The consumer-facing summary lives in `Assets/Code/Core/CLAUDE.md` and in the SDK's
own; this file is the reasoning that did not fit beside the code.

## 1. What was there

`ColorCurvesKey` carried two floats — `HueVsHue` and `SatVsSat`, each `[0,1]` with a rule saying so
— and a TODO reading *"add more values, especially for curves"*. `PostProcessingProvider` turned
each into a flat `TextureCurve`:

```csharp
_hueVsHueCurve = CreateShiftCurve((data.HueVsHue - 0.5f) * 180f, -180f, 180f);
_satVsSatCurve = CreateShiftCurve((data.SatVsSat - 0.5f) * 200f, -100f, 100f);
```

## 2. The bug that had to be fixed before anything else

URP's `LutBuilderLdr.shader` (and the HDR twin) reads every one of the eight curves as **0..1**:

```hlsl
satMult  = EvaluateCurve(_CurveHueVsSat, hsv.x) * 2.0;
satMult *= EvaluateCurve(_CurveSatVsSat, hsv.y) * 2.0;
satMult *= EvaluateCurve(_CurveLumVsSat, Luminance(colorLinear)) * 2.0;
float offset = EvaluateCurve(_CurveHueVsHue, hue) - 0.5;
...
float mr = EvaluateCurve(_CurveMaster, c.r);      // and Red/Green/Blue after it
```

So the neutral of the four hue/saturation curves is **0.5** and the neutral of the four YRGB ones is
the **identity line**. The scalars were correct and the consumer was not: at the neutral 0.5 the
provider produced a constant **0**, i.e. a hue offset of −0.5 (a half turn) and `satMult *= 0` (a
grey frame). Any level that placed a ColorCurves keyframe with default values was desaturated and
hue-rotated. It went unnoticed because the effect only runs behind an explicit `Active` keyframe.

The second half of that mistake: **a `TextureCurve`'s `bounds` is not a value range.** The
constructor stores `bounds.magnitude` and uses it only to wrap a looping curve on X; Y goes into a
128×1 `R16_SFloat` (or `R8_UNorm`) texture as written. So `(-180, 180)` normalised nothing.

Fixed first, on its own, before any of the rest: `CreateConstantCurve(value, loop)` writing the
authored 0..1 value straight through.

## 3. Why six more scalars were NOT the work

The formula above is also why the TODO's first half is empty:

- `hueVsSat`, `satVsSat` and `lumVsSat` all **multiply** `satMult`. Three constants multiplying one
  number are one constant — two of the three would be exact duplicates of the knob already there.
- A constant YRGB curve maps every input to a single output, i.e. paints the frame one flat colour.

A global hue/saturation **slider** is still a real authoring want. It belongs to URP's
`ColorAdjustments`, which this project has not wired up; it does not belong on this track as a
second answer to a question the curves already answer.

## 4. The format

`ColorCurvesKey` is now URP's own eight, each a **nullable** `CurveValue`:
`Master`, `Red`, `Green`, `Blue`, `HueVsHue`, `HueVsSat`, `SatVsSat`, `LumVsSat`.

- **Null is a real state**, not missing data: "the author never touched this". It resolves to the
  identity for the four YRGB curves and a flat `PostProcessingRules.ColorCurves.CurveNeutral` for
  the other four. That is also what keeps the common key cheap — eight nulls, not eight curves.
- **The two scalars are gone rather than kept beside the curves.** A scalar *is* a flat curve, and
  two answers for one knob is exactly what the rest of this format refuses.
- **Both wrap modes are forced to `ClampForever`**, in the factories and again in the consumer, and
  this is the one detail that looks cosmetic and is not. `CurveWrapMode.Default` maps to
  `UnityEngine.WrapMode.Default`, which behaves as `Once`, and `Once` answers a sample at *exactly*
  the last key time by wrapping back to the first — so the identity curve read **0 at x = 1** and
  painted the top of the ramp black. It was caught by a test, not by eye, and the flat neutral hides
  it completely (a flat curve reads the same at both ends).
- `PostProcessingRules.ColorCurves` lost `HueVsHueMin/Max` and `SatVsSatMin/Max` and gained
  `CurveMin`/`CurveMax`/`CurveNeutral`: one range for all eight, because URP gives them one.

### Versioning

**Superseded on 2026-09-07: the snapshot, the migrator and the bump are all deleted and the domain
is back at `(1, 0)`.** The game is pre-release, so the format changes in place and nothing migrates
(root `CLAUDE.md` Rule 11). A level written before this change now reads its ColorCurves track back
as empty. What follows is what the migration DID while it existed, kept because the reasoning about
what the two scalars meant is still the reasoning behind the eight curves.

`PostProcessingEvents` moved **1.0 → 1.1**, with `Versions/V1_0/PostProcessingEventsV1_0.cs`
(+ the frozen leaf `ColorCurvesKeyV1_0`) and `Migrations/PostProcessingEventsV1_0ToV1_1.cs`. It is
the **first migrator in this repo carrying real data** — the `V0_0` ones are placeholders returning
fresh defaults.

(Those two-part numbers are what the format used at the time. A generation is ONE integer now, so
the same move would be "generation 1 → 2" and the folder would be `V1/`; see
`Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`. Nothing about what happened changes.)

The migration turns a moved scalar into the flat curve it always described, and an **untouched** one
(sitting exactly on the neutral) into **null** rather than into a flat neutral curve. Both are the
same picture; null is what the editor reads as "untouched", and a level should not look edited
because it was migrated.

What the 1.0 build *did* with those numbers is deliberately not reproduced — see §2. The authored
value was always the honest one.

**`.blob` does not migrate, by design** (`BlobDataSerializer`'s own header): a blob payload is read
by generated code that *is* the type, so an older generation is not something a build can decode.
`level.json` is the recovery path and is what the project's longevity promise is about.

## 5. Where the curves live at runtime

`ColorCurvesKeyState` is unmanaged — it sits in a `NativeSortedList` that `BuildPostProcessingJob`
takes as a field — and an `AnimationCurve` is not. So the state kept **only** `frame`/`time`/`ease`/
`active`, and the curves moved into a managed side table: `Core`'s **`ColorCurvesGroup`**, on
`LevelState` beside `TextsGroup`/`CurvesGroup`, keyed by the keyframe's own frame. That is exactly
the shape `CurvesGroup` already had for effects, and its header states the same reason.

Consequences:

- `ColorCurvesFrameData` carries an **address**, not values: `StartFrame`, `EndFrame`, `T`,
  `Active`. `PostProcessingMath.GetColorCurves` answers which keyframes bracket the playhead; the
  provider resolves the curves on the main thread. Nothing curve-shaped entered a job.
- Null is resolved **on the way in**, to one of two shared static curves, so nothing downstream
  branches on null and a level with no grading allocates nothing per keyframe.
- Keying by frame is legal because the track is `RuleCollectionUnique(Frame)` — the same key the
  unmanaged mirror uses. A keyframe **Move** therefore has to re-key the side table, which is why
  `LevelKeyframeOperation` grew `AddManaged`/`RemoveManaged` and `LevelKeyframeValueOperation` grew
  `SyncManaged`. A Move is spelled as a remove plus an insert, so the pair already covers it.

## 6. Blending

Two keyframes carrying different curves cannot be lerped field by field, so the blend is **per
sample**, in `PostProcessingProvider.WriteColorCurve`.

- **The resample is EXACT, not an approximation.** `TextureCurve` bakes by evaluating at `i/128` for
  `i` in `0..127`, so a curve carrying keys at exactly those times plus the endpoint is only ever
  sampled *at its own keys*, and `AnimationCurve` returns a key's value unchanged. A single
  keyframe's authored curve therefore reaches the LUT bit-for-bit. Hence 129 keys.
- A fixed key count is also what lets the eight `TextureCurve`s be **built once and mutated in
  place** — `MoveKey` cannot change a key count.
- **`t` is quantised to `ColorCurveBlendSteps` (64).** A rebuild is eight small texture uploads;
  quantising bounds what a long transition costs without bounding what a short one looks like. The
  case that dominates — a stretch held by one keyframe — rebuilds nothing at all, since the two
  frames and the step all stay put.
- Values are clamped to `[CurveMin, CurveMax]` on write, because the curve texture may be
  `R8_UNorm`.

## 7. The editor

One row per channel, built from an index rather than eight copies of the same code (`Core`'s
`ColorCurveChannel` / `ColorCurveChannels`). Each row is a label, a summary, **Edit…** (the shared
`CurveEditorView` modal, which effects already use) and **Clear**.

- A row reads *Neutral* when nothing is authored. Clear is the only way back to null — a curve
  editor cannot express "nothing", so opening one on an untouched channel starts from the neutral
  its null stands for and the first drag makes it real.
- The Clear button exists because of that asymmetry, not for symmetry with anything else.
- Nine localization keys were added (six channel labels, the modal title, Edit…, Clear) plus
  `field_common_neutral`; `field_common_hue-vs-hue`/`sat-vs-sat` were already there.

## 8. Afterbeat interop

`ABEventsImporter.ImportHue` had been **deferred**, and its comment named the blocker exactly:
*"this project's own colour curves have a bug that has nothing to do with the conversion"*. That is
§2. With it fixed, the import is live: Afterbeat's Hue track is one rotation per keyframe, and a
single rotation is exactly a flat `HueVsHue` (`ABPostProcessingMap.ImportHueCurve`, null at zero
rotation for the migrator's reason).

Export is the lossy direction and now says so: a curve that is not flat, and every curve other than
`HueVsHue`, has nothing to convert into, so `ABLevelExporter` reports it through the existing
`Dropped` channel instead of flattening it silently.

## 9. What is not done

- **No `ColorAdjustments` track.** That is where a global hue/saturation slider belongs (§3).
- **No rule bounding a curve's VALUES to 0..1.** `CurveValue` is shared with effects, where a
  particle scale is not in 0..1, and the rule attributes see one property at a time. The provider
  clamps instead; an out-of-range key is legal data that draws as the clamped value.
- **The curve editor still shows Pre/Post Wrap for these curves**, where the field means nothing —
  the consumer overrides it (§4). Hiding it would need the modal to know which field opened it.
