# Afterbeat interop — the mapping standard

How this project's level format and **Afterbeat**'s (formerly *Project Arrhythmia*, by Vitamin Games)
were tied together: every number, every rule, and — deliberately given the same weight — every place
where one side has something the other does not.

This is the reference a second reader needs to change the converter without re-deriving it. The
narrative of *why* the folder is shaped the way it is lives in
`Assets/Plugins/BulletHeroSDK/Interop/AfterBeat/README.md`; this file is the table of correspondences
and the ledger of what was left behind.

**Source of the format description**: the official wiki, pages `VGD_format`, `Object_Data`,
`VGP_format`, `VGT_format`, `VGM_format`, `Level_folder` (links in the README). Read as of August
2026. Nothing was reverse-engineered from a binary.

---

## 1. Where the code is

| Concern | File |
|---|---|
| Entry point, both directions | `Interop/AfterBeat/AfterBeatInterop.cs` |
| Wire models (`.vgd`/`.vgm`/`.vgt`/`.vgp`) | `Interop/AfterBeat/Models/` |
| JSON keys | `Interop/AfterBeat/AfterBeatNames.cs` |
| Enum tables | `Interop/AfterBeat/AfterBeatEnums.cs` |
| Time / lifetime | `Maps/AfterBeatTimeMap.cs` |
| Easing | `Maps/AfterBeatEaseMap.cs` |
| Shapes | `Maps/AfterBeatShapeMap.cs` |
| Themes | `Maps/AfterBeatThemeMap.cs` |
| Colours | `Maps/AfterBeatColorMap.cs` |
| Values / randomness / rotation | `Maps/AfterBeatValueMap.cs` |
| String ids → Guid | `Maps/AfterBeatIdMap.cs` |
| Import | `Import/` |
| Export | `Export/` |
| Loss ledger at runtime | `Interop/InteropReport.cs` |
| Generated geometry | `Utils/ShapeSynthUtils.cs` |
| Editor entry (import) | `gen_level_afterbeat`, `Generators/Interop/` |
| Editor entry (export) | `Services.GameEditor`'s `AfterBeatFolderService` |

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
one frame collapse — reported as `keys_collided`, later one wins.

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

**Export always writes `ak_t = 3` (Fixed Time)** — the only rule that expresses a span without
depending on the keyframes inside it, which keeps the export independent of what those keyframes end
up as.

Consequence worth knowing: under `Last KF`, the object dies *as* it reaches its final keyframe, so
that keyframe lands exactly **on** the span's end boundary (`local frame == duration`) rather than
inside it. It is still needed — it is what every frame before it interpolates towards. A key *past*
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

The first key's `previous` is 0 — an object's first rotation keyframe is a delta from no rotation.
Export **sorts the track first**: the format guarantees keyframe frames are unique, not ordered, and
differentiation depends on order.

Camera rotation (`events[2]`) is different: it is absolute degrees there too, so it is only a unit
change, with nothing to accumulate.

### 2.5 Depth is absolute there, `Layer` is parent-relative here

Afterbeat: `d` ∈ `[0, 60]`, default **20**, **smaller draws in front**.
This project: `Layer` ∈ `[-1000, 1000]`, **higher draws in front**, and an object's effective layer is
its own plus every ancestor's.

```
import:  effective = 20 − d
         obj.Layer = clamp(effective − effectiveLayerOf(parent), −1000, 1000)
export:  d = clamp(20 − effectiveLayer(obj), 0, 60)
```

Mapping Afterbeat's default depth (20) onto this format's default layer (0) is deliberate: an
ordinary object imports at an ordinary layer instead of at −20.

Reading `d` straight into `Layer` draws a whole hierarchy at the wrong depth as soon as anything is
parented — hence the two-pass import (mint every id, *then* fill objects in), so a child written
before its parent still finds the parent's effective layer.

### 2.6 Colour is index + opacity there, one polymorphic value here

Afterbeat's object colour is a theme slot index **plus its own opacity**, two independent numbers.
`Color4ThemeRef` here stores only the index and takes alpha from the theme as well, so the pair cannot
be carried by one value. The resolution is a policy, not a technique:

| Source opacity | Result | Consequence |
|---|---|---|
| `≥ 1 − 1/512` | `Color4ThemeRef(slot)` | theme switching keeps working, as in the source level |
| `< 1` | `Color4Value(rgb of slot in the reference theme, alpha)` | the fade is preserved, that object stops following theme changes |

`OpaqueEpsilon = 1/512` — well below one 8-bit step, so a colour authored as 0.999 does not fall down
the literal path for no visible reason.

The **reference theme** is the level's *first* theme. Not "the one the theme track starts on": a
colour is resolved once at import while the active theme changes over time, so there is no single
right answer, and the first is the one an author can predict.

Export reverses it: a `ThemeRef` crosses exactly (`index = slot − paletteBase`, opacity 1); a literal
is matched to the **nearest slot by squared RGB distance** (alpha excluded from the search, since it
travels separately as the opacity half) and reported as an approximation.

---

## 3. The numbers

### 3.1 Object type — `objects[].ot`

| `ot` | Afterbeat | This format |
|---|---|---|
| 4 | Hit | `ShapeObject`, `ColliderId = ShapeId` |
| 5 | No Hit | `ShapeObject`, `ColliderId = Null` |
| 6 | Empty | plain `RectObject` (no geometry at all) |

Shape `s = 4` (Text) overrides all three and produces a `TextObject`.

### 3.2 Shapes — `(s, so)` → `ShapeId`

Most pairs land on a built-in preset because the two libraries grew from the same ancestor: the `_T*`
presets **are** outlines (`T` is how thin) and the `_F*` presets **are** fractions (`F2` half, `F4`
quarter, `F8` eighth).

| `s` | `so` | Afterbeat name | Result |
|---|---|---|---|
| 0 | 0 | Square | `ShapeId.Square` |
| 0 | 1 | Square Outline | `Square_T4` |
| 0 | 2 | Square Outline Thin | `Square_T16` |
| 1 | 0 | Circle | `Circle` |
| 1 | 1 | Circle Outline | `Circle_T4` |
| 1 | 2 | Half Circle | `Circle_F2` |
| 1 | 3 | Half Circle Outline | **synthesized** `RingWedge(24, 0.25, 0.5)` |
| 1 | 4 | Circle Outline Thin | `Circle_T16` |
| 1 | 5 | Quarter Circle | `Circle_F4` |
| 1 | 6 | Quarter Circle Outline | **synthesized** `RingWedge(24, 0.25, 0.25)` |
| 1 | 7 | Eighth Circle | `Circle_F8` |
| 1 | 8 | Eighth Circle Outline | **synthesized** `RingWedge(24, 0.25, 0.125)` |
| 2 | 0 | Triangle | `Triangle` |
| 2 | 1 | Triangle Outline | `Triangle_T4` |
| 2 | 2 | Right Triangle | `RightTriangle` |
| 2 | 3 | Right Triangle Outline | `RightTriangle_T4` |
| 3 | 0 | Full Arrow | **synthesized** `Arrow(0.45, 1.0, 0.35)` |
| 3 | 1 | Top Arrow | **synthesized** `ArrowHead(1.0)` |
| 4 | — | Text | `TextObject`, `ShapeId.Null` |
| 5 | 0 | Hexagon | `Hexagon` |
| 5 | 1 | Hexagon Outline | `Hexagon_T4` |
| 5 | 2 | Hexagon Outline Thin | `Hexagon_T16` |
| 5 | 3 | Half Hexagon | `Hexagon_F2` |
| 5 | 4 | Half Hexagon Outline | **synthesized** `RingWedge(6, 0.25, 0.5)` |
| 5 | 5 | Half Hexagon Outline Thin | **synthesized** `RingWedge(6, 0.08, 0.5)` |

Seven pairs have no preset, and every one is a **combination** the built-in library never made — an
outline of a fraction, plus the two arrows. They are generated by `ShapeSynthUtils` and stored in
`Level.Resources.CompositeShapes`, addressed by a Guid derived from the `(s, so)` pair — so a level
using half-circle outlines four hundred times gets **one** shape resource, and re-importing the same
level gets the same id. Constants: `RoundSides = 24`, `OutlineThickness = 0.25`,
`ThinOutlineThickness = 0.08`.

**No Afterbeat shape is lost on import.** The reverse is not true — see §5.

> The two arrow presets this project used to ship (`79_Arrow`, `80_CroppedArrow`) were **removed**
> when this converter landed. The built-in library is now exactly the 78 shapes `ShapeId` names, and
> an arrow arrives as level-authored geometry instead. A level carrying its own geometry works in
> every build; a 79th preset would have to exist in all of them.

### 3.3 Easing — `ct` (a **name**, not a number)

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

A test asserts every one of the 29 `EaseType` values produces a name Afterbeat's reader knows — an
unknown name would make the whole file unreadable, not just that keyframe.

### 3.4 Randomization — `r` + `er[0..2]`

Afterbeat randomizes by carrying a type plus three spare numbers (`Random X`, `Random Y`,
`Interval`) beside the value. This format randomizes by storing a **different kind of value**.

| `r` | Name | Result | Exact? |
|---|---|---|---|
| 0 | None | `FloatValue` / `Vector2Value` | yes |
| 1 | Linear | `FloatMinMax(v, v+r)` / `Vector2Rect`; with `er[2] > 1e-4` the `*Step` variant | yes |
| 3 | Toggle | `FloatMinMaxStep(min, max, step = width)` — the step equals the whole range, so exactly the two ends are reachable | yes |
| 4 | Relative | **dropped**, value used with no randomness | no |
| 2 | *absent from the wiki's own table* | dropped, reported as unknown | no |

`Relative` adds to the *previous keyframe's roll*, i.e. it is a stateful generator. This format
resolves randomness **by address** (`Hash(seed, frame, layer, span start, track, channel)`) and has
no previous roll to add to, so it cannot cross at all. Report code `random_relative`.

Export collapses every random value to the **midpoint** of its range (`random_resolved`).

### 3.5 Theme slots — `.vgt` (34 colours) → `ThemeData.Matrix` (64 slots)

This is the one part of the two formats that already agreed before either knew about the other:
`ThemeData`'s slot layout is Project Arrhythmia's own convention. Both directions are **lossless
except alpha**.

Slot numbers in `ThemeData`'s comment are **1-based**; the array is not. The constants below are
array indices.

| `.vgt` key | Count | Array index | Documented slot |
|---|---|---|---|
| `base_gui` | 1 | 1 | 2 — GUI |
| `base_gui` (again) | — | 0 | 1 — fallback |
| `base_bg` | 1 | 2 | 3 — Background |
| `pla[0..3]` | 4 | 3–6 | 4–7 — Players |
| `base_gui_accent` | 1 | 7 | 8 — Tail |
| — | — | 8–15 | free |
| `obj[0..8]` | 9 | 16–24 | 17–25 — objects |
| — | — | 25–31 | free |
| `bg[0..8]` | 9 | 32–40 | 33–41 — parallax |
| — | — | 41–47 | free |
| `fx[0..8]` | 9 | 48–56 | 49–57 — effects |
| — | — | 57–63 | free |

The **fallback slot takes the GUI colour** rather than staying white: it is what an unresolvable index
renders as, and a white fallback in a dark level reads as a bug rather than as a missing reference.

Colours are `"RRGGBB"` — six hex digits, no `#`, **no alpha**. Import always reads alpha 1; export
always drops whatever alpha a slot carried (`theme_alpha`). Transparency in Afterbeat is a property
of a colour *keyframe*, never of a theme.

### 3.6 Palettes — which index means what

The same `0` is the first object colour on an object, the first parallax colour on a background, and
the first effect colour inside a bloom keyframe. Context, not the number, decides.

| Palette | Base index | Count |
|---|---|---|
| Objects | 16 | 9 |
| Parallax | 32 | 9 |
| Effects | 48 | 9 |
| Players | 3 | 4 |

An out-of-range index **clamps inside its own palette**, never into a neighbouring one — a bad object
colour should read as the wrong object colour, never as an effect colour.

### 3.7 Level-global event tracks — `events[0..13]`

The arrays have no names in the file; their meaning is their **index**.

| # | Afterbeat | `ev` layout | This format |
|---|---|---|---|
| 0 | camera move | `[x, y]` | `CameraEvents.Positions` |
| 1 | camera zoom | `[zoom]` | `CameraEvents.Zooms` |
| 2 | camera rotation | `[deg]` | `CameraEvents.Rotations` (× π/180) |
| 3 | camera shake | `[intensity]` | `CameraEvents.Shakes`, speed = 20, per-axis = 1 |
| 4 | theme | `[themeId]` — **a string** | `GameEvents.Themes` |
| 5 | chromatic | `[intensity, 0]` | `PostProcessing.Chromatics` |
| 6 | bloom | `[intensity, diffusion, colourIdx]` | `PostProcessing.Blooms` |
| 7 | vignette | `[intensity, smoothness, round, 0, cx, cy, colourIdx]` | `PostProcessing.Vignettes` |
| 8 | lens distortion | `[intensity, cx, cy]` | `PostProcessing.Lenses`, multiplier = (1,1), scale = 1 |
| 9 | grain | `[intensity, 0, size, mix]` | `PostProcessing.Grains` — **only intensity** |
| 10 | gradient overlay | `[intensity, rotation, colourB, colourA, mode]` | **nothing** |
| 11 | glitch | `[intensity, width, speed]` | `AnalogGlitches` **and** `DigitalGlitches`, intensity only |
| 12 | hue | `[hue, 0, 0]` | **nothing** |
| 13 | player force | `[fx, fy, 0]` | **deferred** — see §4 |

Track 4 is the reason the payload is a `JArray` rather than a `float[]`: a float list would read every
theme change in the level as zero.

Note the documented gap at `ev[3]` of the vignette, which the format itself says is always 0.

### 3.8 Prefab type — `.vgp type`

| 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Character | Character Parts | Props | Bullets | Pulses | Bombs | Spinners | Beams | Static | Misc 1 | Misc 2 | Misc 3 |

Read on import (into nothing — this format has no prefab category), and **always written as 9
(Misc 1)** on export. The legacy `.lsp` numbering is different and is not read by anything here.

### 3.9 Metadata — `.vgm`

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
`triggers[].event_trigger` (0–5), `triggers[].event_type` (0–11), gradient `overlay mode` (0–3).
Transcribed so a round trip does not drop them; nothing here consumes them.

---

## 4. Identity — how ids cross

**Themes and prefabs** are named by arbitrary **strings** in Afterbeat and by **Guid** here. A fresh
Guid per import would work exactly once: re-importing the same level, or importing a `.vgt` and then a
`.vgd` that references it, would produce two different ids for the same thing and every reference
between them would dangle.

So the Guid is **derived**:

```
guid = SHA-256("afterbeat.theme\0" + sourceId)[0..16]        // likewise .prefab, .shape
```

Deterministic across runs and machines — the same shape as a name-based UUID. SHA-256 truncated
rather than MD5: nothing here is a security claim, but a hash with published collisions is a bad
default to leave next to a file format.

On export a Guid's own `"N"` text is written back as the string id, which is stable across exports of
the same level — which is what the theme keyframes referencing it need.

**Objects** are numbered here and named by string there. Import mints ids from the scope's own counter
in document order, in a **first pass over the whole list**, because a child may be written before its
parent. Export stringifies `ObjectId.value`.

**Reserved parents**: `p_id == "camera"` ↔ `ObjectId.Camera` (−1) crosses exactly. An id nothing
minted becomes a root (`parent_missing`).

---

## 5. What is skipped — Afterbeat → this format

Ordered by how much an author will notice. Every row has a report code and appears in the
`InteropReport` the editor prints after an import.

### 5.1 Gameplay features with no equivalent

| Thing | Code | Note |
|---|---|---|
| **Triggers** (all 6 activators × 12 events: VN ink/timeline, player bubble/location/dash/movement, BG spin/move, time goto/speed) | `triggers` | a whole scripting subsystem this format does not have |
| **Screen-gradient overlay** (`events[10]`) | `event_gradient` | no full-screen colour overlay effect exists here |
| **Global hue shift** (`events[12]`) | `event_hue` | no hue rotation post-effect |
| **Player force** (`events[13]`) | `event_player_force` | **DEFERRED, not dropped** — `PlayerEvents.Velocities`/`VelocityPoints` are already written in this format's model and commented out, and `VelocityPoint` exists as a keyframe type. Waiting on the player side, not on a decision. There is a `// TODO` at the import site. |
| **Per-axis parent inheritance** (`p_t`, e.g. `"100"` = position only) | `parent_channel_mask` | this format inherits position, scale and rotation together |
| **Parent time offsets** (`p_o[3]`, seconds) | `parent_time_offset` | a child cannot lag its parent here |
| **Radial gradient** (`gt` 3, 4) | `gradient_radial` | falls back to the flat start colour |
| **Depth of field** on the background | `parallax_depth_of_field` | |

### 5.2 Partial conversions

| Thing | Kept | Lost | Code |
|---|---|---|---|
| Linear gradient (`gt` 1, 2) | start + end colour as a two-corner `ColorHorizontalKey` | rotation `gr`, scale `gs` | `gradient_linear` |
| Film grain | intensity | size, mix (this format's grain has a preset + an intensity) | `grain_shape` |
| Glitch | intensity, driving both the analog and digital effects | width, speed | `glitch_split` |
| Camera shake | intensity | nothing — Afterbeat carries no rate; speed 20 and per-axis 1 are this engine's own | — |
| Bounce easing | the motion's character | the exact curve | `ease_bounce` |
| Object origin (`o`) | converted to `Pivot` as `0.5 − origin` | **this is an assumption**; the two measure the same idea from opposite sides. Objects with a non-centred origin are worth checking by eye | `origin_pivot` |
| Text | the string, verbatim | inline TMP-style tags (`<align>`, `<color>`, `<size>`, `<font>`, …) are kept as **literal text**, not interpreted | `text_inline_tags` |
| Parallax layers | objects, colour, static transform, the loop baked into keyframes | per-layer depth as a *parallax factor* (this format has no camera-relative depth — layers only order themselves), and the layer's palette override is applied once at import rather than staying live | — |
| Marker | frame, name, description | colour. Afterbeat's `c` is an index into the editor's own note palette, which the wiki does not publish, so it cannot be resolved to a colour — every imported marker is white | — |
| Checkpoint | frame, name, **respawn position** (`Space = World`) | nothing. Afterbeat has no active flag or colour on a checkpoint; both are invented here (`Active = true`, white) | — |

### 5.3 Capacity truncations

This format caps things Afterbeat does not. Each truncation is reported.

| Cap | Value | Behaviour | Code |
|---|---|---|---|
| keyframes per track | `LevelRules.MaxObjectKeys` = 32 | the tail is dropped — **truncated, not thinned**, because dropping every other key changes the motion everywhere while cutting the tail leaves everything before it exactly as authored | `keys_over_cap` |
| markers | 1024 | rest dropped | `markers_over_cap` |
| checkpoints | 128 | rest dropped | `checkpoints_over_cap` |
| prefabs | 64 | rest dropped, with their placements | `prefabs_over_cap` |
| parallax loop keys | `MaxParallaxLoopKeys` = 32 | the loop is baked as far as it fits and then stops | `parallax_loop_truncated` |
| two keys on one frame | — | later wins (`RuleCollectionUnique` forbids duplicates); a higher framerate keeps them apart | `keys_collided` |

### 5.4 Editor bookkeeping, dropped without a report

Not worth a line each in a report an author reads — none of it affects how a level plays or looks:

`editor.general.*` (complexity, theme, test_mode, text_select_objects, text_select_backgrounds,
outline_mode, collapse_length), `editor.grid.*`, `editor.preview.*`, `editor.autosave.*`,
`editor.bpm.snap.*`, `editor_prefab_spawn` (six hotkey slots), and per-object `ed` (lock, collapsed,
timeline tint `tc`/`bgc`, bin, editor layer).

All of it **survives a `.vgd → model → .vgd` round trip** via `[JsonExtensionData]`; it is only absent
from the *converted* level.

### 5.5 Metadata

Dropped: `beatmap.workshop_id`, `beatmap.visibility`, `beatmap.changelog`, `beatmap.date_edited`,
`beatmap.game_version`, `song.difficulty`, `song.cam_jiggle`, `references.game`
(codes `meta_workshop`, `meta_changelog`, `meta_difficulty`).

Left **unset rather than guessed** (`meta_licensing_unset`): licence, age rating, content descriptors,
per-resource attribution. Nobody can infer a licence from a level file.

### 5.6 Structural gaps worth naming

- **Audio.** Afterbeat has no reference to its song anywhere in either document — the file just sits
  in the folder. The host that opened the folder supplies the file name; the track is built there,
  not in the importer. No song found → `audio_missing`, and the level imports without audio.
- **Level length.** Afterbeat stores none: a level is as long as its song, and this library cannot
  open a song. The timeline is **measured** as the furthest of every object lifetime, checkpoint,
  marker and event keyframe, plus a `TailFrames = 60` tail.
- **Prefab placements are not materialized.** The SDK writes templates and placements; the copies that
  actually draw are made by `Core`'s `PrefabMaterializer`, which lives in the Unity project. The
  editor does this once, right after the import (`placements_need_materializing`). An import used
  somewhere without a materializer produces a level whose prefabs are in the file and invisible on
  screen — the same state a placement created by hand is in.
- **Prefab lead time** (`.vgp o`) has no equivalent (`prefab_lead_time`); a placement starts where it
  sits. **Preview images** are not decoded (`prefab_preview`) — the SDK has no image loader.
- **Nothing is imported into** `GameEvents.ScreenLimits`, `GameEvents.Backgrounds` or `PlayerEvents`.
  Afterbeat has no screen limit and no player toggles; its background colour arrives through the
  theme's `base_bg` slot instead of as a `Backgrounds` keyframe track.

---

## 6. What is skipped — this format → Afterbeat

Export is lossy **by construction**: this format grew past the one it writes to. What the exporter
owes the author is therefore not fidelity but honesty, so every one of these is reported.

### 6.1 Whole subsystems with no destination

| Thing | Code |
|---|---|
| **Particle effects** — `EffectObject`s and `Level.Resources.Effects` | `effects`, `effect_resources` |
| **Audio, entirely** — the track list, per-track offsets, `Speed`, `AudioLayer` and all 11 DSP effects. An Afterbeat level is *one song file in a folder*. The song is **not copied** by the export; put it in the folder by hand | `audio_tracks` |
| **Level-authored geometry** — `Level.Resources.CompositeShapes`. Those objects fall back to a Square | `shape_resources`, `shape_not_representable` |
| **Textures** — Afterbeat objects carry no image | `texture_resources` |
| **Anchors** — `AnchorsMin`/`AnchorsMax` | `anchors` |
| **Per-character text effects** — `Fillments`, `Appearings` | `text_effects` |
| **Per-instance prefab overrides** — `PrefabObject.Modifications` | `prefab_modifications` |
| **Licensing** — licence, age rating, content descriptors, per-resource attribution. Worth naming separately: an exported level arrives elsewhere with its attribution stripped, which is a licensing problem rather than a rendering one | `meta_licensing` |

### 6.2 Reduced to something smaller

| Thing | Reduced to | Code |
|---|---|---|
| Per-corner colours (`ColorHorizontalKey`/`ColorVerticalKey`/`Color4X4Key`) | the average of the corners | `color_gradient_flattened` |
| Random values (`FloatMinMax`, `Vector2Rect`, `Vector2Circle`, …) | the midpoint of the range | `random_resolved`, `color_random_resolved` |
| Literal colours | the nearest slot of the reference theme | `color_literal_matched` |
| Theme slots outside a palette (the free bands) | the palette's first entry | `color_theme_slot_outside_palette` |
| An animated `Pivot` | its first keyframe (Afterbeat's origin is a static field) | `pivot_animated` |
| `Scales` (this format has both a size **and** a scale multiplier) | dropped; only `Sizes` becomes Afterbeat's scale | `scale_track_dropped` |
| Beat segments | the **first** one only — Afterbeat stores one tempo per level | `beats_single_tempo` |
| `Checkpoint.Space` other than `World` | exported as if it were world-space | `checkpoint_space` |
| A collider that differs from the drawn shape | the drawn shape (Afterbeat hits objects with what they are drawn as) | `collider_differs` |
| Localized `IString` text | empty | `text_localized` |
| Authors past the second | dropped — Afterbeat records one creator and one artist | `meta_authors` |
| `AnalogGlitch` + `DigitalGlitch` | one glitch keyframe, keeping the digital intensity | `glitch_merged` |
| Post-processing with no counterpart: MotionBlur, ColorCurves, LiftGammaGain, ShadowsMidtonesHighlights, WhiteBalance | dropped | `postprocessing_unsupported` |

### 6.3 Skipped outright

- **Inactive objects.** Afterbeat has no `Active` flag, so an object turned off here would silently
  become a visible one. It is skipped instead (`inactive_objects`) — a level that plays differently is
  worse than one missing a decoration the author had already turned off.
- **Parents Afterbeat cannot name**: `ObjectId.LocalPlayer`, `ObjectId.PrefabRoot`. Those objects
  export as roots (`parent_unresolvable`).
- **Not exported at all**, with no report line: `GameEvents.ScreenLimits`, `GameEvents.Backgrounds`,
  `PlayerEvents` (Visibles/Controls/Collisions), `Level.Hints` (capacity + font caches, advisory by
  definition), `LevelSettings.Seed`, `ShapeObject.ShaderType`, `TextObject`'s font resource, font
  size, alignment, word wrap and appearing mask, `Marker`/`Checkpoint` colour, `Checkpoint.Active`.
  **This is the one part of the ledger that is silent, and it should not stay that way** — see §8.
- **Prefab type** is always written as Misc 1.
- **Cover art** is not written: Afterbeat reads `level.jpg` from beside the level file, not from the
  metadata (`meta_logo` is informational).

### 6.4 Range mismatches

| Value | Here | There | Effect |
|---|---|---|---|
| draw order | `Layer` ∈ [−1000, 1000] | `d` ∈ [0, 60] | a level using the whole range loses ordering **at the extremes**, not everywhere |
| easing | 29 curves | 23 curves | see §3.3 |
| shapes | 78 presets + arbitrary authored geometry | 25 fixed | see §6.1 |
| themes | 64 slots, RGBA | 34 colours, RGB | the free bands and all alpha are unreachable |

---

## 7. Known unknowns

Gaps in the **description**, not in the converter. Each is a place where a real level may carry
something this mapping has never seen.

1. **`Object Data` is marked `{{Proofread}}`** on the wiki ("mostly copied directly") and its shape
   table is behind the game: the editor has **custom polygon shapes** (number of sides, roundness,
   thickness, slices, inverted) whose JSON keys are undocumented. An object using one imports as a
   Square with `shape_unknown` reported.
2. **`Level folder` is a stub.** File names (`level.vgd`, `level.jpg`, the song as `.ogg`/`.mp3`/
   `.wav`) were recovered from version-history pages, not from a specification. The host **probes**
   for them rather than assuming them; the metadata file is found by its `.vgm` extension because its
   name is documented nowhere.
3. **Randomization type `2`** is missing from the wiki's own table. A file carrying it is genuinely
   unknown, not a member nobody wrote down.
4. **`prefab_objects` entries carry no time** in the wiki's tree. That is almost certainly incomplete;
   the importer spans a placement across the whole level so the template's own objects decide when
   anything plays, and any real `st` survives in the extension data.
5. **`editor.bpm.BPMValue`** duplicates `bpm_value` and is documented as possibly unused. Both are
   carried so a round trip does not decide which was right.
6. **Four `.vgm song` fields** (`bpm`, `time`, `preview_start`, `preview_length`) are documented as
   unused constants. Transcribed, read by nothing.

**This is why every wire model carries `[JsonExtensionData]`.** Unknown keys survive parse and write,
so a `.vgd → model → .vgd` round trip is lossless even for what this build has never heard of — and
that round trip is a real test rather than a comparison of the subset the models happen to know.

---

## 8. Open work

1. **Report the silent export drops** listed in §6.3. Everything else the export gives up has a report
   code; that list does not, and an author has no way to learn about it except by reading this file.
2. **Player force** (§5.1) — wire `events[13]` into `PlayerEvents.Velocities`/`VelocityPoints` once
   those are switched on. The keyframe type already exists.
3. **Custom polygon shapes** (§7.1) — the corpus is what will reveal their keys. Once known, they are
   a `ShapeSynthUtils.Polygon`/`Ring` call away, since the generators already take sides, thickness
   and fraction as parameters.
4. **Object origin → pivot** (§5.2) is an assumption stated as a rule. A real level with off-centre
   origins is what confirms or corrects it.

## 9. Verifying against real content

No Afterbeat level lives in this repository — it is other people's user content, and the SDK is a
public MIT library. `Tests/Interop/AfterBeat/AfterBeatCorpusTests` reads a folder named by the
`BH_AFTERBEAT_CORPUS` environment variable (point it at the `afterbeat` folder beside the game's own
saves) and, for every `.vgd`/`.vgt`/`.vgp` under it, asserts: it parses, it converts, the result passes
`ValidationFacade` with no error-level issue, and it exports back. With the variable unset or the
folder empty the fixture **passes having checked nothing** and says so in the log — a corpus that is
legitimately absent must not be a red suite.

The symptoms to look for by eye, each pointing at exactly one law in §2:

| Symptom | Broken law |
|---|---|
| objects appear correctly and never move | §2.3 — keyframe locality |
| objects spin at thousands of degrees | §2.4 — degrees written as radians |
| a whole parented hierarchy draws at the wrong depth | §2.5 — absolute depth read as a local layer |
| the level plays too fast or too slow | §2.1 — the wrong framerate on export |
| fades are gone, everything is fully opaque | §2.6 — the opacity branch |
