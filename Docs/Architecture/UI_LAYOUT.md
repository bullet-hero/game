# Screen edges and corners

Two halves of one decision. Mobile is a first-class target, so no screen may lay itself out against
the physical screen edge - and once every screen is inset from that edge, a panel still meeting its
neighbour at a hard 90 degrees is what reads as unfinished. Nothing in the UI is square by intent.

## Safe area

`Services.Root`'s `SafeAreaService` insets **every** screen from `Screen.safeArea`, walked down from
the panel root. A new screen is inside the cutouts without doing anything, which is the point of
driving it from the root rather than asking each screen to opt in. `RootViewsService` registers the
one panel root once per session, which is why no screen scope mentions it. Every edge is floored at
`SafeAreaInsets.MinInset` as a MAXIMUM against the cutout, never a sum - which is what gives PC, where
no cutout is ever reported, a base safe zone from the same code path.

The numbers come from `Services.Shared`'s `SafeAreaInsets`, resolved in FRACTIONS of the screen and
multiplied by the root's own layout size, so the panel's `ScaleWithScreenSize` mode is never
reimplemented, and the Y axis is flipped exactly once (`Screen` is bottom-up, every UI Toolkit inset
is top-down). `UI/SafeAreaInsets.cs` converts `Screen.safeArea` into panel-space insets for a root of a
given layout size, plus a `Normalize` that returns it as a fraction of the screen. Pure math, no
state, no Unity object - which is why it sits in `Services.Shared` rather than beside
`SafeAreaService`, the only current caller: the camera framing and HUD work that will want the same
numbers lives in other `Services.*` assemblies. The floor is a `Mathf.Max` against the resolved
cutout, never a term added to it.

### Every inset is a margin, never a padding

This is a correctness requirement, not a style preference. Unity's own docs give an absolutely
positioned element a computed width of `parent-width - left-offset - right-offset` - the parent's
WIDTH, not its content box. Yoga lays an absolute child out against the border box and never
subtracts the parent's padding, and every direct child of a screen root here is `position: absolute`,
so a padding on the root is a silent no-op on all of them. A margin is honoured on both kinds of
child and on both edges.

### Every edge has a floor

`SafeAreaInsets.MinInset` is **12 panel points**, the same rung as `--radius-panel`. It is a MAXIMUM
against the cutout, never a sum: an edge a notch already cleared keeps exactly the inset the device
asked for, and every edge reporting nothing - which on a desktop monitor is all four - still gets 12.

That single number is what makes one system serve PC and phone at once, and it is the only reason
the service is worth ticking on PC at all, where `Screen.safeArea` is the whole screen and the walk
would otherwise write four zeros forever. It is in PANEL POINTS, like every number in a stylesheet
here, so it scales with the panel exactly as the UI it holds off the edge does; it is capped at a
quarter of the panel per axis, so two opposite edges can never eat a small panel whole.

### The walk: one three-way decision per element, steered by two USS classes

- **unmarked** - inset it with a margin, and stop descending. Everything under it moved with it.
- **`safe-area-bleed`** - do NOT inset it; apply the same rule to its children instead. Its own box
  still reaches the physical edge, so a background or a dim overlay painted on it covers the cutout
  while its content moves in. It therefore means both "I am a background" and "pass through me",
  which is what each screen's transparent `TemplateContainer` in a `*Root.uxml` needs - the opaque
  `bg1` container one level below it is what has to reach the edge, so both carry the class.
- **`safe-area-ignore`** - leave it and its whole subtree alone. For a COORDINATE SURFACE whose
  geometry is read back: the editor's `input-camera`, the context menu's backdrop (it places its menu
  with `style.left` from a pointer position).

Neither class needs a stylesheet entry - they are read with `ClassListContains`, never matched by
USS. An element that will be INSET must not size itself with `width: 100%`: a percentage resolves
against the parent, so the margin moves it without shrinking it and it overhangs by the inset. Use
`inset: 0`, let it grow, or mark it `safe-area-bleed` and let its children take the inset.

### `safe-area-bleed` on a panel with SEVERAL children insets each of them separately

On a panel laid out as a row that is a defect rather than a nuance. The two editor settings screens
(`EditorSettingsScreen.uxml`, `LevelSettingsScreen.uxml`) carried it on their `bg1` root, so the
navigation column and the view host each took the inset on all four edges - a DOUBLED gutter down
the middle where they meet, and a view stopping short of the panel it lives in on the other three.
The class says "I am a background, pass through me"; a screen PANEL is not a background and takes one
margin as a block. Reach for `bleed` when exactly one child under it is the thing to inset.

Settings hit the same defect from the other side: its `bg1--screen` root SHOULD bleed (it is opaque
and `covers-world`, so a cutout left unpainted shows a cleared frame), but its header and its tabs
were two children, so the top inset landed twice - a status-bar-sized hole between them in portrait.
The answer there is a plain `settings-body` wrapper under the bleeding root, which takes the inset
once. Removing the class, the editor screens' answer, is right only for a panel that need not reach
the edge.

### Cadence and diagnostics

The service re-applies every frame (`ApplyEveryFrame`, a `const` to flip): the walk descends through
bleed elements only and stops at the first element it insets, so it visits dozens of elements rather
than the whole tree, and nothing depends on catching a layout or rotation event at the right moment.

`LogFirstApply` prints one line per screen with the screen size, the reported safe area, the panel
size and the resulting insets - "nothing moved" has several causes that look identical on screen (a
plain Game view rather than the Device Simulator being the most common), and the line says which.

### Nothing outside the UI reads this yet

The gameplay camera still frames the level against the whole screen, so a notch can cover level
content on a phone. That is a separate decision about fairness, not an oversight of this system -
`SafeAreaService.NormalizedSafeArea` / `Changed` is the hook when it gets made.

## Corners

### Radii are a scale, not a number per rule

`Style.uss`' `:root` names five rungs:

| Token | Size | Role |
|---|---|---|
| `--radius-window` | 16px | a modal card |
| `--radius-panel` | 12px | a docked screen panel |
| `--radius-control` | 8px | buttons, foldouts, dropdown popups |
| `--radius-field` | 6px | text fields, dropdowns, checkmarks |
| `--radius-small` | 4px | timeline clips, list rows, swatches, chips |

A rule picks the rung its ROLE sits on. A literal `border-radius` in a stylesheet is a bug unless the
element is genuinely off the scale.

### The ground classes carry it

`.bg1` is always a screen panel or a modal window, never a decoration laid over something; `.bg2` /
`.bg3` are the plates inside one. So a new panel is rounded by taking the ground it already needed.
`.background` - the class every modal already carried and nothing styled - is what lifts a window
from the panel rung to the window rung.

### UI Toolkit does not clip a child to its parent's radius

A rounded container whose child paints into a corner needs `overflow: hidden` too, which is why
`.bg1` carries both. The plates do NOT: the element that *directly wraps* Painter2D-drawn content (an
audio waveform, a shape or theme preview, a curve/gradient canvas) must not open a clipping context
around it - that emptied every shape preview once already, recorded on `SearchStyle.uss`'
`.search-cell--grid`. A clip further up the tree is fine; all of them already draw inside a
`ScrollView`, which clips.

**A rounded clip is a STENCIL clip, and on a screen-sized panel it is a frame rate.** A plain
rectangle clips in the shader for free; rounded corners make UI Toolkit write the shape into the
stencil on the way in and again on the way out - two more fills of the panel's area every frame. On a
phone that measured 1.5-3 ms of GPU for Settings (`Docs/Issues/UI_FILL_HISTORY.md`).

**A `.bg1` the size of the screen is square: `.bg1--screen`.** Rounded corners belong to something
sitting ON the screen; a panel that IS the screen looks clipped at its four corners - and with a
radius of 0 its clip is a free clip rect again. Carried by the three settings screens, the error
screen and the editor's two edge-to-edge tool windows (generators, beat grid). A window with margins
around it keeps its radius and its stencil clip, whose cost scales with its area.

### `covers-world`: an opaque full-screen view stops the world being drawn

An element carrying `covers-world` (Settings, the error screen, the editor's two settings screens,
its generator and beat windows) turns the world camera OFF while it is displayed - `Services.Root`'s
`WorldCoverService`. It is found in the tree, once per screen swap, so an unmanaged view qualifies as
much as a managed one; an element ADDED at runtime needs `WorldCoverService.Invalidate()`.
Rendering only: the level keeps simulating underneath, which is what lets the editor play on under
its settings. **Only an opaque, full-screen view may carry it** - anything the world shows through
would show a frozen frame or a cleared one.

`Services/WorldCoverService.cs`: candidates are found in the panel TREE, not in the ViewManager stack - two of them are unmanaged
views; `ScopeManager.OnLoad` / `OnUnloaded` mark them stale. The world drawn behind Settings was most
of what Settings cost a phone's GPU (`Docs/Issues/UI_FILL_HISTORY.md`). The camera component is
disabled and nothing else touched, so simulation, audio and effects run on - effects are stepped by
the level's clock, never by visibility. Something still has to present the UI: in the game
`GameCameraService`'s presenter does (stale level frame + UI), everywhere else `WorldCoverService`
owns a presenter that clears and composites. Exactly one of the two, decided every frame off
`OverlayUICompositeFeature.LevelFrame`, or the UI is composited twice.

### Rounded panels need a gap

Two rounded corners that touch leave a lens-shaped notch that reads as a rendering defect.
`EditorStyle.uss` gives the editor's docked panels a 4px margin for exactly that reason - the number
is that screen's, so it lives there and not in `Style.uss`.
