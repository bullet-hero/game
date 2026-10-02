# Afterbeat interop - the mapping standard

> **Status:** reference, kept current. Not the record of one investigation - the interop mapping
> standard the converter is written against, cited from the SDK's `Interop/AfterBeat`.

How this project's level format and **Afterbeat**'s (formerly *Project Arrhythmia*, by Vitamin Games)
were tied together: every number, every rule, and - deliberately given the same weight - every place
where one side has something the other does not.

This is the reference a second reader needs to change the converter without re-deriving it. The
narrative of *why* the folder is shaped the way it is lives in
`Assets/Plugins/BH.SDK/Interop/AfterBeat/README.md`; this file is the table of correspondences
and the ledger of what was left behind.

**Source of the format description**: originally the official wiki, pages `VGD_format`,
`Object_Data`, `VGP_format`, `VGT_format`, `VGM_format`, `Level_folder` (links in the README), read
as of August 2026 - **and, since §10, the game itself.** A decompile of its `Assembly-CSharp` is the
authority on every number and every rule from here on; its shipped scene data (`Afterbeat_Data/
level2`) is the authority on the lists that only exist in the Inspector; a real level measured with a
script is the authority on what actually occurs. The wiki is kept as the map of the territory and is
no longer trusted on a value. Where this file still cites it alone, treat that as unverified.

---

## 1. Where the code is

| Concern | File |
|---|---|
| Entry point, both directions | `Interop/AfterBeat/ABInterop.cs` |
| Wire models (`.vgd`/`.vgm`/`.vgt`/`.vgp`) | `Interop/AfterBeat/Models/` |
| JSON keys | `Interop/AfterBeat/ABNames.cs` |
| Enum tables | `Interop/AfterBeat/ABEnums.cs` |
| Time / lifetime | `Maps/ABTimeMap.cs` |
| Easing | `Maps/ABEaseMap.cs` |
| Shapes | `Maps/ABShapeMap.cs` |
| Themes | `Maps/ABThemeMap.cs` |
| Colours | `Maps/ABColorMap.cs` |
| Values / randomness / rotation | `Maps/ABValueMap.cs` |
| String ids → Guid | `Maps/ABIdMap.cs` |
| Import | `Import/` |
| Export | `Export/` |
| Loss ledger at runtime | `Interop/InteropReport.cs` |
| Generated geometry | `Utils/ShapeSynthUtils.cs` |
| Editor entry (import) | `gen_level_afterbeat`, `Generators/Interop/` |
| Editor entry (export) | `Services.GameEditor`'s `ABFolderService` |

---

## 2. The conversion laws

Six rules decide almost everything. Each is a place where a mistake produces a level that **loads and
plays wrongly** rather than one that fails, which is why each is stated as a law rather than as a
field mapping.

### 2.1 Time is seconds there, frames here

```
frame   = round(seconds × framerate)          // MidpointRounding.AwayFromZero
seconds = frame / framerate
```

Clamped into `[FrameRules.MinFrame, FrameRules.MaxFrame]` = `[0, 999 999]`.

Rounding is to **nearest**, not truncating: an object authored at 1.4999 s belongs on the frame it is
nearly on. The framerate is an import parameter (default 60); it decides how finely the whole file
resolves, and it is the one knob that changes how much is lost. Two keyframes closer together than
one frame collapse - reported as `keys_collided`, later one wins.

On export the framerate is **the level's own**, never the caller's preference: frames are being
turned back into seconds, and reading them at any other rate retimes the level.

### 2.2 A lifetime is a rule there, a span here

Afterbeat stores `st` (start, seconds) plus an autokill rule. This format stores a half-open
`FrameSpan`. Three of the four rules cannot be evaluated without reading the object's own keyframes,
so the conversion is a *resolution*, not a unit change.

| `ak_t` | Name | End time |
|---|---|---|
| 1 | Last KF | `st + max(keyframe.t)` over all four tracks |
| 2 | Last KF Offset | `st + max(keyframe.t) + ak_o` |
| 3 | Fixed Time | `st + ak_o` |
| 4 | Song Time | `ak_o` (absolute) |

Then `FrameSpan(start = round(st×fps), duration = max(1, endFrame − startFrame))`.

**Export always writes `ak_t = 3` (Fixed Time)** - the only rule that expresses a span without
depending on the keyframes inside it, which keeps the export independent of what those keyframes end
up as.

Consequence worth knowing: under `Last KF`, the object dies *as* it reaches its final keyframe, so
that keyframe lands exactly **on** the span's end boundary (`local frame == duration`) rather than
inside it. It is still needed - it is what every frame before it interpolates towards. A key *past*
the boundary would be the real bug.

### 2.3 Keyframe time is object-local on both sides

A keyframe's `t` is measured from its object's own start in Afterbeat, and `Keyframe.Frame` is local
to `Span.StartFrame` here. **They cross unchanged.** This looks like the sort of thing that needs
converting, and converting it is exactly what produces objects that spawn in the right place at the
right moment and then never move.

Level-global event keyframes (`events[*]`) are **absolute** on both sides. Nothing is rebased there
either.

### 2.4 Rotation is degrees-relative there, radians-absolute here

Afterbeat's rotation keyframes are **deltas**: each value is added to the rotation the object already
had. This format stores the absolute angle, in **radians**.

```
import:  accumulated += delta_deg;  angle_rad = accumulated × π/180
export:  delta_deg = (angle_rad − previous_rad) × 180/π;  previous_rad = angle_rad
```

The first key's `previous` is 0 - an object's first rotation keyframe is a delta from no rotation.
Export **sorts the track first**: the format guarantees keyframe frames are unique, not ordered, and
differentiation depends on order.

Camera rotation (`events[2]`) is different: it is absolute degrees there too, so it is only a unit
change, with nothing to accumulate.

### 2.5 Depth is absolute there, `Layer` is parent-relative here

Afterbeat: `d` ∈ `[0, 60]`, default **20**, **smaller draws in front**.
This project: `Layer` ∈ `[-1000, 1000]`, **higher draws in front**, and an object's effective layer is
its own plus every ancestor's.

**The timeline row IS the layer here**, so a layer mapping decides both what draws in front and how
the converted level reads in the editor. `ABOptions.LayerImport` picks the mapping:

| Mode | Order from | Rows from | Notes |
|---|---|---|---|
| `Packed` (default) | depth, strictly, between anything alive at the same time | time - `ABLayoutPacker` | children own `1..N`; a placement is one row, its template's height is its render range |
| `Auto` | depth, one layer per depth used | depth | every object sharing a depth shares a row |
| `OnlyDepth` | depth, fixed: Default `0..−60`, Background `−61..−121`, AbovePlayer `1..61` | depth | the one mode the export is the exact inverse of |
| `OnlyEditor` / `DepthAndEditor` | the source editor's `ed.l`/`ed.b` | same | can run out of range |

Every mode puts the **player line between 0 and 1**: Default at 0 and down, AbovePlayer at 1 and up,
Background below everything Default used. Afterbeat draws every Default object - hitting or not -
behind its player, so that is what the import reproduces; `ABOptions.CollidersAbovePlayer` (off)
switches to this project's own convention instead, where anything that can hurt the player packs at
1 and up.

**`Packed`**, measured on the references (`new-zero-demo` authored here, `weathergirl` imported):

1. Inside a band, **intervals are packed**: a unit takes the first row free for its whole lifetime,
   so rows are reused round-robin and two objects that never share the screen share a row.
2. A **unit** is a root and its non-placement descendants, and a subtree is packed the way the
   level is: siblings farthest-first, each at the lowest offset ≥ 1 above its parent that is free for
   every member's own lifetime, so siblings alive together stack as `1..N` and siblings that never
   meet share a row. Never 0, never negative - **except** the only child of an empty (`AlphaEmpty`/
   `Empty`, which draws nothing): it shares its parent's row at own layer 0.
3. **Strict order, object against object**: an object is placed below every strictly nearer object
   it is on screen together with, and above every strictly farther one. Default is filled
   nearest-first (and, within one depth, longest-lived first), AbovePlayer farthest-first, each unit
   at the free row nearest the player line inside that window. Checking it unit against unit - a
   whole block below any nearer unit alive at any point of the block's life - was the first version:
   a rig living three minutes and emitting four-second bursts pushed everything it ever overlapped
   under its whole height, and Volcano needed ~3400 rows. A unit with no window is placed keeping the
   side that matters (`draw_order_approximated`); one with no free row anywhere in its band takes the
   rows where the fewest of its objects overlap someone (`rows_shared`) instead of piling onto −1000.
4. Templates are packed first, each from layer 1 above `Prefab.Root`; a placement's render range is
   its template's height, and its band is the template's majority band (`band_mixed` otherwise).
5. Spans used for packing are the resolved ones (clipped to the parent); a template's length counts
   keyframes past an object's authored end, exactly as `ABPrefabImporter.MeasureDuration` does - a
   placement packed shorter than it plays shares a row with what it overlaps.
6. Out of `[−1000, 1000]` the layer is clamped and `layers_clamped` reports the count - reachable
   now only by a single unit taller than its band.
7. `ABOpacityHitGate`'s collider children are created after packing at own layer 0, so each
   shares its parent's row.

Layers are still resolved for the whole scope before any object is imported (`ABLevelImporter
.ResolveLayers`), so a child written before its parent finds the right answer; the legacy modes keep
the two-pass `effective − parentEffective` subtraction.

### 2.5.1 A whole number may arrive as a float

Afterbeat writes an integer as `59.0` wherever its own editor happened to hold one in a float field:
an object's `d`, a gradient's `gr`, a parallax animation's `l`/`r`. Newtonsoft refuses that for an
`int` property and throws, taking the **whole document** with it - two of the three levels in the
author's corpus failed to open at all, on their first object, with an error naming a type mismatch.

`ABSerialization` therefore reads every `int` leniently (float and numeric string included,
rounded away from zero) and writes plain integers back. Retyping the fields would be wrong twice
over: they are integers, and the next float-shaped int in a document nobody has read yet would fail
the same way.

### 2.6 Colour is index + opacity there, one polymorphic value here

Afterbeat's object colour is a theme slot index **plus its own opacity**, two independent numbers.
`Color4ThemeRef` here stores only the index and takes alpha from the theme as well, so the pair cannot
be carried by one value. The resolution is a policy, not a technique:

| Source opacity | Result | Consequence |
|---|---|---|
| `≥ 1 − 1/512` | `Color4ThemeRef(slot)` | theme switching keeps working, as in the source level |
| `< 1` | `Color4Value(rgb of slot in the reference theme, alpha)` | the fade is preserved, that object stops following theme changes |

`OpaqueEpsilon = 1/512` - well below one 8-bit step, so a colour authored as 0.999 does not fall down
the literal path for no visible reason.

The **reference theme** is the level's *first* theme. Not "the one the theme track starts on": a
colour is resolved once at import while the active theme changes over time, so there is no single
right answer, and the first is the one an author can predict.

Export reverses it: a `ThemeRef` crosses exactly (`index = slot − paletteBase`, opacity 1); a literal
is matched to the **nearest slot by squared RGB distance** (alpha excluded from the search, since it
travels separately as the opacity half) and reported as an approximation.

---

## 3. The numbers

### 3.1 Object type - `objects[].ot`

**The wiki's table and the files the game writes disagree, and both are read.** The documented table
starts at 4; a real level is mostly `ot = 0`, with 5 and 6 alongside it. Read against the documented
table alone, 0 is "not Hit", so two thirds of a level imports with no collider and plays as scenery -
silently, since nothing on screen looks different. The older numbering is Project Arrhythmia's own
(Normal / Helper / Decoration / Empty / Solid) and agrees with the documented one about meanings.

| `ot` | Afterbeat | This format |
|---|---|---|
| 0 | Normal (legacy) | `ShapeObject`, `ColliderId = ShapeId` |
| 1 | Helper (legacy) | `ShapeObject`, `ColliderId = Null` |
| 2 | Decoration (legacy) | `ShapeObject`, `ColliderId = Null` |
| 3 | Empty (legacy) | plain `RectObject` (no geometry at all) |
| 4 | Hit | `ShapeObject`, `ColliderId = ShapeId` |
| 5 | No Hit | `ShapeObject`, `ColliderId = Null` |
| 6 | Empty | plain `RectObject` (no geometry at all) |

Anything else imports as hitting and is reported (`object_type_unknown`) - the direction that fails
loudly, since a level that cannot be lost looks exactly like one that can. The corpus carries one:
**`ot = 7`**, on 191 objects of one level, drawn (176 of them have a shape) and never text. It is
past the end of both numberings; Solid is the likeliest reading, which is also hitting, so the
default is probably right - but it is a guess until somebody who knows the editor says otherwise.

Export writes **0**, not 4: that is what real levels carry, and 4 means *Solid* in the numbering they
use - an object that pushes the player rather than one that hurts them.

Shape `s = 4` (Text) overrides all of it and produces a `TextObject`.

### 3.2 Shapes - `(s, so)` → `ShapeId`

Most pairs land on a built-in preset because the two libraries grew from the same ancestor: the `_T*`
presets **are** outlines (`T` is how thin) and the `_F*` presets **are** fractions (`F2` half, `F4`
quarter, `F8` eighth).

| `s` | `so` | Afterbeat name | Result |
|---|---|---|---|
| 0 | 0 | Square | `ShapeId.Square` |
| 0 | 1 | Square Outline | `Square_T4` |
| 0 | 2 | Square Outline Thin | `Square_T8` |
| 1 | 0 | Circle | `Circle` |
| 1 | 1 | Circle Outline | `Circle_T4` |
| 1 | 2 | Half Circle | `Circle_F2` |
| 1 | 3 | Half Circle Outline | **synthesized** `RingWedge(24, 0.25, 0.5)` |
| 1 | 4 | Circle Outline Thin | `Circle_T8` |
| 1 | 5 | Quarter Circle | `Circle_F4` |
| 1 | 6 | Quarter Circle Outline | **synthesized** `RingWedge(24, 0.25, 0.25)` |
| 1 | 7 | Eighth Circle | `Circle_F8` |
| 1 | 8 | Eighth Circle Outline | **synthesized** `RingWedge(24, 0.25, 0.125)` |
| 2 | 0 | Triangle | `Triangle` |
| 2 | 1 | Triangle Outline | `Triangle_T2` |
| 2 | 2 | Right Triangle | `RightTriangle` |
| 2 | 3 | Right Triangle Outline | `RightTriangle_T4` |
| 2 | 4 | Triangle Bottom | `Triangle` + pivot `y = 0.5 − 0.288675` |
| 2 | 5 | Triangle Bottom Outline | `Triangle_T2` + the same pivot |
| 3 | 0 | Full Arrow | **synthesized** `Arrow(0.45, 1.0, 0.35)` |
| 3 | 1 | Top Arrow | **synthesized** `ArrowHead(1.0)` |
| 3 | 2 | *PA Logo* | unreachable - the game reads this index as a custom polygon |
| 4 | 0 | Text | `TextObject`, `ShapeId.Null` |
| 4 | 1 | Text New | `TextObject`, `ShapeId.Null` |
| 5 | 0 | Hexagon | `Hexagon` |
| 5 | 1 | Hexagon Outline | `Hexagon_T4` |
| 5 | 2 | Hexagon Outline Thin | `Hexagon_T16` |
| 5 | 3 | Half Hexagon | `Hexagon_F2` |
| 5 | 4 | Half Hexagon Outline | **synthesized** `RingWedge(6, 0.25, 0.5)` |
| 5 | 5 | Half Hexagon Outline Thin | **synthesized** `RingWedge(6, 0.08, 0.5)` |

**The table is the game's own**, read out of `DataManager.GameObjectShapes` in
`Afterbeat_Data/level2` - an Inspector-authored list of categories whose options each carry a
`ValueIndex`, and **the list order is not that index** (Circle Outline Thin is option 4 sitting third
in the list). Family sizes come from `BeatmapObject.IsCustom`, whose one number per family is the
index of that family's custom polygon and therefore also its preset count: Square 3, Circle 9,
Triangle 6, Misc 2, Hexagon 6.

Two consequences worth stating separately. **Triangle has six presets, not four** - `Triangle
Bottom` and its outline are the same isoceles triangle as options 0 and 1, translated up by a third
of their height so the base lies on `y = 0` instead of the centroid (source mesh `y ∈ [0, 0.8625]`
against `triangle`'s `[-0.2875, 0.575]`; this format's `Triangle` preset spans `[-0.288675, 0.57735]`,
i.e. the same convention). That is a **pivot**, not a second mesh, and a pivot is also what keeps
rotation right: over there the object turns about its transform, which for a Triangle Bottom sits at
its base. **And Misc's third entry is unreachable** - its custom-polygon index is 2 while its option
list holds three entries, so the game resolves `(3, 2)` as a polygon and never reaches `PA Logo`. The
importer defers to the index for the same reason, falling through to the table when there is no `csp`.

**Outline widths were measured too, and three of them were wrong.** Every outline in both libraries
is the shape's outer loop plus an inner loop scaled about the centroid, so one number describes each:
`inner / outer`, higher being thinner. This format's ladder is `_T2` = 0.50, `_T4` = 0.75,
`_T8` = 0.875, `_T16` = 0.9375 - except `RightTriangle_T*`, which is not a uniform family and runs
0.509 / 0.671 / 0.715 / 0.735.

| Afterbeat outline | its ratio | preset | its ratio | |
|---|---|---|---|---|
| Square Outline | 0.750 | `Square_T4` | 0.750 | exact |
| Circle Outline | 0.750 | `Circle_T4` | 0.750 | exact |
| Hexagon Outline | 0.700 | `Hexagon_T4` | 0.750 | nearest |
| Square Outline Thin | 0.900 | `Square_T8` | 0.875 | nearest - was `_T16`, two rungs off |
| Circle Outline Thin | 0.900 | `Circle_T8` | 0.875 | nearest - was `_T16` |
| Hexagon Outline Thin | 0.910 | `Hexagon_T16` | 0.9375 | nearest |
| Triangle Outline | 0.6075 | `Triangle_T2` | 0.500 | nearest - was `_T4` (0.75), on the wrong side |
| Right Triangle Outline | 0.6284 | `RightTriangle_T4` | 0.671 | nearest by a wide margin |

The two triangles are still visibly approximate: their real width falls between two rungs, and closing
that needs a ring generated at an arbitrary width from a preset's own outline - which this library
cannot do, since it knows a preset by id and never sees its geometry. Everything else is exact or
within one rung. The synthesized wedges use the same measured numbers, which is why a hexagon's is
0.30 rather than the circle's 0.25 - building them all at a quarter drew the half-hexagon outline
visibly thinner than the full hexagon outline beside it.

Seven pairs have no preset, and every one is a **combination** the built-in library never made - an
outline of a fraction, plus the two arrows. They are generated by `ShapeSynthUtils` and stored in
`Level.Resources.CompositeShapes`, addressed by a Guid derived from the `(s, so)` pair - so a level
using half-circle outlines four hundred times gets **one** shape resource, and re-importing the same
level gets the same id. Constants: `RoundSides = 24`, `OutlineThickness = 0.25`,
`HexagonOutlineThickness = 0.30`, `ThinOutlineThickness = 0.09` - all three measured off the
source meshes, not chosen (see the outline table below).

### 3.2.1 Custom polygons - `csp`

A shape family's option list ends with a **custom polygon**, and an object using one carries its
parameters in `csp`: five floats, `[sides, roundness, thickness, slices, inverted]`. The pair `(s,
so)` for it is family-specific and outside the table above, so the rule is "a pair with no preset,
plus `csp`" rather than a list of pairs - which also means a preset pair wins over a stale `csp` left
behind by an object that used to be custom.

| Parameter | Range in the corpus | Crosses as |
|---|---|---|
| sides | 3-32 | the polygon's own side count |
| roundness | 0-1 | **nothing** (`shape_roundness`) - rounding corners is a different generator |
| thickness | 0-1 | 1 is filled, less is a ring of that width |
| slices | 1-sides | `slices / sides` of a full turn, i.e. a wedge |
| inverted | 0 or 1 | **nothing** (`shape_inverted`) - a hole needs a winding rule this geometry has none of |

So a 32-sided shape with thickness 0.3 and 14 slices becomes `RingWedge(32, 0.3, 0.4375)`, and the
result lands in `Level.Resources.CompositeShapes` like every other synthesized shape. Its id is
derived from the **parameters**, not from the `(s, so)` pair: one pair stands for every custom
polygon in a level, so deriving from the pair would give a level's fifty different custom shapes one
geometry. Reported once as `shape_custom_polygon`.

**No Afterbeat shape is lost on import.** The reverse is not true - see §5.

> The two arrow presets this project used to ship (`79_Arrow`, `80_CroppedArrow`) were **removed**
> when this converter landed. The built-in library is now exactly the 78 shapes `ShapeId` names, and
> an arrow arrives as level-authored geometry instead. A level carrying its own geometry works in
> every build; a 79th preset would have to exist in all of them.

### 3.3 Easing - `ct` (a **name**, not a number)

The two vocabularies overlap but neither contains the other, and both gaps are real.

Shared, exact both ways (20 values):
`Linear`↔`Linear`, `Instant`↔`Constant`, and `In/Out/InOut` × `Sine`, `Quad`, `Expo`, `Circ`, `Back`,
`Elastic`.

| Direction | Gap | Resolution | Report code |
|---|---|---|---|
| import | `InBounce`/`OutBounce`/`InOutBounce` | → `In/Out/InOut Elastic` (both overshoot and settle; `Back` overshoots once and stops, which reads as a different motion) | `ease_bounce` |
| export | `In/Out/InOut Cubic` | → `Quad` (one power down, the only one available) | `ease_polynomial` |
| export | `In/Out/InOut Quart`, `Quint` | → `Expo` (the steepest curve Afterbeat has) | `ease_polynomial` |
| both | anything unrecognised | → `Linear` | `ease_unknown` |

A test asserts every one of the 29 `EaseType` values produces a name Afterbeat's reader knows - an
unknown name would make the whole file unreadable, not just that keyframe.

### 3.4 Randomization - `r` + `er[0..2]`

Afterbeat randomizes by carrying a type plus three spare numbers (`Random X`, `Random Y`,
`Interval`) beside the value. This format randomizes by storing a **different kind of value**.

| `r` | Name | Result | Exact? |
|---|---|---|---|
| 0 | None | `FloatValue` / `Vector2Value` | yes |
| 1 | Linear | `FloatMinMax(v, v+r)` / `Vector2Rect`; with `er[2] > 1e-4` the `*Step` variant | yes |
| 3 | Toggle | `FloatMinMaxStep(min, max, step = width)` - the step equals the whole range, so exactly the two ends are reachable | yes |
| 4 | Relative | **dropped**, value used with no randomness | no |
| 2 | *absent from the wiki's own table* | dropped, reported as unknown | no |

`Relative` adds to the *previous keyframe's roll*, i.e. it is a stateful generator. This format
resolves randomness **by address** (`Hash(seed, frame, layer, span start, track, channel)`) and has
no previous roll to add to, so it cannot cross at all. Report code `random_relative`.

Export collapses every random value to the **midpoint** of its range (`random_resolved`).

### 3.5 Theme slots - `.vgt` (34 colours) → `ThemeData.Matrix` (64 slots)

This is the one part of the two formats that already agreed before either knew about the other:
`ThemeData`'s slot layout is Project Arrhythmia's own convention. Both directions are **lossless
except alpha**.

Slot numbers in `ThemeData`'s comment are **1-based**; the array is not. The constants below are
array indices.

| `.vgt` key | Count | Array index | Documented slot |
|---|---|---|---|
| `base_gui` | 1 | 1 | 2 - GUI |
| `base_gui` (again) | - | 0 | 1 - fallback |
| `base_bg` | 1 | 2 | 3 - Background |
| `pla[0..3]` | 4 | 3-6 | 4-7 - Players |
| `base_gui_accent` | 1 | 7 | 8 - Tail |
| - | - | 8-15 | free |
| `obj[0..8]` | 9 | 16-24 | 17-25 - objects |
| - | - | 25-31 | free |
| `bg[0..8]` | 9 | 32-40 | 33-41 - parallax |
| - | - | 41-47 | free |
| `fx[0..8]` | 9 | 48-56 | 49-57 - effects |
| - | - | 57-63 | free |

The **fallback slot takes the GUI colour** rather than staying white: it is what an unresolvable index
renders as, and a white fallback in a dark level reads as a bug rather than as a missing reference.

Colours are `"RRGGBB"` - six hex digits, no `#`, **no alpha**. Import always reads alpha 1; export
always drops whatever alpha a slot carried (`theme_alpha`). Transparency in Afterbeat is a property
of a colour *keyframe*, never of a theme.

### 3.6 Palettes - which index means what

The same `0` is the first object colour on an object, the first parallax colour on a background, and
the first effect colour inside a bloom keyframe. Context, not the number, decides.

| Palette | Base index | Count |
|---|---|---|
| Objects | 16 | 9 |
| Parallax | 32 | 9 |
| Effects | 48 | 9 |
| Players | 3 | 4 |

An out-of-range index **clamps inside its own palette**, never into a neighbouring one - a bad object
colour should read as the wrong object colour, never as an effect colour.

### 3.7 Level-global event tracks - `events[0..13]`

The arrays have no names in the file; their meaning is their **index**.

| # | Afterbeat | `ev` layout | This format |
|---|---|---|---|
| 0 | camera move | `[x, y]` | `CameraEvents.Positions` |
| 1 | camera zoom | `[zoom]` | `CameraEvents.Zooms` |
| 2 | camera rotation | `[deg]` | `CameraEvents.Rotations` (× π/180) |
| 3 | camera shake | `[intensity]` | `CameraEvents.Shakes`, speed = 20, per-axis = 1 |
| 4 | theme | `evs: [themeId]` - **a string, under its own key** | `GameEvents.Themes` |
| 5 | chromatic | `[intensity, 0]` | `PostProcessing.Chromatics` |
| 6 | bloom | `[intensity, diffusion, colourIdx]` | `PostProcessing.Blooms` |
| 7 | vignette | `[intensity, smoothness, round, 0, cx, cy, colourIdx]` | `PostProcessing.Vignettes` |
| 8 | lens distortion | `[intensity, cx, cy]` | `PostProcessing.Lenses`, multiplier = (1,1), scale = 1 |
| 9 | grain | `[intensity, 0, size, mix]` | `PostProcessing.Grains` - **only intensity** |
| 10 | gradient overlay | `[intensity, rotation, colourB, colourA, mode]` | **nothing** |
| 11 | glitch | `[intensity, width, speed]` | `AnalogGlitches` **and** `DigitalGlitches`, intensity only |
| 12 | hue | `[hue, 0, 0]` | `PostProcessing.ColorCurveses` - hue only |
| 13 | player force | `[fx, fy, 0]` | **deferred** - see §4 |

**Track 4 does not use `ev` at all.** A theme keyframe writes its id under **`evs`**, a separate
string array, and carries no `ev`. Reading it out of `ev` - which is what the format's description
implies - finds an empty array, so every theme change resolves to no theme, and a level whose colours
are all theme references renders white. That was live until a real file was measured. The payload is
still a `JArray` rather than a `float[]` for the same reason it always was, and `VgdEventKeyframe`
now carries both arrays; `GetString` reads `evs` first and falls back to `ev`.

**Every numeric value on tracks 5-12 crosses on its own scale** (`ABPostProcessingMap`, and
the superseded `Docs/Plans/AFTERBEAT_POST_PROCESSING_SPEC_COMPLETED.md`). The source ranges are Project
Arrhythmia's inspector ranges and this format's are the URP volume's own; passing them through
untouched clamps at the far end, which is a level that renders wrong while every value in it is
legal. A real level's lens intensity of −30 arrived as a permanent maximum fisheye, and its bloom
diffusion of 7 was not even a value the model may hold.

| Value | Afterbeat | Here | Import |
|---|---|---|---|
| bloom intensity | 0-50 | 0-10 | `x / 5` |
| bloom diffusion → scatter | 5-30 | 0-1 | `max(x, 5) / 30` |
| chromatic | 0-8 | 0-1 | `x / 8` |
| vignette intensity | 0-100 | 0-1 | `x / 100` |
| vignette smoothness | −25-25 | 0.01-1 | `max(x, 0.02) / 2`, saturating past 2 |
| lens intensity | ±80 | ±1 | `x / 80` |
| lens centre | ±0.5 (from the middle) | 0-1 (from the corner) | `clamp01(x + 0.5)` |
| hue | 0-360° | 0-1 (`HueVsHue`) | `repeat(x / 360 + 0.5, 1)` |

The scatter formula is **direct**, deliberately differing from the specification's reciprocal: that
one answers 6 at the low end of the source range and 1 at the high end, so after clamping every legal
input becomes maximum scatter and the parameter stops existing. Export undoes each of these exactly -
a drifting round trip is the failure mode for the one person most likely to make one.

Hue is the one track that stopped being a loss: this format has no hue effect, but its colour curves
carry a Hue vs Hue control that does the same thing, with 0.5 meaning "unchanged" - which is why a
source rotation of zero must land exactly on the midpoint rather than on 0.

Note the documented gap at `ev[3]` of the vignette, which the format itself says is always 0.

### 3.8 Prefab type - `.vgp type`

| 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Character | Character Parts | Props | Bullets | Pulses | Bombs | Spinners | Beams | Static | Misc 1 | Misc 2 | Misc 3 |

Read on import (into nothing - this format has no prefab category), and **always written as 9
(Misc 1)** on export. The legacy `.lsp` numbering is different and is not read by anything here.

### 3.9 Metadata - `.vgm`

| Enum | Values |
|---|---|
| `song.difficulty` | 0 Basic, 1 Moderate, 2 Advanced, 3 Expert, 4 Master |
| `artist.link_type` | 0 Spotify, 1 Soundcloud, 2 Bandcamp, 3 Youtube Music, 4 Newgrounds |
| `references.game.id` | 0 None, 1 Custom, 2 ADOFAI, 3 1000xRESIST, 4 WindowKill |
| `beatmap.visibility` | 0 Public, 1 Friends, 2 Private |
| `song.cam_jiggle` | 0 Player Selected, 1 Force Jiggle, 2 Force No Jiggle |

The artist link is a **fragment, not a URL**; import expands it through the service's own template
(e.g. Bandcamp → `https://{link}.bandcamp.com`) into `Author.Url`, because that is what an `Author`
here holds.

What crosses: `song.title` → `LevelName`, `song.description` → `LevelDescription`,
`creator.steam_name` → first author, `artist.name` + link → second author.

### 3.10 Editor-block enums (read, mapped to nothing)

`editor.general.test_mode` (0 Zen / 1 Normal), `outline_mode` (0 Standard / 1 Reduced / 2 None),
`triggers[].event_trigger` (0-6), `triggers[].event_type` (0-16, sparse - 10, 14 and 16 are real),
gradient `overlay mode` (0-3). The two trigger ranges were transcribed from the wiki as 0-5 and
0-11 and are wider than that in real levels; nothing consumes them, so this is a documentation
correction rather than a behaviour one.
Transcribed so a round trip does not drop them; nothing here consumes them.

---

## 4. Identity - how ids cross

**Themes and prefabs** are named by arbitrary **strings** in Afterbeat and by **Guid** here. A fresh
Guid per import would work exactly once: re-importing the same level, or importing a `.vgt` and then a
`.vgd` that references it, would produce two different ids for the same thing and every reference
between them would dangle.

So the Guid is **derived**:

```
guid = SHA-256("afterbeat.theme\0" + sourceId)[0..16]        // likewise .prefab, .shape
```

Deterministic across runs and machines - the same shape as a name-based UUID. SHA-256 truncated
rather than MD5: nothing here is a security claim, but a hash with published collisions is a bad
default to leave next to a file format.

On export a Guid's own `"N"` text is written back as the string id, which is stable across exports of
the same level - which is what the theme keyframes referencing it need.

**Objects** are numbered here and named by string there. Import mints ids from the scope's own counter
in document order, in a **first pass over the whole list**, because a child may be written before its
parent. Export stringifies `ObjectId.value`.

**Reserved parents**: `p_id == "camera"` ↔ `ObjectId.Camera` (−1) crosses exactly. An id nothing
minted becomes a root (`parent_missing`).

---

## 5. What is skipped - Afterbeat → this format

Ordered by how much an author will notice. Every row has a report code and appears in the
`InteropReport` the editor prints after an import.

### 5.1 Gameplay features with no equivalent

| Thing | Code | Note |
|---|---|---|
| **Triggers** (all 6 activators × 12 events: VN ink/timeline, player bubble/location/dash/movement, BG spin/move, time goto/speed) | `triggers` | a whole scripting subsystem this format does not have |
| **Screen-gradient overlay** (`events[10]`) | `event_gradient` | `GameEvents.Backgrounds` is one colour, not two with a rotation, so there is nowhere to put one |
| **Player force** (`events[13]`) | `event_player_force` | **DEFERRED, not dropped, and no longer skipped**: the track is imported onto `PlayerEvents.Velocities`, which the format now carries (`Velocity`, a `Vector2` force per keyframe, zero meaning "leave them alone"). The player does not apply it yet, so the level arrives complete and plays as if the track were not there. `VelocityPoints` - the radial half - has no Afterbeat counterpart in either direction. |
| **Per-axis parent inheritance** (`p_t`, e.g. `"100"` = position only) | `parent_channel_mask` | this format inherits position, scale and rotation together |
| **Parent time offsets** (`p_o[3]`, seconds) | `parent_time_offset` | a child cannot lag its parent here |
| **Radial gradient** (`gt` 3, 4) | `gradient_radial` | fills flat with the ramp sampled at the box's own corner distance, which is NOT always the start colour - measured over five workshop levels' 445 radial gradients, 59% land on the start colour, 29% on the end colour and 12% between the two, where `ABOptions.BakeGradientCorners` decides whether they bake or snap |
| **Depth of field** on the background | `parallax_depth_of_field` | |

### 5.2 Partial conversions

| Thing | Kept | Lost | Code |
|---|---|---|---|
| Linear gradient (`gt` 1, 2) | start + end colour as a two-corner `ColorHorizontalKey` | rotation `gr`, scale `gs` | `gradient_linear` |
| Film grain | intensity | size, mix (this format's grain has a preset + an intensity) | `grain_shape` |
| Glitch | intensity, driving both the analog and digital effects | width, speed | `glitch_split` |
| Camera shake | intensity | nothing - Afterbeat carries no rate; speed 20 and per-axis 1 are this engine's own | - |
| Bounce easing | the motion's character | the exact curve | `ease_bounce` |
| Global hue shift (`events[12]`) | the rotation, on `ColorCurves.HueVsHue` | nothing - the source track carries no saturation, and the curve's midpoint means "unchanged" | `event_hue_curves` |
| Object origin (`o`) | converted to `Pivot` as `0.5 − origin` | **this is an assumption**; the two measure the same idea from opposite sides. Objects with a non-centred origin are worth checking by eye | `origin_pivot` |
| Text | the string, verbatim | inline TMP-style tags (`<align>`, `<color>`, `<size>`, …) are kept as **literal text**, not interpreted | `text_inline_tags` |
| Text typeface | the `<font>` tag's own name, mapped onto this game's nearest font preset and written onto the object, and back out as a tag on the front of the string (`ABFontMap`) | the tag itself, weight, and any second typeface a string switched into - one object carries one font, so the one covering most of the characters wins; outward, a font the level ships itself has no name Afterbeat could resolve | `text_font_tag`, `text_font_mixed`, `text_font` |
| Parallax layers | objects, colour, static transform, the loop baked into keyframes | per-layer depth as a *parallax factor* (this format has no camera-relative depth - layers only order themselves), and the layer's palette override is applied once at import rather than staying live | - |
| Marker | frame, name, description | colour. Afterbeat's `c` is an index into the editor's own note palette, which the wiki does not publish, so it cannot be resolved to a colour - every imported marker is white | - |
| Checkpoint | frame, name, **respawn position** (`Space = World`) | nothing. Afterbeat has no active flag or colour on a checkpoint; both are invented here (`Active = true`, white) | - |

### 5.3 Capacity truncations

This format caps things Afterbeat does not. Each truncation is reported.

| Cap | Value | Behaviour | Code |
|---|---|---|---|
| keyframes per track | `LevelRules.MaxObjectKeys` = 32 | the tail is dropped - **truncated, not thinned**, because dropping every other key changes the motion everywhere while cutting the tail leaves everything before it exactly as authored | `keys_over_cap` |
| markers | 1024 | rest dropped | `markers_over_cap` |
| checkpoints | 128 | rest dropped | `checkpoints_over_cap` |
| prefabs | 64 | rest dropped, with their placements | `prefabs_over_cap` |
| parallax loop keys | `MaxParallaxLoopKeys` = 32 | the loop is baked as far as it fits and then stops | `parallax_loop_truncated` |
| two keys on one frame | - | later wins (`RuleCollectionUnique` forbids duplicates); a higher framerate keeps them apart | `keys_collided` |

### 5.4 Editor bookkeeping, dropped without a report

Not worth a line each in a report an author reads - none of it affects how a level plays or looks:

`editor.general.*` (complexity, theme, test_mode, text_select_objects, text_select_backgrounds,
outline_mode, collapse_length), `editor.grid.*`, `editor.preview.*`, `editor.autosave.*`,
`editor.bpm.snap.*` (plus `bpm_snap`, `bpm_snap_fraction`, `snap.object_keyframes`, `snap.events`,
which a real file carries and the wiki does not list), `editor_prefab_spawn` (six hotkey slots), and
per-object `ed` (lock, collapsed, timeline tint `tc`/`bgc`, bin, editor layer, and `to`, the editor's
own ordering).

**`annotations` is the one thing in this neighbourhood that IS reported** (`annotations`): a level
carries hundreds of them and they are freehand notes the author drew, not bookkeeping a tool wrote.
They have no equivalent here.

One key is genuinely unexplained: **`rl` on an object**, always `1` wherever it appears, in about a
tenth of a real level's objects. It survives a round trip through the extension data and is read by
nothing, because a constant carries no signal about what it means.

All of it **survives a `.vgd → model → .vgd` round trip** via `[JsonExtensionData]`; it is only absent
from the *converted* level.

### 5.5 Metadata

Dropped: `beatmap.workshop_id`, `beatmap.visibility`, `beatmap.changelog`, `beatmap.date_edited`,
`beatmap.game_version`, `song.difficulty`, `song.cam_jiggle`, `references.game`
(codes `meta_workshop`, `meta_changelog`, `meta_difficulty`).

Left **unset rather than guessed** (`meta_licensing_unset`): licence, age rating, per-resource
attribution. Nobody can infer a licence from a level file.

### 5.6 Structural gaps worth naming

- **Audio.** Afterbeat has no reference to its song anywhere in either document - the file just sits
  in the folder. The host that opened the folder supplies the file name; the track is built there,
  not in the importer. No song found → `audio_missing`, and the level imports without audio.
- **Level length.** Afterbeat stores none: a level is as long as its song, and this library cannot
  open a song. The timeline is **measured** as the furthest of every object lifetime, checkpoint,
  marker and event keyframe, plus a `TailFrames = 60` tail.
- **Prefab placements are not materialized.** The SDK writes templates and placements; the copies that
  actually draw are made by `Core`'s `PrefabMaterializer`, which lives in the Unity project. The
  editor does this once, right after the import (`placements_need_materializing`). An import used
  somewhere without a materializer produces a level whose prefabs are in the file and invisible on
  screen - the same state a placement created by hand is in.
- **A placement's own start is `t`**, a key the wiki's tree omits entirely, and it is what times
  everything inside it: a template's objects are authored relative to the placement, and
  `PrefabMaterializer` shifts every copy by the placement's span start. Read as zero - which it was,
  the field not existing on the model at all - a level's whole prefab library plays in its first
  second. The placement's *length* is the template's own, not the level's: spanning the level would
  also work (a child must lie inside its parent, and a level-long parent cuts nothing short) but
  gives every placement a clip covering the whole timeline.
- **A template's own length covers its KEYFRAMES, not just its objects' spans.** A keyframe is local
  to its object's span and may sit past that span's end - under the source format's "die on the last
  keyframe" rule the final key lands exactly ON the end boundary. Measuring spans alone produced
  templates whose own keyframes were out of range the moment the level was validated (32 findings on
  one real level).
- **A template object parented to the camera becomes a root of the template**
  (`parent_camera_in_prefab`). The source format allows it; a template here has no camera, and
  keeping the reference makes a template this format's own rules reject.
- **A placement naming a template this level does not have is dropped** (`placement_prefab_missing`),
  which is what Afterbeat itself does on load. Real levels carry dozens - a level with 72 prefabs
  loses 8 to `MaxPrefabs` and 63 placements with them.
- **Prefab lead time** (`.vgp o`) has no equivalent (`prefab_lead_time`); a placement starts where it
  sits. **Preview images** are not decoded (`prefab_preview`) - the SDK has no image loader.
- **Nothing is imported into** `GameEvents.ScreenLimits`, `GameEvents.Backgrounds` or `PlayerEvents`.
  Afterbeat has no screen limit and no player toggles; its background colour arrives through the
  theme's `base_bg` slot instead of as a `Backgrounds` keyframe track.

---

## 6. What is skipped - this format → Afterbeat

Export is lossy **by construction**: this format grew past the one it writes to. What the exporter
owes the author is therefore not fidelity but honesty, so every one of these is reported.

### 6.1 Whole subsystems with no destination

| Thing | Code |
|---|---|
| **Particle effects** - `EffectObject`s and `Level.Resources.Effects` | `effects`, `effect_resources` |
| **Audio, entirely** - the track list, per-track offsets, `Speed`, `AudioLayer` and all 11 DSP effects. An Afterbeat level is *one song file in a folder*. The song is **not copied** by the export; put it in the folder by hand | `audio_tracks` |
| **Level-authored geometry** - `Level.Resources.CompositeShapes`. Those objects fall back to a Square | `shape_resources`, `shape_not_representable` |
| **Textures** - Afterbeat objects carry no image | `texture_resources` |
| **Anchors** - `AnchorsMin`/`AnchorsMax` | `anchors` |
| **Per-character text effects** - `Fillments`, `Appearings` | `text_effects` |
| **Licensing** - licence, age rating, per-resource attribution. Worth naming separately: an exported level arrives elsewhere with its attribution stripped, which is a licensing problem rather than a rendering one | `meta_licensing` |

### 6.2 Reduced to something smaller

| Thing | Reduced to | Code |
|---|---|---|
| Two-corner colours (`ColorHorizontalKey`/`ColorVerticalKey`) | **kept** - an Afterbeat object has a gradient of its own (`gt = 1` plus a second slot in the keyframe's third value), so only a vertical one's direction is lost | `gradient_direction` |
| Four-corner colours (`Color4X4Key`) | the average of the corners - that side's gradient has two ends, not four | `color_corners_flattened` |
| Random values (`FloatMinMax`, `Vector2Rect`, `Vector2Circle`, …) | the midpoint of the range | `random_resolved`, `color_random_resolved` |
| Literal colours | the nearest slot of the reference theme | `color_literal_matched` |
| Theme slots outside a palette (the free bands) | the palette's first entry | `color_theme_slot_outside_palette` |
| An animated `Pivot` | its first keyframe (Afterbeat's origin is a static field) | `pivot_animated` |
| `Scales` (this format has both a size **and** a scale multiplier) | dropped; only `Sizes` becomes Afterbeat's scale | `scale_track_dropped` |
| Beat segments | the **first** one only - Afterbeat stores one tempo per level | `beats_single_tempo` |
| `Checkpoint.Space` other than `World` | exported as if it were world-space | `checkpoint_space` |
| A collider that differs from the drawn shape | the drawn shape (Afterbeat hits objects with what they are drawn as) | `collider_differs` |
| Localized `IString` text | empty | `text_localized` |
| Authors past the second | dropped - Afterbeat records one creator and one artist | `meta_authors` |
| `AnalogGlitch` + `DigitalGlitch` | one glitch keyframe, keeping the digital intensity | `glitch_merged` |
| `ColorCurves` | its hue half, on Afterbeat's own hue track; saturation has no counterpart | `color_curves_hue_only` |
| Post-processing with no counterpart: MotionBlur, LiftGammaGain, ShadowsMidtonesHighlights, WhiteBalance | dropped | `postprocessing_unsupported` |

### 6.3 Skipped outright

- **Inactive objects.** Afterbeat has no `Active` flag, so an object turned off here would silently
  become a visible one. It is skipped instead (`inactive_objects`) - a level that plays differently is
  worse than one missing a decoration the author had already turned off.
- **Prefab placements**, as placements. Export is **flat**: a placement draws nothing here by itself
  (`PrefabMaterializer` writes real, permanently id'd copies into the level, and those are ordinary
  objects the export already writes), so writing the placement as well hands Afterbeat a second copy
  to expand on load and every prefab in the level draws twice. Exporting the copies is also the more
  faithful half - a per-instance override is already baked into the copy it belongs to, and an
  Afterbeat placement cannot express one at all. Reported as `prefabs_flattened`; a placement that
  was never materialized owns no objects to export and is reported separately
  (`placement_not_materialized`). Templates are still written into `prefabs[]`, as a library.
- **Parents Afterbeat cannot name**: `ObjectId.LocalPlayer`, `ObjectId.PrefabRoot`. Those objects
  export as roots (`parent_unresolvable`).
- **Not exported, and each one now says so**: `GameEvents.ScreenLimits` (`screen_limits`),
  `GameEvents.Backgrounds` (`backgrounds`), `PlayerEvents` (`player_events`), `LevelSettings.Seed`
  (`seed`), `ShapeObject.ShaderType` (`shader_type`), `TextObject`'s font resource (`text_font`),
  font size (`text_font_size`), appearing mask (`text_appearing_mask`), alignment and word wrap
  (`text_layout`), `Marker`/`Checkpoint` colour (`event_colors`), `Checkpoint.Active`
  (`checkpoint_inactive`), prefab category (`prefab_type`, always Misc 1). None of these is a
  conversion that could be got wrong, which is exactly why the whole list used to leave no trace: an
  export that says nothing reads as an export that lost nothing.
- `Level.Hints` is the one thing deliberately left silent - a cache of what the level needs, rebuilt
  on load, advisory by definition.
- **Cover art IS written** when the level has a `logo.jpg`: Afterbeat reads it from beside the level
  file rather than from the metadata, so the file itself is the only way to carry one (`meta_logo`
  stays informational). A level whose art is a `.png` travels without one rather than with a
  mislabelled file. On the way IN both `level.jpg` and the `cover.jpg` real workshop folders ship are
  probed.

### 6.4 Range mismatches

| Value | Here | There | Effect |
|---|---|---|---|
| draw order | `Layer` ∈ [−1000, 1000] | `d` ∈ [0, 60] | a level using the whole range loses ordering **at the extremes**, not everywhere |
| easing | 29 curves | 23 curves | see §3.3 |
| shapes | 78 presets + arbitrary authored geometry | 25 fixed + custom polygons | see §6.1, §3.2.1 |
| object size | ±10000, the same range a position has | unbounded in practice | none - the cap here was ±100 until a real level proved sizes to 820 ordinary |
| prefabs per level | `LevelRules.MaxPrefabs` = 64 | unbounded | a level with 72 loses 8 templates and every placement of them |
| themes | 64 slots, RGBA | 34 colours, RGB | the free bands and all alpha are unreachable |

---

## 7. Known unknowns

Gaps in the **description**, not in the converter. Each is a place where a real level may carry
something this mapping has never seen.

1. ~~**`Object Data` is marked `{{Proofread}}`** and its shape table is behind the game.~~
   **Answered by a real corpus**: the custom polygon lives under **`csp`**, five floats in the order
   the editor lists them - sides, roundness, thickness, slices, inverted. It is used heavily (3824
   objects across three levels), and every one of them used to import as a Square. See §3.2.
2. **`Level folder` is a stub.** File names (`level.vgd`, `level.jpg`, the song as `.ogg`/`.mp3`/
   `.wav`) were recovered from version-history pages, not from a specification. The host **probes**
   for them rather than assuming them; the metadata file is found by its `.vgm` extension because its
   name is documented nowhere.
3. **Randomization type `2`** is missing from the wiki's own table. A file carrying it is genuinely
   unknown, not a member nobody wrote down.
4. ~~**`prefab_objects` entries carry no time** in the wiki's tree.~~ **Answered by a real file**: the
   time is there, under `t` rather than the `st` an object uses. See §5.6.
5. **`editor.bpm.BPMValue`** duplicates `bpm_value` and is documented as possibly unused. Both are
   carried so a round trip does not decide which was right.
6. **Four `.vgm song` fields** (`bpm`, `time`, `preview_start`, `preview_length`) are documented as
   unused constants. Transcribed, read by nothing.

**This is why every wire model carries `[JsonExtensionData]`.** Unknown keys survive parse and write,
so a `.vgd → model → .vgd` round trip is lossless even for what this build has never heard of - and
that round trip is a real test rather than a comparison of the subset the models happen to know.

---

## 8. Open work

1. **Custom polygon shapes** (§7.1) - the corpus is what will reveal their keys. Once known, they are
   a `ShapeSynthUtils.Polygon`/`Ring` call away, since the generators already take sides, thickness
   and fraction as parameters.
2. **Object origin → pivot** (§5.2) is an assumption stated as a rule. A real level with off-centre
   origins is what confirms or corrects it.
3. **`rl`** (§5.4) - an object key that is always `1`. Needs a level that sets it to something else,
   or the editor UI it belongs to, before it can mean anything.
4. **Camera scale.** A real level's `cam_zoom` runs 7-34 against Project Arrhythmia's default of 20,
   while `ZoomKey` here is a visible-area multiplier defaulting to 10 - which looks like a factor of
   two. Nothing in the specification covers the camera, and positions and object sizes cross raw and
   appear consistent with each other, so this is a thing to look at rather than a conversion to add.

## 9. Verifying against real content

No Afterbeat level lives in this repository - it is other people's user content, and the SDK is a
public MIT library. `Tests/Interop/AfterBeat/ABCorpusTests` reads a folder named by the
`BH_AFTERBEAT_CORPUS` environment variable (point it at the `afterbeat` folder beside the game's own
saves) and, for every `.vgd`/`.vgt`/`.vgp` under it, asserts: it parses, it converts, the result passes
`ValidationFacade` with no error-level issue, and it exports back. With the variable unset or the
folder empty the fixture **passes having checked nothing** and says so in the log - a corpus that is
legitimately absent must not be a red suite.

**As of the first real corpus run** (12 documents, three workshop levels, 813-1840 objects each) all
four fixtures pass: every document parses, imports, validates with no error-level finding, and
exports back. Getting there took five fixes nothing in this folder's hand-written fixtures could have
prompted - the lenient int reader (§2.5.1), template lengths covering keyframes, the camera parent
inside a template, placements naming absent templates (all §5.6), and raising this format's own size
cap to match its position range (§6.4). One key is still unread (`rl`, §5.4) and one object type is
still a guess (`ot = 7`, §3.1).

`Corpus_UnknownKeys_AreListed` is the other half, and the one that pays off fastest: it walks every
wire model's `[JsonExtensionData]` and lists the keys no model here reads, per node type. It asserts
nothing - an unknown key is the format being larger than this transcription of it, not a defect - but
it is what found `evs`, a placement's `t` and `csp`, three silent level-breaking conversions that
every hand-written fixture in the folder passed straight over. Run it after any corpus grows.

The symptoms to look for by eye, each pointing at exactly one law in §2:

| Symptom | Broken law |
|---|---|
| objects appear correctly and never move | §2.3 - keyframe locality |
| objects spin at thousands of degrees | §2.4 - degrees written as radians |
| a whole parented hierarchy draws at the wrong depth | §2.5 - absolute depth read as a local layer |
| the level plays too fast or too slow | §2.1 - the wrong framerate on export |
| fades are gone, everything is fully opaque | §2.6 - the opacity branch |

And the ones a real level actually produced, each a key or a scale rather than a law - which is why
none of them is in the table above and all of them were found by measuring a file instead of reading
about one:

| Symptom | Cause |
|---|---|
| every object is white | §3.7 - the theme track's `evs` payload, so the level has no active theme |
| most of the level plays in its first seconds | §5.6 - a placement's `t`, so every prefab starts at zero |
| nothing can kill the player | §3.1 - `ot = 0` read as "not Hit" |
| a permanent maximum fisheye | §3.7 - lens intensity read at Afterbeat's own ±80 scale |
| the timeline is one row of several thousand clips | §2.5 - no layer spread, and depth mostly left at its default |

---

## 10. The correction pass - what the game said that the wiki did not

Everything above §10 was derived from the wiki plus one measured level. This section records the
round that replaced that with the game's own code and data, and it exists because most of what it
found was **silently wrong rather than missing**: a level loaded, played, and looked subtly or badly
different, with nothing in the report to say so.

Three sources, in descending order of authority:

1. a decompile of `Assembly-CSharp` (`BeatmapObject`, `DataManager`, `EventManager`,
   `ObjectManager`, `LSEffectsManager`, `ObjectHelpers`, `VGEnumConverter`, `LSAnimationConverter`);
2. the game's shipped scene data, `Afterbeat_Data/level2`, which holds the Inspector-authored lists
   the code only references;
3. a real workshop level plus its three autosaves, measured by script - 3088 objects - which is what
   separates "this value does not exist" from "this value never came up".

### 10.1 Post-processing - three scales were remaps, the rest were not scales at all

The previous table came from an inspector's slider ranges. The real rule is one line of
`EventManager.Init*Events` per effect, and it either remaps or it does not; where it does not, the
number in the file is **already a URP value** and any scaling here is a level rendering at the wrong
strength.

| Value | Source game | Was | Consequence of the old mapping |
|---|---|---|---|
| bloom intensity | written straight into `bloom.intensity` | `/ 5` | every bloom five times too weak |
| bloom diffusion | `Remap(ev[1], 5, 30, 0, 1)`, default `7` | `max(d,5) / 30` | scatter wrong across the whole range; a default `7` read as `0.23` instead of `0.08` |
| chromatic | `Remap(ev[0], 0, 8, 0, 3)`, into a 0-1 volume | `/ 8` | a third of the authored aberration; the source's own saturation above 8/3 lost |
| vignette intensity | straight into `vignette.intensity` (0-1) | `/ 100` | vignette invisible |
| vignette smoothness | straight, with `0 -> 0.01` | `/ 2` | half the authored softness |
| lens intensity | `Remap(ev[0], -80, 80, -1, 1)` | `/ 80` | already correct |
| lens centre | `Remap(ev[i], -0.5, 0.5, 0, 1)` | `+ 0.5` | already correct |
| grain slot 2 | `(FilmGrainLookup)Clamp(v, 0, 9)` | read as a "size" and discarded | every imported grain was `Thin1` |
| grain slot 1 | reaches a field the effect never reads | reported as lost | nothing was lost |

### 10.2 An effect is on when its intensity is non-zero

Every `LSEffectsManager.Update*` sets `active = intensity > 0` (lens: `!= 0`) before writing to the
volume. An Afterbeat level must carry a keyframe on all fourteen event tracks, so that rule is what
separates "the author reached for this" from "the format made me write it". The import used to force
every post-processing keyframe **off**, which lost every effect an author did author until they found
the tickbox; forcing them all on would run a dozen full-screen passes for a level that asked for
none. It now reproduces the game's own rule per keyframe.

### 10.3 Colour index 9 is a sentinel, and its fallback differs per effect

`UpdateBloomColor` / `UpdateVignetteColor` / `UpdateGradientColorA|B` all read
`_col.x == 9f ? <fallback> : LiveTheme.GetEffectColor(...)`, and the fallback is **white** for bloom
and the screen gradient, **black** for the vignette. `9` is also what an absent component reads as
(`GetVal(i, 9f)`). Clamping it into the nine-entry palette - which is what an ordinary index import
does - gave every untouched effect the theme's ninth effect colour, and every real level writes `9`
on the effects nobody opened.

### 10.4 Randomization - `er` is the other END of the range, and there are five types not four

`ObjectHelpers.RandomVector2Parser` / `RandomFloatParser`:

| `r` | What the game does | Was |
|---|---|---|
| 1 | `Random.Range(ev[i], er[i])`, snapped to `er[2]` | read as `ev + er` - every range widened by the value it was anchored at |
| 2 | the same, `Mathf.Round`ed | "absent from the format's own table"; dropped |
| 3 | one flip picks `ev` **or** `er`, both components together | a stepped range `ev … ev+er` |
| 4 | `ev * Random.Range(er[0], er[1])` - a MULTIPLIER | believed to accumulate onto the previous keyframe's roll; dropped |

Types 3 and 4 lock a vector's two axes to one roll, which this format cannot (it resolves each axis
at its own address); that pairing is now the only part reported.

### 10.5 Enum numbering

- `ShapeType` 3 is **`Misc`**, not `Arrow`. The two arrows do live in it; the name is the game's.
- `AutoKillType` has a **0**, `OldStyleNoAutokill`, which is what an omitted `ak_t` reads as. Every
  path a level *plays* through resolves it exactly like `LastKeyframe` (the 5000-second branch beside
  it is the editor's timeline row). It used to be reported as an unknown rule.
- `ObjectType`'s two numberings were already handled and are confirmed correct.
- Each shape family's option list ends with its custom polygon, and the index it sits at is the only
  statement of how many presets that family has: Square 3, Circle 9, Triangle 6, Misc 2, Hexagon 6
  (`BeatmapObject.IsCustom`). The **whole option table** has since been read out of the game's own
  scene data and is now §3.2 - including Triangle 4 and 5, which used to fall through to a Square.

### 10.6 Lifetime edge cases

- `GetLongestSequence` **skips any track with one keyframe or none**. A single keyframe is a
  constant, not an animation, so an object holding one colour from second five does not live until
  second five.
- Song Time autokill whose offset is at or before the object's own start gets a tenth of a second,
  not a negative lifetime. Resolving it as the raw offset built a span running *backwards* - an
  object playing across exactly the stretch it was authored to be absent from.

### 10.7 Every time in a `.vgd` sits on a 10 ms grid

`EventKeyframe.Time`'s setter converts to an integer count of hundredths of a second and back, so
the format has no finer resolution and a negative time clamps to zero. The export now snaps to that
grid itself rather than letting the target game do it silently, and reports when the level's
framerate is above 100 fps - where two frames land on one source time and a track over there holds
only one keyframe per time.

### 10.8 `game_version` is parsed, not displayed - the export never loaded

`DataManager.GetVersion` strips `[a-zA-Z[\]]` with a regex, splits on `.` and `int.Parse`s a
component. The tag this converter wrote, `"bullet-hero-interop"`, survives the strip as `"--"` and
throws a `FormatException` inside `UpdateBeatmap` - before a single object is read, surfacing as
*"LoadData failed while converting modern beatmap data"*. **Every level ever exported by this
converter failed to load in the target game, for that one string.** It now writes the game's own
current version, which is also the only value that runs none of `UpdateBeatmap`'s dozen textual
migrations (one of which inverts every prefab offset below 24.1.4).

### 10.9 Easing names are exhaustive and now verified

`LSAnimationConverter.ReadJson` resolves a curve name through a dictionary **indexer**, so a name the
game does not have is a `KeyNotFoundException` and a level that will not load. The list is Inspector
data, absent from the code; reading the strings out of `Afterbeat_Data/level2` (around offset 48060)
gives exactly 23: `Linear`, `Instant`, and In/Out/InOut of Sine, Quad, Expo, Circ, Back, Elastic,
Bounce. No Cubic, Quart or Quint. `ABEaseMap`'s table is that set exactly, in both directions.

### 10.10 Transforms - the one that broke parented hierarchies

The composition laws agree: a parent's scale reaches a child's offset before the parent's rotation,
and rotation is about the parent's origin. `RectTransform2D.Apply` was never the problem.

**The problem was which field the source `scale` track was written into.** `Apply` propagates
`Scale` to children and deliberately does not propagate `Size`, while the renderer consumes only
their product - so the two fields are *identical on screen and exact opposites to a child*:

| the source `scale` written to | reaches the renderer | reaches children |
|---|---|---|
| `Sizes` | yes | no - behaves as `p_t[1] == '0'` |
| `Scales` | yes | yes - behaves as `p_t[1] == '1'` |

Which means Afterbeat's per-child scale-inheritance bit crosses **exactly, per object, with nothing
baked and nothing an animated parent can invalidate** - provided the field is chosen from the
*children's* masks, since the mask is a property of the child. Everything went into `Sizes` before,
so a parent's scale reached its children *not at all*, and the importer was correct only for the case
where no scale is inherited anywhere. Over a two-level chain it scored 1 of 4 mask combinations in
every geometry regime; the field-choice rule scores 4 of 4 except under shear.

Measured when this was written, over a one-level corpus: of 888 parents, 348 have children that all
inherit, 496 have children that all do not, and 44 are mixed. A mixed parent takes the majority field
and the minority children are divided or multiplied by the parent's own scale - exact while that
scale is constant, which 40 of the 44 were; the other 4 were reported.

**Re-measured over the five-level workshop corpus, the affected population is an order of magnitude
larger and the mechanism is unchanged**: `3744731550` alone has 3 891 parents with children, of which
271 are mixed - 185 fixable by compensating against a constant parent scale, and **86 unfixable**
because the parent animates its own scale, which are reported and nothing more. `3378679400` adds 9
mixed, 8 of them fixable. The design is not in question; the numbers above simply described one
level.

**A parent that puts its scale in `Scales` has nothing left for its own extent, and that used to be
answered by an engine default that no longer answers it.** An empty `Sizes` track read as a unit
square when this was written; it reads as ZERO now - a group node with no extent (root `CLAUDE.md`).
So every one of those 348-of-888 parents would have imported invisible, and so would the collider
child `ABOpacityHitGate` anchor-stretches across it, which takes its whole rect from
`parent.size * (anchorMax - anchorMin)`. `ABObjectImporter.SeedSize` writes the square out explicitly
now, on that path and on the one where the source's scale track carries no keyframe at all. The
export direction needed the mirror image: an empty `Sizes` track is written out as an explicit
`(0, 0)` scale keyframe, or the far side supplies its own one and a group node becomes a visible
square. `Docs/Issues/OBJECT_SIZE_DEFAULTS_HISTORY.md` is the record.

Four smaller ones fell out of the same analysis:

- **`p_t` was reported inside out.** The condition fired on a mask that was not the format's default -
  i.e. on `"111"`, the one mask this format expresses perfectly - and stayed silent on the default
  `"101"`, which is the most common mask in real levels and a genuine loss. Every level came back
  with a finding on the objects that were fine and nothing on the objects that were not.
- **A mask of `"000"` inherits nothing**, which this format cannot say of a child and can say
  exactly of a root. Those objects are now imported as roots, keyframes untouched.
- **A parent's `origin` leaked into its children.** Over there it lives on a leaf mesh transform the
  parent chain never sees; here it is the parent's `Pivot`, which `Apply` reads when placing a child.
  Cancelled by setting the child's `AnchorsMin == AnchorsMax == 0.5 - parent.origin`: with the two
  anchors equal the pivot drops out of `Apply`'s `lerp` entirely and the remaining term cancels the
  shift for any parent size and rotation - structural, so it survives an animated parent with no
  keyframes added.
- **Text `origin` was inverted.** A shape's origin moves its mesh, so the transform sits at
  `0.5 - origin`; a text's origin instead picks one of TextMeshPro's three alignments, and `+0.5`
  selects `Right` - glyphs against the right edge, extending *left*. Subtracting mirrored the
  reading direction of every off-centre text in a converted level. Text is `0.5 + origin`.

**Shear is genuinely unrepresentable.** Afterbeat parents with plain Unity transforms, so a
non-uniform scale above a rotation skews what is under it; this format composes a rotation and a
per-axis scale with no matrix between them. Nothing can fix that - the import now reports the objects
it happens to, and the corpus contains some.

### 10.11 Keys the models did not have

`Prefab.mid` (anchor object) and `Prefab.pobjs` (a template's own placements, i.e. nesting);
`PrefabObject.parid` (a placement can be parented), `r` / `ro` (repeat). All modelled now. `parid` is
imported. `pobjs` is **flattened** into its outer template (`ABOptions.FlattenNestedPrefabs`, on):
the inner template's objects are copied in under an empty carrying the nested placement's
position/scale/rotation (`p_t` `111`), timed `pobj.t − inner.Offset + st` as the editor's own paste
does, recursively, with a cycle dropped and reported. Nothing this converter produces nests, in either
direction. `r` / `ro` are stored and clamped by the source game and **read by
nothing in it**, `AddPrefabToLevel` included, so a repeat is not drawn there either and is not
invented here.

Two prefab facts that were wrong rather than missing:

- **A template's lead time is applied by the placement, not lost with the template.**
  `AddPrefabToLevel` starts every copied object at `placement.t - prefab.Offset + its own st`, which
  is exactly a shift of the placement's span. It was being reported as dropped.
- **The level's measured length ignored placements.** A level whose last content is a prefab ended
  before the prefab did.

### 10.12 Export gaps closed alongside

- `p_t` is now written as `"111"`. Omitting it handed every parented object over with Afterbeat's own
  default - scale inheritance **off** - so a hierarchy authored here came apart the moment any parent
  in it was not at scale 1.
- `ed.l` / `ed.b` are now written: the row is the **rank of the object's layer counted from the top**
  (`ABDrawOrderMap.RowOf`), six editor layers of fifteen bins from layer 1, quantised past 90 rows.
  Both were absent, so an exported level arrived as one timeline row holding every clip in it. On a
  level using consecutive layers from 0 down (everything `OnlyDepth` produces) the rank equals the
  depth, which keeps `OnlyEditor` the inverse of the export.
- Depth: a scope whose layers all fit `[−121, 61]` keeps the fixed linear mapping (the inverse of
  `OnlyDepth`, and order-preserving for `Auto`). One that does not is mapped **by rank**, quantised
  evenly into `0..60`, band by sign - Background is not inferred, a layer records no band. A packed
  level whose Default content reaches `−61..−121` without going further is indistinguishable from a
  level with a Background band and exports as one (`background_band_inferred`).

### 10.12.1 Prefab structure - recovered on import, kept on export

Afterbeat's own expand (`ObjectManager.AddExpandedPrefabToLevel`, read from the decompile) deep-copies
every template object, remaps ids and parents, adds `placement.t − prefab.Offset` to `st` and stamps
`pre_id` / `pre_iid`. **It bakes nothing else**: the placement's position, scale and rotation never
reach the copies, and `prefabSourceObjectID` is `[JsonIgnore]`, so copies pair with template objects by
name and order. `ABPrefabExtractor` rewrites a copy of the parsed `.vgd` before anything is minted:

| Option | Default | Does | Reports |
|---|---|---|---|
| `FlattenNestedPrefabs` | on | inlines `pobjs` (above) | `prefab_nested_flattened` |
| `RestoreExpandedInstances` | on | a `pre_iid` group identical to its template (apart from `st`, ids, `ed`) becomes a placement of it; an edited one a placement of a new `<name> (edited)` template | `instances_restored`, `instances_forked`, `instances_kept_expanded` |
| `ExtractRepeatedSubtrees` | off | identical root subtrees (≥2 objects, static root) become a template + placements; a root channel moves to the placement only when every direct child inherits it | `subtrees_extracted` |
| `MergeDuplicateTemplates` | off | identical templates merge, placements repointed | `templates_merged` |

A group tied to a live object outside itself - a parent, a child, the camera - stays expanded: a
placement is one transform over a closed set. A parent that exists nowhere is not a tie (the importer
reads it as a root anyway). Created templates compete for `LevelRules.MaxPrefabs`, ranked by objects
saved, forks last (`prefabs_over_cap`).

**Export** writes a placement as a `prefab_objects` entry when Afterbeat can say the same thing
(`ABPlacementExporter`): ≤1 position/scale/rotation key, no random value, no size/anchor/pivot, no
override beyond the root name + transform the importer writes, whole template length and no in-point,
parent an exported object / the camera / nothing, no objects of its own hanging off it. Its copies are
then **not** exported. Anything else is flattened as before and reported under
`placement_flattened:<reason>`. The lead time is not reconstructed: Offset `0` with the placement's own
start plays at the same moment. A template's root is written as an empty only when it is not identity;
otherwise its children are the template's roots, and nothing is left `parent_unresolvable`.

Measured on the corpus (Partial view = objects plus placements, effective layer, resolved spans):

| Level (`Auto` → `Packed`) | Entries | Range | Median layer | Max per layer | Worst overlap in a layer | Negative child own layers |
|---|---|---|---|---|---|---|
| weathergirl | 1933 → 1764 | −58..26 → −197..212 | −11 → −25 | 454 → 107 | 128 → **2** | 687 → **0** |
| Quaternions | 1690 → 1690 | −17..0 → −182..0 | −3 → −41 | 612 → 84 | 79 → **2** | 360 → 0 |
| Partyt Ar Irgang | 822 → 768 | −39..0 → −74..0 | → −28 | 391 → 28 | 25 → **2** | 104 → 13 |
| FOX | 914 → 894 | −39..0 → −98..0 | → −31 | 498 → 23 | 47 → **2** | 9 → 4 |
| Volcano | 12771 → 12769 | −61..11 → −1000..21 | −10 → −230 | 1861 → 144 | 419 → 5 | 2134 → 5 |

"Worst overlap 2" is an empty and its only child sharing a row (rule 2), or a hit-gate collider
beside its parent (rule 7). The residual negative child layers are objects parented to the rebuilt
camera-scale node, which is not a unit.

**Volcano is the case the band is too small for.** At 1:44.8 (frame 6289) 1014 objects are alive
that each need a row of their own - more than the Default band's 1001 - and strict order cascades
through time: a long-lived object pushed down once keeps every farther object it overlaps below it
for its whole life. So the level reaches −1000 during its busiest bursts (1 object clamped, 12 units
sharing rows, 2 whose order could not be kept); half of its objects sit above −230. The first,
unit-level version of rule 3 needed ~3400 rows here and clamped 440-2578 objects onto −1000.
Of the expanded instances, weathergirl has 14 (9 forked - every one was edited after expanding, e.g.
autokill switched to Song Time - and 5 reparented onto level objects, kept); Volcano 219, of which 200
are parented into level objects or into each other and stay expanded.

### 10.13 The frame a level was authored inside - 16:9, and now pinned

Nothing in a `.vgd` says what screen it was built for, and nothing in the game enforces one while a
level plays. Both halves matter:

- **The camera fixes the visible HEIGHT, not the width.** `EventManager.Update` writes the zoom into
  `ForegroundCamera.orthographicSize`, which is a half-height; the width is whatever the aspect makes
  it. A wider window therefore shows *more level*, it does not scale the same view.
- **The player is clamped in VIEWPORT space, not to any authored box.**
  `VGPlayer.ClampPlayerPosition` converts the player to viewport coordinates and clamps into
  `[EDGE_OFFSET, 1 − EDGE_OFFSET]` vertically and a pixel-matched margin horizontally. The playable
  area is literally the window.

So the framing is not in the document - it is in what the game can be run at, and that turns out to be
one thing. Its window resolution list (`resources.assets`, the `WindowResolution` setting enum) is
**ten entries, nine of them exactly 16:9**: 480×270, 640×360, 960×540, 1280×720, 1440×810, 1600×900,
1920×1080, 2560×1440, 3840×2160. The tenth is 1360×768, the laptop panel that is 16:9 to within a
thousandth. There is no 16:10, no 4:3, no ultrawide anywhere in it.

Every author of every Afterbeat level therefore saw the same frame, and every decision about what is
on screen - where a wall ends, what is parked off the sides waiting to fly in, how much room the
player has to dodge in - was made inside it. Converting the level without that fact attached hands a
21:9 player a third more play area, reveals content that was meant to be off screen, and makes the
level easier than it was written to be, *silently*, because every value in the file is still correct.

**The import writes a `Fixed` 16:9 `ScreenLimitKey` on the first frame** (`ABEventsImporter`
`.ImportScreenLimit`), reported as `screen_limit_source_aspect` at Info. Only when the level has no
limit of its own, the same guard `ImportBackground` uses, since a converted level never does.

**The export writes none, and this is not symmetric on purpose.** The aspect is a fact about where a
level came from, not a field the target format has, and a level authored *here* at some other aspect
is not made 16:9 by being sent there. What the export does do is tell the difference between the two
cases it can be in: a limit that is exactly 16:9 describes the frame Afterbeat runs at anyway, so
leaving it out changes nothing and it is reported at Info (`screen_limit_matches_source`) - anything
else is a real loss and stays `Dropped`. Without that split every level that came *from* Afterbeat
would report a loss on the way back purely because the import had pinned it.

### 10.14 A quarter turn under a squashed parent is not shear

§10.10 closed with "shear is genuinely unrepresentable - report it and move on". That was right about
shear and wrong about what was being reported as shear, and the difference turned out to be the worst
numbers in a converted level.

AfterBeat composes matrices, so a child's linear map is `R(rp)·S(sp)·R(rc)·S(sc)`, and `S` commutes
with `R` only when the scale is uniform. At exactly a quarter turn it almost does:

```
S(x, y)·R(90°)  ==  R(90°)·S(y, x)
```

The product is still a plain rotation and scale - the parent's two scale components have simply
traded places. Nothing is skewed, and there is an exact answer this format can hold. Composing in
this format's own order (rotate by the sum, scale by the product) reaches a different one, and on an
anisotropic parent the gap is the whole anisotropy applied to the wrong axis: one object in a real
level came out **1710 × 3.18** where it should have been **47.7 × 114**, a parent squashed 35.8 : 1.

So the child's own scale is multiplied by `(sy/sx, sx/sy)`. The position needs nothing - a parent's
scale reaches a child's offset identically in both models - and must not be touched, since folding
the correction into the position would move the object instead of reshaping it.

**Exact, and verified as such**: composing both models' linear maps for a parent at `(8, 2)` and a
child at `(3, 5)` gives a maximum component difference of **0** at 0°, 90°, 180°, 270° and −90°, and
**21.2** at 45° and 135°, which is the shear that remains. Rotation and scale must both be constant
for the correction to be a constant; an animated one falls back to the report. A second turned link
below the first composes against the accumulated scale rather than its parent's own, which this
per-hop rule approximates rather than solves.

**How much it is worth**, measured over both corpus levels - children inheriting a non-uniformly
scaled parent's scale:

| child rotation | count | status |
|---|---|---|
| 0° or 180° | 191 | already exact - `R(180°) = −I` commutes with a diagonal `S` |
| **90° or 270°** | **96** | **not shear; corrected exactly** |
| other, constant | 239 | genuine shear |
| animated | 38 | genuine shear, and varying |

The 96 are not the majority, and that is not the argument for fixing them. The argument is the
anisotropy distribution: three quarters of the corrected objects sit above 1.5 : 1 and eleven of them
above 3 : 1, where trading axes is the difference between a shape and a streak - while 203 of the 239
genuinely sheared ones sit between 1.02 and 1.5 : 1, where the missing skew is a rectangle staying a
rectangle. The catastrophic cases were almost all in the fixable set.

`GraphRule`-style reporting changed with it: `parent_scale_shear` no longer fires on quarter turns. It
used to, which was a wrong diagnosis twice over - it called an exactly representable composition
unrepresentable, and it buried the objects that really are skewed among the ones that are now correct.

**What is still not done, and deliberately.** Genuine shear needs a matrix, and a matrix cannot live
in this format: a keyframe stores rotation as an ANGLE, and the whole polymorphic value system hangs
off that. There is no meaningful ease between two matrices (the interpolant is not a rotation), no
`RandomMinMax` over one, and `RectTransform2D.Apply` would stop being arithmetic over
Size/Pivot/Anchors and become a matrix product that those three do not survive. Working in values
rather than matrices is a deliberate architectural decision on this side, and 239 mildly-skewed
objects in somebody else's level do not buy it back.

*Superseded in part by §10.15: holding the shear still needs a matrix, but not holding it exactly is
not the same as leaving it alone.*

### 10.15 The nearest rectangle to a parallelogram

§10.14 fixed the compositions that have an exact answer and left the rest untouched, on the grounds
that this format cannot hold them. Both halves of that are true and the conclusion did not follow:
**a parallelogram this format cannot hold still has a nearest rectangle**, and composing some other
rectangle instead is a choice, not a limitation. The quarter-turn rule was the special case where the
nearest one happens to be exact.

So the angle table is gone and `ABLinearFit` (`Maps/`) replaced it. Cancel the parent's own rotation
off both sides - it is common to them - and what is left is a least-squares problem in two variables:

> which `R(angle)·diag(scale)` is nearest `S(sp)·R(rc)·S(sc)`?

For a fixed angle the best scale is just the diagonal of `R(-angle)·S(sp)·R(rc)·S(sc)`, so the
squared off-diagonal residue is `f(angle) = K + P·cos(2·angle) + Q·sin(2·angle)` - one `atan2` and
done, no iteration anywhere. The quarter turns fall out of it exactly (`f` reaches zero, and the
answer is the same axis trade §10.14 hand-derived), the straight angles fall out as the identity, and
a uniform parent falls out as the identity at any angle.

**Two fits, and which one an object gets is not a preference.** The scale half of a fit is always
safe: it reaches the object's own extent and its children's through a `Scales` track that Afterbeat's
own parenting propagates identically. The ANGLE half is not - this format rotates a child's offset by
its parent's rotation, so moving a parent's angle swings the whole subtree, and a non-centred pivot
swings the object's mesh around itself. `ABLinearFit.Free` (angle included) is therefore only given
to an object that is nobody's parent, whose pivot is centred, and whose own scale is constant;
everything else gets `KeepingRotation`, which is the strict generalisation of the old rule and reads
the child's scale not at all - which is what lets one factor pair serve an animated scale track.

**Reporting is now the residue, not the angle.** `parent_scale_shear` fires when
`ABLinearFit.Shear` - `|sin 2rc|·|sy - sx| / sqrt(2(sx² + sy²))`, a share of the map, independent of
the child - exceeds a hundredth. That drops two classes of false positive at once: the **straight
angles**, which were being reported although `R(180) = -I` commutes with any diagonal scale and the
import was already exact on them, and the barely-anisotropic hops around 1.02 : 1, which are a
rectangle staying a rectangle. Anything that could not be fitted at all - an animated parent scale, an
animated child rotation - is still reported whatever its angle, because nothing was fitted there.

**Measured on the corpus level currently on disk** (423 objects, 11 children under a constant
non-uniformly scaled parent, the rest animated and so unfittable): mean relative error over those 11
falls from **0.300 to 0.209**, the worst from **0.372 to 0.263**, and 10 of the 11 improve - the
eleventh was already exact. The free fit is worth **~0.0001** of that, because every child in this
particular level is square, and a square child's optimal angle is its authored one to within a third
of a degree. It pays where the child is itself anisotropic: for a parent at `(8, 2)` and a child at
`(3, 5)` turned 45°, the Frobenius error goes 24.7 → 17.5 (scale only) → 14.7 (free).

What is still not done is unchanged and still deliberate: **holding** the shear needs a matrix, and
the paragraph above says why one cannot live in this format. Fitting it does not.

### 10.16 Opacity is a damage gate, not just a colour

Reported from a real level, `weathergirl` (workshop `3781241588`, imported as
`c6d491e8-bf70-478c-87c1-5e670763d5ba`): raindrops hit an umbrella, spawn splashes, the splashes fade
out - and after import their colliders went on killing the player for one to two seconds after the
last visible pixel. The level's own data turned out to be authored exactly that way, and the importer
reproduced it faithfully to the frame; what was missing was a rule the wiki never mentions and no
`.vgd` can show.

**`VGPlayer.CheckForObjectCollision` (AB_Dump, lines 607-634)** never asks whether a collider is
enabled. It reads the object's material and refuses the hit outright:

```csharp
if (material.shader == ObjectManager.inst.Material_Default.shader
    && material.GetColor(GameManager.Inst.ColorID).a < 1f) return false;   // _BaseColor
if (material.shader == ObjectManager.inst.Gradient_Shader
    && material.GetFloat(GameManager.Inst.AlphaColorID) < 1f) return false; // _Alpha
```

`ObjectManager.InitVisual` (719-831) sets `component3.enabled = true` unconditionally for
`Normal`/`Hit`, so opacity is the *only* per-frame gate the engine has. The chain from the file is
complete and has no other consumer: colour keyframe value index 1 → `sequence.Opacity` (0-100, byte,
`ObjectManager.cs:1583/1622`, defaulting to 100 when the keyframe carries no opacity) →
`GameManager.cs:2637/2643` → `_BaseColor.a` / `_Alpha` = `Opacity / 100f`. Theme colours carry no
alpha of their own (`.vgt` has no channel), so alpha is 1 exactly when opacity is 100.

Three things follow, and only the first is obvious:

1. **The threshold is `< 1`, not `== 0`.** An object held at 35% never hurts anybody, for its whole
   life. A converter that gates on "fully transparent" fixes the visible half and leaves the rest.
2. **A fade is intangible for its entire length.** Which is why fading is how content is ENDED over
   there - the collider outliving the visible object is free, so nobody bothers killing it.
3. **The failure mode after import is silent and unattributable.** A player dies with nothing on
   screen to explain it.

Measured over that one level (2788 imported `ShapeObject`s, 1692 with a collider): **964** animate
alpha to zero and keep living afterwards - about **56 630 object-seconds** of invisible lethal
hitbox - and **222** never reach full opacity at all, i.e. are lethal here for a life they spend
entirely harmless over there.

**The fix is `Interop/AfterBeat/Import/ABOpacityHitGate.cs`, and it is data-level rather than an
engine change.** `ColliderId` is a per-object constant with no keyframe track behind it, so the
opaque stretches are given their own objects: an object whose opacity crosses the boundary keeps
drawing and drops its own collider, then gains one invisible child (`ShapeId` Null + the real
`ColliderId`) per fully-opaque stretch, anchor-stretched over the parent's whole rect so it inherits
the motion, size, rotation and `Active` flag with no maths of its own. An object opaque for its whole
life is untouched - the common case pays nothing. The boundary is read from the SOURCE's opacity
percentages rather than from the imported alpha, since the rule is defined over there against 100 and
an imported colour may have become a `ThemeRef`.

The two reported causes are `collider_opacity_gate` (split) and `collider_opacity_never_opaque`
(collider dropped outright).

**Export side**: an invisible hitbox cannot be said in that format at all - its only invisible object
is a transparent one, and a transparent one is what the damage check refuses. `ABObjectExporter` now
writes such an object as `AlphaEmpty` and reports `collider_invisible`, instead of exporting it as a
Square, which is what `ABShapeMap.Export`'s fallback for an unmapped shape would otherwise have made
of a Null `ShapeId` - a visible square in a level that never had one.

**Two neighbours found while measuring this, and NOT yet closed:**
- `rl == Background` (`RenderLayer.Background`) moves an object onto `CameraDB.BackgroundLayer` over
  there, taking it out of the player's collision matrix - a `Hit` object on the background layer is
  harmless there and lethal here. The importer reads no `rl` at all today.
- `shape == 4` (text) is force-tagged `Helper` by `InitVisual:620/828`, so text never hits the
  player. This one is currently right by accident: text imports as a `TextObject`, which our
  collision path never sees.

### 10.16 A circle emitter is an ellipse, and its arc starts where ours did not

Found by comparing a capture of `weathergirl` (workshop `3781241588`) against its import: the clouds
there are wide flat half-discs of large particles, ours were thin round arcs turned about ninety
degrees. Three separate causes, and the measurements behind each are worth keeping because the wiki
says nothing about any of them.

**The scale track is the pair of semi-axes.** `ObjectManager.cs:1127-1143` sets `shape.shapeType`,
`shape.arc` and `shape.radiusThickness` for a circle emitter and **never touches `shape.radius`** -
it keeps the particle prefab's own value, which is Unity's default of one. The scale track drives
`shape.scale` instead (`ObjectManager.cs:1459-1481`, the `isParticles` branch; the non-particle
branch below it is an ordinary `DOScale`). Unity multiplies the two per axis, and their own editor
restates exactly that: `EditorEmptyRendering.cs:423-425`, `radiusX = |shape.radius| * |shape.scale.x|`,
`radiusY = ... * scale.y`. So a corpus emitter of `14x3` is an ellipse 28 wide and 6 tall. The
importer wrote `max(x, y) / 2` - round, and half the size. Box emitters were already right:
`DrawEmitterBox` uses `shape.scale * 0.5f` as the half-extent, i.e. the scale is the full size.

**Their arc runs counter-clockwise from +X.** `DrawEmitterCircle`/`DrawEmitterCircleLocal` walk it as
`cos/sin` from angle zero (`EditorEmptyRendering.cs:444-449`). Unity's VFX Graph - which this project
draws particles with - walks its own as `float3(sinTheta, cosTheta, 0)`, i.e. from +Y clockwise, so
an authored `arc = 180` came out as the right half instead of the upper one. Fixed on our side (see
`EFFECTS_HISTORY.md`), since +X counter-clockwise is the convention everything else here uses.

**13 of the 71 emitters in that level use Circle**, and every cloud one is strongly non-square:
`14x3`, `15x3`, `16x5`, `16x4`, `18x4.7`, `18x6.7`, `3.5x0.3`, `7x0.2`, `10x4.4`. Collapsing those to
a circle is the whole visual difference.

**Still an assumption:** that the particle prefab's `shape.radius` really is `1`. Nothing in the
decompiled source assigns it, and the prefab itself is inside the game's bundles rather than in
`AB_Dump`. If it were `0.5`, every imported circle emitter would be twice the right size - which is
the one thing to look for on a fresh import.

---

## 11. The five-level corpus pass

§10 was measured against one workshop level and its autosaves. The author has since downloaded
**five** (`.../workshop/content/440310/`: 3209265116, 3378679400, 3726035214, 3744731550 "volcano",
3781241588 "weathergirl" - 366 KB to 11 MB, March 2024 to August 2026), and a scripted sweep over
all of them - **20 415 root objects and 4 774 template objects** - found ten more losses a player
can see, five of them silent.

The pattern that produced every one of them is the same one §10 names: **both directions agreed, so
the level survived a conversion and did not survive playing.** A round trip cannot see a value that
was never read.

### 11.1 What was wrong

| What | How much of the corpus | Where |
|---|---|---|
| Rotation randomization was read as a plain value - `ABValueMap.ImportFloat` had **no production caller at all** | **41 039 of 61 406** rotation keyframes carry `r != 0` (66.8%); volcano 71.8%, on 1 334 objects | `ABObjectImporter.ImportRotations` |
| A shake keyframe is FOUR numbers and only the first was read | 276 of 305 keyframes carry four; 18% are directional and came out circular; 73% carry a speed blend that was ignored | `ABEventsImporter` |
| The synthetic Camera Scale node was capped at the OBJECT key limit while the camera it mirrors is capped at the CAMERA one | volcano loses 124 of 156 zoom keys - camera-parented objects freeze at t≈103 s of 229 s while the camera keeps zooming; 3378679400 loses 25 of 57 | `ABLevelImporter.ReadCameraScale` |
| Bloom clamped to 10 while URP's own field is unbounded and the source writes into it raw | 136 of 345 keyframes (39%), authored up to 50 | `ABPostProcessingMap` |
| Zoom clamped at 100 - reached at half the number a reader expects, since an imported zoom is doubled | 51 of 247 (21%), raw 51-71 → 102-142 | `ABEventsImporter.ImportZoomValue` |
| The prefab cap dropped whole content sections | weathergirl: 72 templates → 63 placements → **524 of 3 690 materialized objects, 14.2%** | `LevelRules.MaxPrefabs` |
| The object key cap froze long tracks mid-choreography | 1 948 tracks over cap; worst carries 189 keys over 123 s and kept 32, covering 19 s | `LevelRules.MaxObjectKeys` |
| Marker colours arrived white although `Marker.Color4` existed | 43 markers across 6 of the 7 editor colours, on weathergirl | `ABEventsImporter` |
| `CompositeShapes` were added with no cap check and no report - the overflow surfaced later as a validation failure with nothing connecting it to the import | volcano 132/256, weathergirl 157/256; 85% of 2 742 `csp` objects synthesize rather than landing on the built-in library | `ABShapeMap` |
| `ABGradientMap.IsExact` was **dead code** - the commonest gradient loss went unreported | its condition is false for 451 of 664 (68%) real linear gradients | `ABGradientMap` |

Also silent: an out-of-range editor BPM produced an empty beat grid with nothing said; five colour
index reads truncated instead of rounding, which picks the ADJACENT theme colour; and text
truncation cut UTF-16 code units, so a non-BMP character at the boundary left half a character and
an unterminated tag drew its own source.

### 11.2 Three limits were raised, and two couplings had to break with them

`MaxObjectKeys` 32 → **512** (matching `MaxCameraKeys`/`MaxPlayerKeys`), `MaxZoom` 100 → **200**,
`Bloom.IntensityMax` 10 → **50**, `MaxPrefabs` 64 → **256**. All four are pure data ceilings: nothing
sizes a buffer, a native collection or a blob field by any of them (a blob count is always an
`Int32`), `Assets/Code/GamePlayer` references none of them, no editor UI hardcodes them, and no test
pinned their values.

Two places derived a **behavioural budget** from a **format ceiling**, so raising the ceiling would
have changed them silently, and both now own their number:

- `BulletHomingGenerator.MaxSteps` was `MaxObjectKeys - 2`. That reads as the same thing at 32 and is
  not: the ceiling says how many keyframes a track may STORE, this says how many one bullet should
  COST, and a burst multiplies it. It is `30`.
- `ABOptions.MaxParallaxLoopKeys` defaulted to `MaxObjectKeys`. A parallax loop is a repeating cycle;
  past a few dozen keyframes the extra cycles are indistinguishable and only cost load time. It is
  `ABOptions.MaxParallaxLoopKeysCap`, 32.

### 11.3 The marker palette came out of the game's own scene data

A marker's `c` is an index into `EditorManager.GridColors`, the editor's chrome palette - **not** into
any theme, so `ABColorMap` is the wrong road for it. The list is Inspector-authored, so the decompile
declares the field and never its contents; it was read out of `Afterbeat_Data/level6` (the editor
scene), the `MonoBehaviour` whose script resolves to `EditorManager`, and is **seven** colours. Three
of the seven match colours recovered independently for `AB-DEFAULT-THEMES.md`, which is the
cross-check that the decode landed where it claimed. `ABEditorColors` is the table.

### 11.4 Two 2024 keys are DEAD IN AFTERBEAT and are deliberately not imported

The oldest corpus level (`3209265116`, March 2024) carries two keys the models did not know:
`ct` on all 1 836 of its `prefab_objects[].e[]` values, and `er` on 438 of its 648 level-global event
keyframes - the latter with no companion `r` anywhere. Both are absent from the four newer levels.

Neither is vestigial data the game ignores by accident; **the game does not read them in those
positions at all**, and importing them would make our playback differ from the source rather than
match it:

- `EventKeyframe` (`DataManager.cs:2475`) is ONE class shared by object keyframes, the fourteen
  global tracks and a placement's per-instance overrides, so `ct`/`er` deserialize everywhere.
- A placement's overrides are consumed by `ObjectManager.cs:1214-1241`, which computes **one static**
  position/scale/rotation offset for the whole placement and never reads `CurveType`. A curve over a
  single value describes nothing.
- `EventManager.cs` contains **zero** references to `.Random`, `RandVals` or the two randomization
  helpers `ObjectHelpers.RandomVector2Parser`/`RandomFloatParser`. Those are called only from
  `ObjectManager` - for object keyframes and for the placement offset. Randomization in Afterbeat is
  object-only; the global tracks never resolve a range.
- `UpdateBeatmap`/`UpdateBeatmapDirectly` migrate or strip neither.

They round-trip through `[JsonExtensionData]` as they always did.

### 11.5 `LevelId` is the one id that is NOT derived, and that is deliberate

§4 derives theme, prefab and shape ids from their Afterbeat source ids so references inside one
document resolve. `LevelMeta.LevelId` is a fresh `Guid` on every import, and deriving it from
`beatmap.workshop_id` was considered and rejected:

- The derived ids exist because they must **resolve against references inside the same document**. A
  level id resolves against nothing; it is an identity the device assigns.
- `LevelId` keys `levels/<LevelId>/` and `backups/<LevelId>/` (`Core/Utils/PathUtils.cs`), not only
  `stats/<LevelId>.json`. A derivation therefore creates a folder collision that cannot happen today -
  two imports of one workshop item would land in one folder, the second overwriting the first
  together with any local edits.
- The benefit it buys is carrying records across a chart that changed, which is the case records are
  least meaningful in. Statistics are already partitioned by `RunProfile` precisely because
  incomparable runs must not merge, and a changed chart is a bigger break than a changed speed.

### 11.6 Parallax carries five shape fields, and four of them are reported rather than implemented

`VgdParallaxShape` modelled `s` and `so`; the source game's `ParallaxObject.ShapeData` declares
`csp`, `gt`, `gr`, `gs` and its own `t` (text, under `t` rather than the `text` a gameplay object
uses), and `ParallaxObjectShapeAdapter` feeds `HasGradient`/`HasLinearGradient` off them - so
parallax gradients are a live feature, not vestigial.

All five are modelled now, so they survive a round trip instead of resting in the extension data. The
four the importer cannot apply are **reported**, not implemented, because the corpus exercises none
of them: across five levels there is no `gt` key on a parallax object at all, and all 28 `gr`/`gs`
values sit on their own neutral defaults (0 and 1). Building a gradient, text or polygon path for the
background would be a second implementation of each, written against nothing that runs it.

### 11.7 The report learned WHERE, not just how many

`InteropIssue` kept one path and a count, which is what made a report unusable at the size a real
level produces: a code firing on thousands of objects surfaced one example, so an author could not
tell a harmless finding from a dominant one and could reach exactly one of the objects it named.

It now keeps up to `InteropIssue.MaxTrackedPaths` (32) **distinct** places and says when it was cut.
Paths rather than object ids, deliberately: an id would have to be threaded through every call site,
and it is the wrong address twice over - ids are minted per scope, so the same number means different
objects inside a prefab template and at level scope, and an id is not what an author opens. A path is
the source document's own address and is already passed to every report call.

The two truncations mean different things and are reported separately: the **count** can exceed the
paths because one place was hit repeatedly, and the **paths** can be cut because more distinct places
were reached than the list keeps.

`InteropReportView` is a `ListView` over a source sorted worst-first, with the severity as a
left-border tint on the same device the Rules tab's `.rule-row--*` uses. Five severities map onto the
three colour tokens because what the tint says is how much was lost: Failed and Dropped took the
error/warning pair, Deferred and Approximated share the neutral one, and Info is marked by not being
pointed at. The row's own label still names the exact severity.
