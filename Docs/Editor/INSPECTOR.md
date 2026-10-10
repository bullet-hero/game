# Inspector tabs and modals: design facts

The decisions behind the right-panel inspectors (`Assets/Code/Services/GameEditor/Inspector`,
`InspectorKey`, `InspectorEffect`, `InspectorAudio`) that the code cannot say by itself. The routing,
registration and the multi-edit rules are in the folders' `CLAUDE.md` files; what a template root
looks like in the Object tab is in `PREFAB_MODE.md`; the search engine behind the pickers is
`Docs/Architecture/SEARCH.md`.

## Object tab (`Inspector/`)

- **Binds a SET by id, never by reference.** `OpLevelChangeObjectType` REPLACES the `RectObject`
  instance, so a cached reference goes stale on an ordinary edit. `BaseInspectorObjectView.Objects`
  re-resolves on every access and an id that no longer resolves drops out, which is also what lets
  the `AnyApplied` refresh survive an operation that deleted part of what was bound. `Object` is the
  representative: what a single-value read shows when the targets agree, and the first of them when
  they do not - the mixed marker is a signal beside it, never a replacement.
- **`InspectorView` rebinds off the whole selection once**, coalesced onto the next frame. Binding per
  `OnAdd` was "last one wins". `SelectionService.OnChanged` is the "the set really changed" channel
  (`OnReaffirm` is the visual replay after every edit), and the coalescing makes the
  `DeselectAll` + N x `Select` storm of an Undo cost one rebind instead of N + 1.
- **There is one bind path for both scopes.** `Rebind` copies the scope-relative `SelectionService`
  and splits against `GameData.ActiveObjectScope`, which is the open template inside Prefab Mode, so
  `ObjectId.PrefabRoot` binds like any object (`SelectionBuckets.Split` goes through
  `ObjectScopeExtensions.TryGetObject`).
- **The leaves do not own their visibility.** Their root is the shared `inspector-tab` Tab element, so
  the base `View.ShowImpl` (an inline `display`, which beats any USS class) would override what
  `TabView` applies when the tab is switched away from; `BaseInspectorObjectView.ShowImpl` is a no-op.
- **The Resolved foldout reads the simulation, never a re-derivation.** Every number comes out of the
  arrays the renderer consumes (`LevelFrameState`), the rule `InspectorShapeView`'s resolved-shader
  label follows too: a readout that recomputes its subject can disagree with the pixels. Inside a
  template nothing is simulated, so the foldout is not shown at all (rows of dashes plus a note
  explaining them are worse than no foldout); the keyframe indicators read the model and would still
  answer. Three gates make a frame free: collapsed (the default), rows not displayed in the hierarchy
  (`resolvedStyle.display` on the element reads Flex even on a collapsed panel or another tab, and the
  VContainer tick keeps running) and nothing simulated yet. Values gather every tick, KEYS only on a
  frame change or an applied operation.
- **Resolved details.** `FrameSnapshot` takes the frame's arrays once: `LevelFrameState` is a large
  non-readonly struct, so passing it as `in` makes the compiler copy it before every member access
  (Rider reports an impure call on a readonly variable), paid per object per row; a `NativeArray` is a
  handle, so the snapshot copies pointers. Differences are per component (`ValueMixedMask`) and EXACT:
  the question is whether two objects resolved to the same value, a tolerance would hide a real
  difference, and both sides come out of one computation. `ResolvedRowElement` is hand-built, not
  cloned from a `.uxml` (the rows depend on the `ObjectType`, and a template would need a serialized
  slot on `EditorSettings` assigned by hand) and its dirty check compares the formatted TEXT: writing a
  `Label` costs layout plus text shaping per row per frame, and at three decimals a slow value keeps
  one string for dozens of frames. `ToString` only runs on a real difference, so the `StringBuilder` is
  per row.
- **Collision toggle with several objects bound** has three readings (all on, all off, split); the split
  gets the disabled icon plus the mixed class, since a third icon would be a design decision the row
  does not own. A click follows the REPRESENTATIVE's state, so "switch off" reaches the objects that
  were already off too. `_cachedColliderId` remembers the last enabled `ShapeId` while collision is
  off; there is no stable default shape id (game-defined shapes carry author-assigned guids), so
  enabling with nothing cached needs an explicit pick. Game-defined textures share ONE atlas
  `Texture` and differ only by `uv`; re-assigning the identical reference does not reliably repaint
  the `Image`, so the preview is cleared first.
- **The Prefab leaf.** Edit Prefab stays disabled, not hidden, when `CanEnter` refuses the template
  (already open further out, or past the inheritance limit): a vanishing button reads as the
  placement having lost its template. Both buttons are single-target, since Prefab Mode edits one
  template through one placement, and `ActivePlacement` can be null (a session opened from the
  resource list has none). A Modification row shows the member NAME from `ModificationTable`, or the
  raw number when nothing declares it (an override at a field this build lacks is what a person needs
  to see). Flatten is NOT `ExecuteForAll`: the confirmation makes a multi-selection one decision, so
  the whole set goes to `PrefabFlattenService`. `OnPrefabPicked` has two shapes: a Library-tier pick
  (`SearchOrigin.Library`, in this device's prefab library but not in the level) also imports the
  resource, in the same undo step.
- **Object-tab reparenting.** The reserved parents carry their ids (-1, -2, -3) exactly as a real one
  does, and the names come from the picker's own option keys, so the button and the window read the
  same in every language. There is no "open parent prefab" button; the way in is the Prefab tab's
  Edit Prefab and the prefab resource list, which describe a TEMPLATE. The string key
  `editor_inspector-open-parent_prefab` stays in the table, an orphan key costing nothing where
  removing one is a separate destructive sync. The span row writes an ABSOLUTE span to every target;
  shifting a selection by a delta is the timeline drag's job (`OpLevelObjectMove`), and one control
  doing both would make the same number mean two things.
- **A `PrefabObject` placement's type dropdown is disabled, not hidden** (it needs a `PrefabId` at
  creation and carries a materialized subtree, see `OpLevelChangeObjectType`); one placement in a
  multi-selection disables it. A template root is the opposite case: its span block is swapped for the
  Frame Length row (`PREFAB_MODE.md`). The span block is three rows tall, so `FrameSpanView` owns a
  slot centred on the Start+End pair for the override dot; moving the dot there keeps every override
  dot one identical control. One dot covers `Span` (a materialized child's override) and
  `PlacementDuration` (a placement's length).
- **The Layer field comes from `EditorScreen.uxml`**, so it cannot become a `BoundedIntFieldRow`
  without editing that file; the bound is applied on commit and shown as a tooltip.
  `_globalLayer` is derived (`LayerMath` parent-chain sum) and stays read-only.
- **The Effect quick-params box** (`InspectorObjectEffectView`): the EffectId picker can MINT a preset,
  because that field is empty the moment an effect object is created. Create commits its own
  operation and the pick commits `OpLevelObjectEffectId` on top, two undo steps for two edits. None is
  an answer: `EffectId.Null` is legal authored data (a group node that emits nothing; `BuildInstancesJob`
  treats any unregistered id as valid), and the option is the CALLER's, as for the Shape and Texture
  rows. Fan-out is over the distinct `EffectId`s (`InspectorEffect/CLAUDE.md`).
- **Text alignment grid** with disagreeing targets highlights no cell, and a click still commits the
  absolute alignment to every target, so the same-cell no-op is skipped while mixed.

## Modal pickers and editors (`Inspector/Contextual/`)

- **`CurveEditorView`**: the Broken and Weighted tangent toggles belong to the SELECTED KEY, so they
  sit beside Time/Value rather than beside the Pre/Post Wrap dropdowns; an author can ignore both
  entirely.
- **`StringLocalizedEditorView`** rebuilds rows only when the entry count changes; a text or code edit
  mutates `_current[index]` in place and commits without rebuilding, so typing keeps focus and cursor.
  The delete cross zeroes the button class' horizontal padding (10px plus 4px of border per side
  leaves 4px for a glyph that wants 18) instead of widening the 32px square.
- **`ThemeRefSelectorView`** calls `Show()` BEFORE filling its labels. It detaches itself while hidden
  (`DetachWhenHidden`), so `Show()` is an ATTACH, and UI Toolkit resolves the localized text bindings
  of the two side labels at attach time; filling first let the binding's "None prev" overwrite the
  written theme. The Prev/Next halves show the two `ThemeKeyframes` around the caller's frame ("None
  prev"/"None next" when a side has none). Theme existence is decided by `LevelState.Themes.Matrices` (the map `ResolveColor`
  reads), not `Level.Resources.Themes`, which holds user-defined themes only; a game-defined side
  would read "not found" while rendering fine. A side prints three lines, the third per THEME (two
  themes can name one slot differently), and the id on a line of its own (a `ThemeId` is a guid and
  wrapped across four lines when appended to the name in brackets).
- **`SearchPickerView`** replaced nine modals. Its parts that are decisions:
  - **Results are one FLAT ranked list**, not game-defined/user-defined sections: a section that splits
    the best two matches apart works against the ranking. An untouched picker keeps the old order
    because each provider numbers both tiers with one running `SearchEntry.Order`
    (`SearchService.IsBetter`); the Game/Level chips narrow to a tier without touching the ranking
    inside it. Shape is the one domain with a filter of its own, because 497 built-in shapes is the
    only collection too big to always type a name for.
  - **The grid is virtualized by the ROW**, because a `ListView` cannot wrap. A `ScrollView` of one
    cell per entry laid out and drew all of them: 497 shape cells with a `Painter2D` preview each is
    6798 triangles of Fill+Stroke for a viewport holding about a dozen. Wrapping is arithmetic on the
    viewport width (`ResolveGridColumns` measures the ListView's own viewport, so the scrollbar is
    already subtracted). The width is unknown until the first layout, which comes AFTER `Open` built
    the rows (the modal is `display:none` until Show), so the rows are resolved again on every
    `GeometryChangedEvent`. `GridCellWidth` is `.search-cell--grid`'s 180px plus the 3px margin on
    both sides (`SearchStyle.uss`), written out because the alternative measures a cell that does not
    exist yet; move it with the width.
  - **One index space, options first.** A pooled cell is bound by position, so its click handler
    resolves `userData` at click time instead of closing over an index; nothing caches the option
    count. The pinned fixed row is the LIST layout's answer only (a `ListView` owns every child it
    draws), and "None" belongs among the things it is an alternative to.
  - **The trailing redraw is a fallback.** `QueryAsync` re-collects after the last domain reports over
    the same index and query, so a partial already drew what it produces; drawing again rebuilt 497
    cells for nothing and was the opening hitch.
  - **Filters are the DOMAIN's property** (`ConfigureFilters`), reset on every opening, since the
    shape and collider fields open the same picker in turn and a carried filter reads as an empty
    catalogue. The parent picker opens on "on screen" every time (an object is nearly always parented
    to something visible at the playhead); level scope only, since `ObjectSearchProvider` answers the
    tag off the simulated frame and a template is not simulated.
  - **`Pick` hides BEFORE invoking and reads the callback out first**: the callback commits an
    operation that can reopen this picker (a generator form rebuilding its rows), and a later Hide
    would close the new opening. `CreateAndPick` routes a created value through the same `Pick`; the
    results index is stale by then and deliberately not refreshed. `ShowImpl` drops everything the
    opening carried, because a stale callback fired later commits against a field the author left.
  - **The origin chip** is the row's first child in the UXML, and `margin-left: auto` absorbs the free
    space to the LEFT of whatever carries it, so the two bars are added and the chip is brought to
    front.

## Keyframe tab (`InspectorKey/`)

- **A leaf's `Unbind` is unconditional.** `KeyTrackMultiEdit.Collect` clears the bound list before it
  resolves anything, so a `Bind` whose keyframes are all gone (a delete, an Undo) reaches its own
  `Unbind` with the list already empty; a leaf guarding on it left its foldout open for the rest of
  the session. Every `Unbind` is idempotent and cheap.
- **`KeyTrackMultiEdit`.** Gathering SKIPS a target it cannot resolve (a selection outlives the key it
  named after an Undo or a Move; one stale entry must not blank the editor). Fanning out builds a
  FRESH keyframe per target: a shared instance would move every selected key onto the
  representative's frame, and `Frame` is unique per track (`RuleCollectionUnique`), so the losers
  would silently overwrite each other. `KeyTrackTargets` has three shapes because the domains differ
  in what owns a keyframe (a `RectObject`, a `LevelTrack`, nothing); the owner travels WITH the frame.
- **The Frame field MOVES a keyframe** (the structural Move operation; payload and Ease untouched) and
  reads the live `_frameField.value`, never `evt.newValue`: UI Toolkit pools `ChangeEvent`, so after the
  debounce delay the event reads back as 0. A multi-selection shows a dash and disables it, because
  one number for several keys would collapse them onto each other; the timeline drag is the tool for
  that. The last LOCAL frame a key may take is `FrameRules.LastFrameOf(FrameDuration)`, not the duration.
- **Undo/Redo reaches the view through `AnyApplied`**, so every bound leaf re-`Bind`s (cheap to repeat)
  or shows values it never pushed. A change of ease is cross-track by design: a Position+Rotation
  selection is ONE undo step, the batch is owned by `InspectorKeyView` and each track only adds to it
  (`IInspectorKeyTrackView.AddSetEase`). Every selected track is bound and visible at once.
- **Color** serves `ShapeObject.Colors` and `TextObject.Colors` (same wire key, two ids), so a selection
  can straddle both; the representative decides the mode, targets of the other kind are dropped, and the
  corner colours are written to every bound key as an ABSOLUTE value (the shape follows the
  representative too). The override toggle reads "any of the two".
- **Rotation's arrow is the ROLL.** `CircularAngleView` draws Min, Max and the value this keyframe
  actually rolls. The midpoint is a number the level never uses (randomness is addressed, root
  `CLAUDE.md`), so averaging pointed at an angle the object never takes. The caller resolves the roll
  the way playback does: the authored `IFloat` becomes the `FloatKeyState` the jobs read and
  `StateValuesExtensions.GetFloat` answers it against `RandomSource.Key(track, GLOBAL frame)`, with
  the GLOBAL frame (keyframes are local to the span; a wrong frame is invisible until a level with a
  non-zero span start rolls differently in the editor). A caller that cannot resolve passes null and
  gets the midpoint. Hence `InspectorKeyValueTrackView` exposes the representative's owner object and
  the level to `ExtractValue`, null outside a bind.
- **Camera shake** is a switch over the Intensity field: zero intensity is the model's own off state,
  so nothing is added to the format and a hand-authored zero reads as off. `_lastActiveIntensity` is
  session state in the view, not a `ShakeKey` field, because a stored "was active" bit would be a
  second answer to one question and the file would carry a value nothing plays.
- **Font size** (`_rememberedMin`): toggling auto sizing moves the plain value onto the ceiling and
  back, so a round trip loses only the FLOOR. That is session-only editor state; the model holds
  exactly one of the two classes and a file remembering the other would store an editor undo.
- **Pivot** alone offers shape presets: an anchor positions inside the PARENT's rect and a camera has
  no shape, so only the pivot decides what a shape rotates about. The level's own shapes are a button
  per shape the selection USES, refreshed per `Bind` (a level can hold hundreds), guarded on the
  resulting id list because each rebuild discards a `ShapePreviewCanvas` per button.
- **Text effect tracks** (Fillment, Appearing) carry a plain bounded float (a fraction of a string has
  no business being a `RandomMinMax`) and a per-keyframe mode that travels with the key like Ease. The
  mode dropdown stores the enum member NAME, so reordering an enum never repoints a choice. In a
  `Foldout` children lay out in a COLUMN, so `flexGrow` stretches vertically and width is the cross
  axis, set explicitly (`Stretch`).
- **Player Size/Speed** floats are floored but not capped, as the format is (`ValueRules`,
  `MinPlayerSize`): ten times the player's size is content. **ScreenLimit** seeds a switch into
  Fixed/Bounds with `ScreenAspect()`'s 16:9, because a 0 Width/Height makes `IsValid()` false and
  `GetAspect()` fall back to an all-covering 0 aspect.
- **Theme key** existence is `ThemeDisplayUtils.Exists` (`LevelState.Themes.Matrices`); a `ThemeId`
  can dangle (`OpLevelRemoveThemeResource` does not guard against a referencing keyframe), so the raw
  id is shown instead of a failed lookup.
- **ColorCurves** builds eight rows from one (the channel is an index everywhere, `ColorCurveChannel`).
  A row shows CLEAR, not a curve summary, when nothing is authored: null means neutral, the absence of
  an edit, which no curve editor can express. **ShadowsMidtonesHighlights** draws its graph from four
  numbers the model does not always have (a limit pair is an `IVector2`, so it can be a random range,
  and the selection can disagree): both cases show a dash.
- **Dropdown styling.** A `DropdownField` takes `dropdown1`, not `field1` (that styles a `TextField`'s
  `unity-base-text-field__*` parts, so the control came up unstyled), plus the two width lines every
  inspector dropdown carries, since `.dropdown1` is `align-self: center` and shrinks to its longest
  choice.
- **Rotation is radians everywhere and degrees on one screen**, and `AngleUnits` is the only place that
  knows (a second converter would eventually disagree, and a number 57 times too large still looks like
  an angle). EVERY numeric field of the bound variant scales, `Step` included: a step is a granularity
  in the unit of the Min and Max beside it. The bound converts with the value (`DisplayRange`): the
  field holds display units, so a degrees field checked against `ValueRules`' radian range would refuse
  everything past about 57.
- **One track, four tables, and nothing that notices when only three were updated.** A `KeyTrack` needs
  a member, a structural `OpKeyXxx`, an in-place `OpKeyXxxValue` and an entry in each map from the enum
  back to those types (`LevelKeyOperationTypes`, `LevelKeyValueOperationTypes`, `LocalTracks`,
  `EventTracks`); the maps are `switch` expressions whose default arm THROWS, so a forgotten entry is an
  `ArgumentOutOfRangeException` at the first click on that lane. `KeyTrack` is a partition into three
  disjoint groups (the object's tracks, an audio track's two, the level-global event tracks), each
  answered by exactly one table: none is the forgotten case, two is a lane whose edits land in
  whichever one the caller asked. `Color` is the one track resolved from the OBJECT, since `ShapeObject`
  and `TextObject` share it with different keyframe shapes. `LocalTracks.Get` (carries the keyframe for
  a copy) and `Scan` (allocation-free "is there a key here") are the same switch written twice, and
  a disagreement is invisible from either side: an empty scan is also what an unanimated track reports.
  `KeyTrackModificationFields` restates each operation's `ModificationField` per track so a view need
  not rent a pooled operation to read one; a wrong entry draws no marker for a real override, or one
  for an override that cannot exist, and neither throws. `Color` is its one object-dependent answer
  (two declarations, two ids).
- **A value interface without an editor is silent**: the inspector falls through to a placeholder and
  the value survives every round trip. `ValueViewTemplateCoverageTests` checks the roster against the
  SDK's value interfaces by reflection (`IVector4` and `IInt` once had none).

## Override toggle (`Models/OverrideToggle`)

A checkbox beside one or more related fields (Text Alignment's Horizontal and Vertical edit as one):
checked when the bound materialized prefab child carries a Modification for ANY of them, mixed across a
multi-selection when only some do. Unchecking removes ALL of them in one undo step
(`OpLevelObjectRemoveModifications`). There is no "create an override" action: an override only comes
from a field edit, so checking the box reverts at once. It is disabled, not hidden, when the object is
not a materialized child (plain objects, objects edited inside Prefab Mode; `ModificationRecorder.TryFind`).
