# Shared UI widgets

The reasons behind the reusable UI in `Services.Shared`: `UI/` (wrappers and faces over bound
controls), `Elements/` (custom controls and gestures), `ViewsUnmanaged/` (app-wide modals) and the
settings plumbing in `Utils/`. The per-folder `AGENTS.md` files keep a one-line core per type; this
file holds what the `UI/` and `Utils/` types are for, and the traps and measurements the code carries
only as one-line pointers. Search is in
`SEARCH.md`, the level browser in `LEVEL_BROWSER.md`, directional focus in `UI_NAVIGATION.md`, the
panel swipe in `Docs/Editor/PANELS.md`, safe-area numbers in `UI_LAYOUT.md`.

## Busy button

- **`BusyButtonView` is the VISIBLE half of the single busy slot**; `BusyGateService` is the half that
  refuses a second write. A wrapper can only be an affordance: `ShortcutId.EditorSave` (Ctrl+S) and the
  command palette reach `EditorService` without going near a button.
- **The spinner is created here**, not authored into each `.uxml`: nine buttons across four screens
  carry one, several out of shared templates. The look is `Style.uss`' `.busy-spinner`; the gate's
  tick turns it, so every spinner sits at one angle.
- **A button measures its own text only while it is a leaf.** A `Button` is a `TextElement`: its
  intrinsic size comes from a measure function the layout engine consults on childless nodes alone, so
  the moment ANYTHING is parented into it (`position: absolute` does not exempt an overlay) it is sized
  from its children instead. The spinner was added in `Register` and merely hidden with `display`, so
  every wrapped button on every screen collapsed to its padding and border, its label overflowing a box
  half the height of the identical unwrapped one. It read as a stylesheet problem. Hence the spinner is
  parented only for the length of the write, and the box is PINNED meanwhile from the layout it was
  already at (a Save that shrank its button and shifted every row under it would be the same defect made
  periodic); a button not yet laid out has no rect to pin and is left alone.
- **Two things decide whether the button is enabled** and before `available` only one could be written
  down: a screen with a conditionally usable button (a share destination's run button, Create Level with
  no preset) called `SetEnabled` itself and the two writers overwrote each other both ways (a refresh
  during a write re-enabled a greyed button; the release enabled one never usable here). `available` is
  asked on every apply, not stored, so the owner keeps its condition where it lives; null means always
  usable; `Refresh` is how the owner says its answer changed.
- `ButtonMaskGroupWrapper` opens a tab by NAME (registration order is the builder's detail; a caller
  such as the search palette knows the name) and "already open" is a no-op, since the group is a MASK
  and "open this one" must not close it.
- `UI/BusyButtonView.cs` is only ever an affordance: nothing may rely on it to keep two saves from
  overlapping. The spinner is created here rather than authored into nine `.uxml`s across four screens.

## Small wrappers (`UI/`)

- **Manually-`new`'d helpers, not DI-registered services**: `ToggleImageButtonWrapper`,
  `ButtonMaskGroupWrapper`, `PlayerLifeOptionsView`, `PlayerSpeedOptionsView`, `LoadingImageView` are
  all constructed directly (`new X(...)`) by the parent `View` that owns them, not resolved through
  VContainer - they are view-local UI composition helpers, not services. Only `SettingsView` (and the
  handful of files in `Services/Root`) are registered through a `*Scope.cs`.
- **`UI/ToggleImageButtonWrapper.cs`** wraps a `Button` + two `Texture2D`s (enabled/disabled) into a
  boolean toggle: `Value` is a `ReactiveProperty<bool>`, clicking flips it, `SetValue` swaps
  `backgroundImage` and the `:checked` pseudo-state. Used standalone (`new`, not DI) wherever a screen
  needs one image-swap toggle button (e.g. `EditorView`'s play/pause button) - not registered in any
  scope.
- **`UI/ButtonMaskGroupWrapper.cs`** is the multi-button "which of these N buttons are currently
  active" state holder, backed by `BH.Shared.Collections.BitMask64` (so it can track well beyond the
  8-ish buttons a naive bool array would comfortably manage). `Add(...)` has three overloads: bind to a
  `View`'s `Show`/`Hide`, bind to a same-named sibling `VisualElement` by name, or bind with no
  auto-behavior (caller supplies `onEnable`/`onDisable`). It diffs old vs. new mask via
  `BitMask64.GetEnableMask`/`GetDisableMask` on every click so only the buttons whose state actually
  flipped get their `Enable()`/`Disable()` called. Consumed only by `Services.GameEditor`
  (`EditorSettingsView`/`LevelSettingsView`'s tab groups) today, but it lives here as screen-agnostic
  UI plumbing, same reasoning as `UIUtils`.

## Context menu

- **`UI/ContextMenuItem.cs` + `UI/ContextMenuAnchor.cs` and `ViewsUnmanaged/ContextMenuView.cs`** moved
  down from `Services.GameEditor` when the level browser needed one. Its element lives in `Root.uxml`'s
  `overlay-host`, which is the only place above every screen AND above the modals a screen draws over
  itself - the editor's copy was declared in `EditorScreen.uxml` and therefore rendered UNDER
  `EditorSettingsScreen.uxml`, where its own browser lives. Building a row out of an `EditorCommand`
  stayed behind as `Services.GameEditor`'s `EditorContextMenuItems` - the registry cannot follow the
  item type down here.
- **`ContextMenuView` is the game's one context menu**: every surface fills it rather than building its
  own (five menus drift apart), and it sits in `Root.uxml`'s `overlay-host`, because an absolutely
  positioned element is still clipped by its own panel (a menu opened on a hierarchy row would be cut at
  the panel edge). Items are rebuilt per opening (what is offered depends on what was under the press and
  what is selected); the elements are pooled (a right-click per opening, and churn shows up as a hitch on
  a phone). Rented elements come from grow-only lists, are brought to the front in order, and have their
  click handler REBOUND per opening, or a row would run whichever action the Button held when created.
- **`IInitializable` is load-bearing**: `RegisterViewUnmanaged` does not register a `View`, so
  `RootViewsService` never sees it and `InitializeImpl` never runs; VContainer calling `View.Initialize()`
  (the signatures match) wires the backdrop and geometry pass. `HintWindowView` and `StatsOverlayView`
  use the same trick, and nothing may ALSO adopt the view (`InitializeManaged` skips the guard
  `Initialize` keeps).
- **The composite is CLEARED, never DISPOSED**: `Clear()` disposes what it holds but stays usable,
  while adding to a DISPOSED composite disposes the new subscription on the spot, silently. A
  `ViewParent` once adopted this app-wide view and disposed it on its own teardown, and every later
  opening wired a backdrop and item clicks dead on arrival, leaving a menu no press could close.
  Concretely: `EditorView` adopted `ContextMenuView` and `DangerousActionView` (`AddChild`), and the
  cost is not the double `InitializeImpl` it looks like - `ViewParent.DisposeImpl` calls
  `ClearChildren`, so the adopting screen DISPOSES an app-wide view on its own teardown, and VContainer
  dispatches `Initialize` only once per session. The second visit to the editor re-ran `InitializeImpl`
  against already-disposed `CompositeDisposable`s, which swallow every subscription added to them, so
  the menu opened with a dead backdrop and dead item clicks. Both `DisposeImpl`s `Clear()` rather than
  `Dispose()`, so a re-initialize works at all, and the adoption is gone. The same holds for every
  root-registered unmanaged view, all of which implement `IInitializable`.
- **Only a press on the backdrop ITSELF dismisses**, checked on PointerDown so a button press still
  sees the menu in place when its own `ClickEvent` fires on release.
- **The destructive class is written per opening**, both ways: a pooled Button outlives the row that
  set it (a red Delete one opening, a red Open the next). `ContextMenuItem.Destructive` is a ROLE, not
  a colour: the view writes `btn1`/`btn-dangerous1` per opening, so every menu agrees on which row is red. A disabled item is SHOWN.
- **The picture is a background, not `Button.iconImage`** (an asset-holding property; rows are built in
  four assemblies that hold no assets). A row names a USS class and `Style.uss` decides the look. The
  `--icon` class stays only while the row has one, so a row without a picture is not indented past an
  empty gutter.
- **`ContextMenuAnchor` is a snapshot** taken when the menu opens. The level plays, the camera moves, a
  timeline scrolls and a panel resizes under an open menu, so resolving "here" at click time would
  create the object where the author never pointed. `SurfacePosition` is in the surface's own space
  (world for the viewport; content coordinates for a timeline, converted by `TimelineItemsDrawer
  .TryContentToFrameLane`); only the surface can convert it. The hint system's anchor is a snapshot
  for the same reason.
- **`AnchoredPopupLayoutMath` FLIPS to the other side of the anchor** instead of sliding: a slid popup
  stays under the cursor, one twitch from invoking the item under the press that opened it (the
  direction every desktop menu flips for). Sliding remains the fallback for a popup too large either
  way, since a clipped popup with its first item reachable beats one whose top is off screen. It is in
  `Services.Shared` because its two callers (the context menu and `Services.Root`'s `HintTooltipView`)
  sit on both sides of the editor, and a lower assembly cannot lend upwards. It is
  `Utils/AnchoredPopupLayoutMath.cs`, pure `float2` math covered by `Tests/AnchoredPopupLayoutMathTests`;
  it was `Services.GameEditor`'s `ContextMenuLayoutMath` until the hint tooltip became a second caller.

## Text input and numeric fields

- `FieldInputKeyboard` answers which soft keyboard a field deserves in one place (`keyboardType` was
  never set anywhere, so every numeric field on a phone opened a full QWERTY). The sign button is a
  functional control: Android's `NumberPad` and `DecimalPad` ship NO MINUS KEY. See
  `Docs/Issues/TEXT_INPUT_HISTORY.md`.
- **`FieldInputNumbers` works on text**, because that is what the input window holds while typing:
  parsing to a number and back per keystroke rounds `0.10` to `0.1` under the caret. A COMMA IS A
  DECIMAL POINT on the way in (the soft keyboard types the device's locale, `level.json` holds invariant
  numbers) and is never produced on the way out. A numeric keyboard is a request, not a guarantee (a
  hardware keyboard, the Device Simulator and third-party keyboards type letters into a NumberPad
  field), so the window's text is filtered per keystroke rather than refused at Done, where a letter
  would surface as a commit that silently did nothing.
- **`IFieldInputOpener` is the one thing a view below `Services.Root` may ask of the input window**,
  inverted through an interface because the window and its service sit ABOVE `Services.Shared`, with no
  asmdef change (the shape `ISearchLimits` and `ILevelProgressSource` have). It is the narrow half of
  `PointerScrubService`: a field reached by a PRESS is handled there already; this is for a screen that
  opens ready to type and focuses its own field in code.
- **`ScrubGesture`: the axis decides, not the distance.** A numeric field on a phone lives inside a
  ScrollView, so one stroke means two things (sideways edits, downwards scrolls). A plain distance
  threshold gets a diagonal wrong: 6 px right and 6 px down measures 8.5 px and steals a scroll. So the
  FIRST AXIS TO CROSS the threshold wins, a tie goes to the scroll (losing an edit costs one stroke,
  losing a scroll costs the author their place), and rejection is TERMINAL for the stroke: a finger
  that started down and curved sideways is a scroll in progress, and re-arming would hand the value a
  jump the size of the panel's travel. Pinned by `ScrubGestureTests`.
- **`LevelPassphraseView` hands off to the input window on a phone**: a focused field raises the system
  keyboard over the centred prompt, so what it asks for ends up under the keys being pressed. The input
  window is a bar pinned to the top and carries `isPasswordField` with it.

## Faces over bound fields

- **`SegmentedDropdown` is a face, not a control.** The dropdown stays the element binders read and write
  (and its label and tooltip are bound to); a press sets its INDEX, so its own `ChangeEvent` reaches every
  binder without knowing this exists. It is for two to four short members (seven segments do not fit a
  phone's row; texture size and window mode stay dropdowns). It CANNOT HEAR a push
  (`SetValueWithoutNotify`, or a choices list rebuilt on a language change raises nothing), so the owner
  calls `Refresh` after every push. A pointer or submit on a segment bubbles to the `DropdownField`
  and would open its menu, so both (PointerDown and NavigationSubmit) are stopped at the group.
  (`UI/SegmentedDropdown.cs` hides a short `DropdownField`'s popup input and draws its choices as a
  `ToggleButtonGroup` (`.btngroup1`) in that slot; the binders whose `ChangeEvent` it reaches are
  `SettingsValues`, `LocalizedEnumDropdown` and the Controls panels.)
- **A language change RENAMES the segments; it does not rebuild them.** Clearing the group and adding
  fresh buttons leaves a `ToggleButtonGroup` with no selection, and one that may not be empty
  (`allowEmptySelection = false`) selects its FIRST button and reports it as a change, which `OnPicked`
  read as a press and wrote into the dropdown: every segmented setting jumped to its first member on a
  language switch (the menu background, first member None, default Bot, made it visible). A rebuild is
  still needed when the NUMBER of choices moves, fenced by `_rebuilding` for an event raised inside it
  and by the stale check in `OnPicked` for one the dispatcher queued until after. And the group MAY BE
  EMPTY, which removes the mechanism: with `allowEmptySelection = false` Unity selects button 0 whenever
  the group finds itself empty, on a phone as well, and each path to that state was one more fence to
  get right. With it true only a press selects a segment; a press on the lit segment now CLEARS it,
  which `OnPicked` answers by lighting the dropdown's index again.
- **`ValueChips`** gives the common answers (a frame cap is nearly always a handful of refresh rates;
  typing "144" on a phone is the slowest way) beside a field that still takes any number. It owns no
  value: a chip writes the field's `value`, and is lit only while the field holds exactly its number, so
  a hand-typed number lights none. A field gated off (a cap that means nothing under vsync) takes its
  chips with it: `Refresh` copies the field's enabled state instead of owning a second rule.
  (`UI/ValueChips.cs` does for an `IntegerField` what `SegmentedDropdown` does for a dropdown - one
  press per common number - and like it hears no silent push, so the owner calls `Refresh` after
  every push.)
- **`SliderMuteButton`: a mute is not a second setting.** No "muted" flag exists in `UserSettings`: a
  volume of 0 already IS silence and a stored bool is a second answer to one question (the one that
  reaches the mixer wins whatever the UI draws). The button writes the slider, the slider writes the
  setting, and "muted" is read back from the value (the discipline `CheckpointMath` keeps for which
  checkpoint a run reached). Only the level to come back to is remembered, for the session; unmuting
  from nothing falls back to the slider's high value; a player who left the game silent gets it back
  silent. The button INSERTS ITSELF between label and track, the one gap empty at every width (the
  caption column is a fixed share, `--size-slider-label-width`; a row sibling would land left of the
  caption and push every label out of line).
- **`ResolutionDropdown` is the one dropdown whose choices a `.uxml` cannot carry**: they are the modes
  the player's display reports, known only at runtime. It is not a `LocalizedEnumDropdown` and not
  localized ("1920 x 1080" is the same in every language); the label above it is. It leads with a
  NATIVE entry, the zero sentinel (`DisplayGraphicsSettings.NativeResolution`), so a fresh install or a
  game moved to another monitor wants the display's own size and a concrete one would pin it to the
  first machine. Duplicates are dropped (`Screen.resolutions` lists one entry per refresh rate; a 144 Hz
  monitor reports 1920x1080 several times); the refresh rate is not part of the setting
  (`Screen.SetResolution` without one keeps the current rate). The native row is the only translatable
  one and is passed in (the class sits below the localization contract); translating it is safe because
  `TryResolve` answers FALSE for anything that is not a formatted size.
- **`OrientationWarningLabel` says the cost of a choice where it is made**: a hint behind a `?` is not
  enough when the consequence lands whether or not anyone opened it. `NotSpecified` is an author
  asserting the level reads in both shapes, and one who picks it unwarned has content walking off the
  side of a phone. Only one value warns today and it is still a `switch`, so a later caveat adds an arm;
  the key derives from the value's name by the `EnumKeys` rule.
- **`TabStripArrows`**: `TabView` decides whether to show its two scroll arrows in `UpdateButtons`, called
  only on a `GeometryChangedEvent` of the header container or viewport, which early-outs unless the RECT
  SIZE moved. Both are stretched by the layout around them, so on a docked panel neither changes width
  again. What changes is the inside: headers are measured from captions that arrive from a localized
  binding off an Addressable table, in a font whose glyphs are not all in the atlas yet, so they are
  re-measured a frame or more after first layout while the container keeps its width, and Settings
  showed arrows on a strip that fits until anything else resized. The rule is TabView's own, restated:
  `UpdateButtons` is private, the arrows' `display` is written INLINE (beats every USS rule), and
  dispatching a synthetic `GeometryChangedEvent` was rejected (it bubbles to every ancestor with rects
  describing an element none asked about). The left arrow has a condition of its own (a strip that
  overflows but was never scrolled has nothing to its left; `TabView` scrolls by translating the header
  container, so x = 0 is the start). The reach is measured off each tab header's rect and the union of
  the children (`VisualElement.boundingBox` is internal), read from `layout`, never from anything
  transformed, since the scroll translate would change the answer per position.
- **`SettingsTab`'s ordinal IS the authored tab position**: a contract with `SettingsScreen.uxml`'s nine
  `<ui:Tab>` and `SettingsView`'s `TabActionNames` (whose array order is the tab order); reordering one
  silently opens the wrong page and lights the wrong header actions
  (`Services.Root.Tests`' `SettingsTabLayoutTests`). A tab is not a screen, so it is not a second
  `LaunchScreen`. Every launch-argument name is derived from the member (kebab-case, `GameEditor` to
  `game-editor`), never listed twice: a table beside an enum can disagree with it.
- `UI/AlignmentPresetGridWrapper.cs` is a 3x3 alignment picker built out of nine already-authored
  buttons found by a shared name prefix.
  `AlignmentPresetGridWrapper` is a near-twin of the editor's `AlignmentPresetsView`, not a reuse: that
  assembly is not referenceable from here and its four shape-centroid presets mean nothing outside level
  content; both take the nine points from `BH.Shared.alignment`, so they agree what 0,0 means. It emits
  the pick and owns no value, so one grid can drive a model field, a pair of numeric fields, or both.

## Elements and gestures

- **`HintRequestEvent` is a bubbling event, not a tree query for hint buttons.** The editor's tree is
  made of raw rows behind `ListView.makeItem`, `RawAddView` regenerating its fields per opening, every
  `UXML/Utils/*Item.uxml` row, the timeline drawers' pools, `ContextMenuView` renting Buttons and every
  search cell; a one-shot `Query` at `Initialize` sees none of them, and re-querying per rebind pushes
  hint wiring into every view's bind path (the "one menu versus five" drift) and re-registers handlers
  on recycled elements. A button registers on ITSELF in its constructor and works the instant it exists;
  the event bubbles to the panel root where one registration covers every screen and modal.
- **`HintTooltipButton` and `HintWindowButton` are two types**, not one with a `kind` attribute: which
  surface a `?` opens reads in the UXML tag and each carries its own icon class. The window variant is
  click only: a hover that dimmed and took over the screen is a trap, and opening a modal is a decision.
  **A hint button is never a CHILD of an interactive control**: `Button.Clickable` responds to pointer
  events on descendants, so a `?` inside a Toggle or the editor's `multi-select-status` button fires
  that control; always a sibling in the host's row. A child of `<ui:Foldout>` lands in its CONTENT, so a
  foldout's hint goes in a row that is the foldout's first child. The tooltip's delay is a const: the
  same button is on the shared Settings screen, which has no `EditorSettings` asset, and a tunable one
  belongs in `UserSettings`' `GameEditorSettings` as a deliberate decision.
- **`LongHoverGesture` is the hover twin of `LongPressGesture`, a separate type because the rules
  INVERT**: it arms on PointerEnter (not PointerDown); PointerLeave IS the cancel (there it deliberately
  is not); PointerDown CANCELS (the click path takes over, and both would open the tooltip and
  immediately reopen it); movement means nothing to a mouse wandering inside the button. Touch refuses
  to arm: UI Toolkit raises PointerEnter on a touch pointer-down, so a finger would open the tooltip
  on touch-down and the click would close and reopen it (the table `EditorInputRoles.ResolveHold` fills
  from the other side). It is not `IDisposable`: every callback sits on the element that owns it. The
  `DetachFromPanel` cancel covers a row recycled mid-hover.
- **`LongPressGesture`**: movement past a threshold cancels (a finger is never perfectly still, so zero
  tolerance would make the hold unreachable on touch, and no cancel would fire it mid-drag of a clip).
  **PointerLeave is deliberately NOT a cancel**: an ancestor taking pointer capture (a ScrollView on the
  first touch) makes UI Toolkit recompute enter/leave and the row under a perfectly still finger gets a
  PointerLeaveEvent. **Firing does not consume the press**: UI Toolkit raises the click regardless of
  how long the button was held, and in the hierarchy that is the point (the TreeView's own click
  SELECTS, this only turns the mode on; selecting here too would toggle straight back off). A surface
  that must not act twice swallows the click itself. A class-list marker (matched by no stylesheet) is
  applied by the gesture so `TooltipRouter` stays out of its way (the gesture always wins, and
  listing it anywhere else is a thing a new caller must remember). The press position handed to the
  callback is the DOWN position (a menu opens where it was asked, and the gesture is defined by not
  having moved). A second finger is multi-touch, never a hold: tracked by id and cancelled rather
  than re-armed (it re-armed and moved the anchor onto itself before), as the viewport does on its
  second pointer. ONE scheduled item per element, re-armed via `ExecuteLater`: a paused item stays
  registered with the panel's scheduler and these rows are rebound thousands of times a session.
- **`SecondaryPressGesture`** reports a right-button click; who OWNS the press is the editor's
  `EditorInputRoles` question, and the button number is a private constant, not a read of that table
  (the table lives above this assembly; a button number is a fact about the engine). It deliberately
  does NOT use `ContextClickEvent` (the `MouseEventBase` family), which is unreliable across runtime UI
  Toolkit panels: PointerDown/PointerUp fire reliably for every button, so button 1 is tracked as
  button 0 is for a click, and the drag threshold is in panel coordinates so it means one distance
  whatever the element is scrolled or scaled to.
- **`EnumMaskEditor` is one toggle per declared bit, built from the enum**: spelling masks in UXML would
  be forty-odd elements kept in step by hand across three screens. It is not a `[UxmlElement]` (generic,
  so UXML could never instantiate it) and a host fills a plain empty container. It never saves, resets
  a session or guards its own pushes; the Controls panels need all three and keep them
  (`BaseControlsPanelView.Write`), the other callers need none, and an element that had absorbed those
  rules would grow a flag per caller. `MaskBits` is its testable half (a Toggle on no panel dispatches
  no `ChangeEvent`): `Convert.ToInt64` throughout, since masks here are byte-, ushort- or int-backed
  and `Enum.ToObject` answers all three; the readout has one digit per DECLARED flag, never per bit of
  the underlying type, and aggregate members are skipped. `Utils/MaskBits.cs` is `Has`/`Add`/`Remove`
  over any flags enum whatever its underlying type (`Convert.ToInt64` + `Enum.ToObject`; the
  project's flags enums are byte-, ushort- and int-backed - `KeyBindingMask` is ushort, `SearchDomainMask` int), `IsSingleBit`, `Humanize`, and `Format` - the `10101`
  readout, ONE DIGIT PER DECLARED SINGLE BIT, or a byte-backed enum with five members prints three
  zeroes nothing can ever set. Since nothing that drives real controls is reachable from EditMode at
  all, `Tests/MaskBitsTests` is what the split leaves behind.
- **`ScreenAnchorPicker`** replaces two dropdowns of nine anchor names (the player translated a word
  into a corner of a phone and back) with the phone drawn and a tap on a ninth. It draws the layout AFTER
  handedness (`OnScreenLayout.Mirror`) and mirrors a tap back, so the stored value stays the
  right-handed anchor; Mirror is its own inverse, which makes the round trip exact. It owns no value
  (the shape of `AlignmentPresetGridWrapper`).
- **`StickCurvePreview` draws what a dead zone and a response curve do** instead of describing it: the
  flat start is the dead zone, the bend is the curve, the dim diagonal is "exactly what the stick
  reports". It samples the drivers' own math (`CursorResolver.ApplyDeadZone`, then
  `ControlInputMath.ApplyResponseCurve`) along one axis, never a restatement, so it cannot drift from
  the gamepad driver; a device with no curve passes 1, the identity.
- **`XYPad`** edits two numbers that are ONE point as one: a position, not two axes. It is a second face
  beside the fields it mirrors, never a replacement: the owner writes the point through those fields,
  so their binding stays the one writer and their exact numbers stay visible. Y is UP inside the pad
  (every coordinate it has been given so far; UI Toolkit's runs down) and the flip lives there once.
- **`TooltipShortcutRegistry`** resolves a control's " (Ctrl+D)" suffix AT SHOW TIME and never writes
  it into the text: a shortcut printed into a localization entry lies the moment it is rebound and
  needs the same sentence in two languages; a binder would need subscriptions on
  `KeybindingsService.Rebuild` and `ILocalizedText.LanguageChanged` against pooled elements. One
  dictionary lookup per hover is correct by construction. The key is the element's NAME, not the
  element: the timeline toolbar is authored five times in `EditorScreen.uxml` plus once for the beat
  window, so `timeline-reset` is six elements with one meaning. It lives in `Services.Shared` beside
  `ShortcutId` and `KeybindingsService`; `Services.Root` reads it and sits below every screen that
  writes it.

## App-wide modals (`ViewsUnmanaged/`)

- **`DangerousActionView`** is the generic "are you sure": `Open(payload, callback)`, confirm once,
  cancel does nothing, the caller decides WHAT is dangerous. It is not a replacement for refusing an
  action (an illegal run is stopped with a reason, `GeneratorsView`'s `CanRun`); it is for a run that is
  legal, wanted, and reaches further than the author looked. Any other close (Cancel, close button,
  backdrop, Back) is a NO and an awaiting caller is told (`TrySet`, as the confirm path has already
  answered). **Its `?` key lives in the markup**: a window hint is two entries (`_header`/`_body`)
  derived at runtime, and the audit that checks every hint has text reads the key off the UXML
  attribute; a key spelled in code is reported as a bare key.
- **`LevelDeleteView` is its own modal** because the two toggles make it return three facts (`AskAsync`,
  like `CopyLevelView`, since a caller holds the level across the answer), and it is the only delete
  window in the game (the editor's Dangerous Zone once declared a hand-rolled one inside
  `LevelSettingsScreen.uxml`, so the open level was deleted by a different question and the window could
  never be opened from another screen). Both toggles are CLEARED on every hide: statistics and backups
  sit outside the level folder to survive it, and a remembered answer would eventually take them unasked.
- **`LevelFiltersView` serves both browsers**, registered app-wide beside `LevelDeleteView` for the same
  two reasons (the menu cannot see `Services.GameEditor`; the editor's browser panel would draw over a
  window of its own). It edits the caller's filter IN PLACE and says so after every change: there is no
  Apply, the list behind the backdrop is the preview and Done reads how many levels it holds. Whichever
  browser opened it owns it until it closes (`IsOpenFor`).
- **`LevelPassphraseView` is built by hand** like `LoadingImageView` (both browsers live in different
  assemblies with different scopes; a shared modal registered twice is two registrations that can
  disagree). It is raised BEFORE the scope switch: the passphrase is cached first, so by the time the
  game or editor loads, the level opens without anything downstream knowing it was protected; asking
  afterwards would mean a prompt over a half-built screen or a load to unwind. The level card stays
  visible behind it: `metadata.json` is never encrypted, so blacking it out would hide what the screen
  already has.
- **`StorageConsentView`**: Android's Storage Access Framework has NO runtime permission (on Android
  11+ the system folder picker IS the consent and a grant exists only for the folder pointed at), so the
  game explains what is about to be asked, once, then opens the picker. It is not `DangerousActionView`
  (titled "Dangerous Action", confirms with a red button: wrong for a folder being shared; nothing is
  destroyed). "Asked once" is the CALLER's flag (`FileSystemService`), not this view's: remembering
  whether it was shown would be persistence in a UI class. `AskAsync` rather than `Open(callback)`,
  because every caller holds something across the answer (which picker, which filter).
- **`UpdateRequiredView`** is where every refusal of a newer file ends (`NewerGenerationException`): the
  level browser, Play, the editor, a copy, an archive import and a clipboard paste. The only useful
  thing to say about a file this build cannot read is where to get one that can, so Download opens the
  site page (`SiteLinks`), one address on every channel, Steam included. It is not `DangerousActionView`:
  every label is filled from C# (one window answers several callers with several sentences) and the
  startup question adds two buttons nobody else shows.

## Settings plumbing (`Utils/`)

- **`Utils/SettingsValues.cs` is the field-by-field UI to `GameData.Settings` binding** for
  `SettingsView`: one `<Category>_<Field>` pair (queried by matching `kebab-case` element name) per
  setting, each with a matching `_Changed` handler and a line in both `Push()` (data to UI) and `Pull()`
  (UI to data, unused by `SettingsView` itself but kept for completeness and other callers).
  **It is 100% boilerplate by design** - when `UserSettings` gains a new field, add the matching triad
  (field declaration + `Q<T>("kebab-case-name")` + `_Changed` handler + `Register()`/`Push()`/`Pull()`
  lines) rather than generalizing or reflecting over it; the flat repetition is what keeps each
  setting's UI wiring greppable and independently debuggable. Every other file that touches
  `UserSettings` fields (`SettingsView`, any future settings-adjacent view) matches this explicit style
  rather than introducing a second pattern for the same job.
- **`SettingsView` lives in `Services.Root`'s `Views/SettingsView.cs`**, not in `Services.Shared` - the
  shared full-screen Settings UI, one app-wide instance (registered in `RootScope` via
  `builder.RegisterView<T>(root, "...")` as `"settings-screen"`, beside `ErrorView` as
  `"error-screen"`, both in `Services.Root.Views`). It wraps `Utils/SettingsValues` for the field
  bindings, debounces any-field-changed via `AsyncRunner` (`BH.Shared.Async`) and persists through
  `FileLoaderService.DebounceSave` before calling `GameData.SettingsChanged()`. `Reset()` restores
  `GameData.Settings` defaults and re-pushes into the UI - a new setting must be covered by
  `UserSettings.Reset()` (SDK-side) too, or Reset silently leaves it unchanged.

- **`SettingsEnumOrders`** gives the order a dropdown OFFERS values for enums whose declaration order is
  not the reading order. `LocalizedEnumDropdown` falls back to `Enum.GetValues`, which sorts by NUMERIC
  value, and a member's number is what a settings FILE stores, so a new rung is appended
  (`TextureSizeLimit.Side512 = 5`, `Side8192 = 6`) and the size dropdown would read 512 after 4096.
  Supplying a list also changes how the value is read BACK: with the fallback an index equals the
  member's number by coincidence, which made `(TextureSizeLimit)field.index` correct; it stops being
  correct the instant an order is supplied, so every dropdown listed reads through
  `LocalizedEnumDropdown.Value` and writes through `SetValueWithoutNotify`, never by index. It is a
  class of its own so a test can assert each list covers its enum exactly once (the regression is the
  day someone appends `Side16384` and forgets the list); `SettingsValues` needs a live panel.
- **`SettingsValues` traps.** The language list is "System" plus the locales the project SHIPS, asked of
  the table (it was fourteen BCP-47 codes against two locale assets, so twelve were a language the
  player could pick and never see); what a LEVEL may carry is a different question and any code
  resolves. `_systemLanguageChoice` is resolved once and kept because it is also the SENTINEL (an empty
  stored language means follow the device, and the row is matched by this exact string);
  `RefreshLocalizedChoices` re-resolves it and rebuilds both lists, the one moment the two could
  disagree. A row is a caption and its code lives in `_languageCodes` at the same index (parsing a
  caption back breaks when a runtime names a culture differently); the language dropdown rebuilds its
  list rather than repainting it, since a `DropdownField`'s value IS one of its choices.
- **The four audio sliders show a number through a Label this class writes**, not `show-input-field`:
  that formats with a plain `ToString`, so 0.5 and 0.75 do not line up, which the number was added to
  fix. Two decimals, invariant, the form the launch options' speed slider reads in. Only dropdowns whose
  choices are WORDS are translated: MSAA samples and Json/Blob are identifiers the file format already
  names, and translating them would invent a second name. The wrapper rewrites `choices` and keeps the
  index, and readers work in INDEXES.
- **"It changes on loading" is fixed by two things that both have to stay.** Filling a control writes its
  value and a registered callback reads that as a choice, writing the widget's default over the model.
  `SettingsView` calls `Push()` BEFORE `Register()`, and every enum row goes through
  `LocalizedEnumDropdown` (push via `SetValueWithoutNotify`, read back by INDEX). Re-opening pushes with
  callbacks live, which is harmless rather than lucky: UI Toolkit skips the event when the value did not
  move, and where it did move the callback writes back what it just read.
- **`EnumMaskEditor` is the one control that is not a field**: `Register` and `Pull` have nothing to do
  for it, since it subscribes its own toggles when built and its write callback has written the model
  before anything else reads it back.
- **Orientation is written even on a platform that ignores it**: the control is DISABLED there, not
  hidden, so its handler cannot fire and the stored value stays what the same file means on a phone. It
  displays a value the MODEL DOES NOT HOLD (the window's measured shape), so it is a method of its own
  rather than part of `Push`.
- **`PushEnabled` re-evaluates every dead row WHOLE from the MODEL** on every change: a reset writes the
  whole model at once and half the controls are pushed with `SetValueWithoutNotify`, so a gate hanging off
  its parent's callback misses the paths that move several. A row that cannot do anything goes dead and
  indented (`.settings-child`): `Fixed Framerate` is never read unless the target says Fixed, the twelve
  post-processing effects are not consulted while it is off, a bot's debug draws describe a bot that is
  not steering; offering them is how a player concludes a setting is broken. Rows gated on something
  outside `UserSettings` (the framerate rows under vsync, the orientation/display rows on the wrong
  platform) live in `SettingsView` with their reasoning.
- **The audio readouts are pushed all three at once from the sliders**, not from the event that fired: a
  reset or a settings file loaded under the open screen moves every slider and raises no event; reading
  the slider rather than the model keeps it honest mid-drag. The five texture-limit fields are read when
  a level's resources LOAD, so they take effect on the next level or Reimport (each tooltip says so)
  rather than by reloading every open texture. `HistoryObjects` is written through unchanged, NEGATIVE
  included: its sign is a meaning ("let the device decide"), and clamping it to zero turns that into "no
  limit anywhere"; `HistoryBudgetPlanner` reads it once when an editor session opens.
  `PushWindowMode` pushes one row for the one thing that changes this model from OUTSIDE (F11,
  `FullscreenToggleService`): a full `Push()` would walk every control including a text field being typed
  in.
- **`UIFocusUtils` asks whether focus is somewhere ELSE**: "nothing is focused" is the ordinary state (a
  `VisualElement` is not focusable unless it asks, so clicking the viewport focuses nothing), and a guard
  written the other way round would deny the avatar its input for the whole session until the author
  clicked a focusable control. The marked-subtree exception lets a screen inside the editor navigate
  while the editor stays dead to navigation: the editor kills it because `RawView` and
  `FrameHierarchyView` handle all four arrows themselves (a ring move would move a selection twice per
  press), but its two full-screen settings screens are ordinary button-and-field screens and hold the
  only way out of the editor for a player on a pad. `nav-layer` is read because it already means
  navigation happens here. (`Utils/UIFocusUtils.cs` moved here from `Services.GameEditor` when the
  shortcut service did, since a service in this assembly cannot reach up into that one;
  `IsEditingText(root)` is what every polled shortcut handler guards on.)

## Other `Utils/` helpers

- **`Utils/UIUtils.cs`** - static math ported from Unity's own drag-field internals (int/float drag
  sensitivity curves, `NiceDelta` axis-locking for click-drag, decimal rounding/clamping helpers).
  Consumed by `Services.GameEditor`'s `FrameLabelField`/`SpeedLabelField` (custom `IValueField<T>`
  drag-to-scrub labels) and `DragScaledIntegerField`, and by this assembly's `UI/FieldInputNumbers`;
  kept here instead of in `GameEditor` because it is screen-agnostic. Pure math, so it is one of the
  non-Unity-touching pieces of `Services.Shared` worth covering by tests.
- **`Utils/ApplicationUtils.cs`** - `QuitAsync()`, with the `UniTask.DelayFrame(3)`-before-quit
  workaround for an Android swapchain-update bug, so `Services.Menu`'s `ExitGameView` and
  `Services.Game`'s `GamePauseView`/`GameResultView` "exit game" paths share one implementation instead
  of duplicating the delay.
- **`Utils/InputSystemExtensions.cs`** - `SubscribeStarted`/`SubscribeCanceled`/`SubscribePerformed`
  extension methods on `InputAction`, each returning an `IDisposable` that unhooks the handler
  (`Disposable.Create`). `KeybindingsService` hooks its `Cancel` action with `SubscribePerformed`; the
  `Started`/`Canceled` variants are for press/release edges instead of the "performed" event.
- **`Utils/ScopeExtensions.cs`** - `RegisterView`/`RegisterViewUnmanaged` VContainer extensions: query
  `root.Q(name)`, throw `ArgumentNullException` if the UXML element is missing, then register the view
  type with that element as a constructor parameter. This is the mechanism every `*Scope.cs` uses to
  wire a UI Toolkit view class to its root element; the managed vs. unmanaged distinction is
  `Docs/Architecture/COMPOSITION.md`. Throwing on a missing element name is intentional: it turns a
  silent null-ref later into an immediate, readable startup failure pointing at the wrong UXML name.
- **`Utils/PanelSwipeHandle.cs` / `PanelSwipeMath.cs` / `PanelSwipeState.cs`** - the collapsible side
  panel: a width rather than a bool, clicked or swiped by its handle. Moved here from
  `Services.GameEditor` when the sandbox screen needed the same panel; the design record is
  `Docs/Editor/PANELS.md`. `PanelSwipeMathTests` stayed in `Services.GameEditor.Tests`, because it pins
  the numbers of the editor's own `EditorSettings.asset`.
