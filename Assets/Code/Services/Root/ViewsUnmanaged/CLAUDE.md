# CLAUDE.md - Assets/Code/Services/Root/ViewsUnmanaged

Read `Assets/Code/Services/Root/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Hints (the `?` buttons)

A help affordance that reaches every screen, including the shared Settings screen. Three pieces,
split across two assemblies for one reason each:

- **`Services.Shared`'s `Elements/`** owns the two UXML controls, `HintTooltipButton` and
  `HintWindowButton` (`[UxmlElement]`, one `key` attribute holding the FULL localization key), the
  bubbling `HintRequestEvent` they raise, and `LongHoverGesture`. They live there rather than here
  because both this assembly and every screen's uxml must reach them, and `Services.Shared` is what
  everything already references - no new asmdef, no asmdef edit.
- **`Services/HintService.cs`** (registered in `RootScope`, app-wide) names the keys a hint is made
  of and resolves them through `LocalizationTextService` (`ILocalizedText`).
- **`Services/HintRouter.cs`** + **`ViewsUnmanaged/HintTooltipView.cs`/`HintWindowView.cs`**
  (registered once in `RootScope`, in the panel's `overlay-host`) show it.

**The window navigates, and the body is selectable.** `HintWindowView` listens for
`PointerUpLinkTagEvent`, and a `<link="...">` inside a body goes one of two places: another hint
(a key - it opens here, in the same window) or the public docs site (an `https://` address - it
opens in the browser). A site link points at a `DocsPublic/<lang>/docs/2_editor` page, and
`Services.Shared.Tests`' `HintSiteLinksTests` fails when that page is renamed or removed. **A hint
is the in-place core** - what this panel is and what to do here - and never a copy of an article:
what goes deeper is the page its `More:` line links to. The open is deferred by one frame on purpose: the click arrives while the text element is
still laid out around the link that produced it. Selection is on because a hint is reference text and
has to be copyable, and the selection colour is `HintStyle.uss`' `--unity-selection-color`
(`--color-btn-background-focused` at a third of its strength) - UI Toolkit's stock blue swallows the
text under it on the first click. It used to be written from C# through
`ITextSelection.selectionColor`, which is deprecated in favour of exactly that property; what stays
in code is `isSelectable`, which has no USS property of its own.

**Body text is written to `Assets/Addressables/TEXT-STYLE.md`**, which owns the five labelled
paragraph kinds, the eight colours and the measured list of rich-text tags that actually work.
`<font>` is not one of them.

**Two element types rather than one with a `kind` attribute**, because the two surfaces were asked
for as two things that never turn into each other. The split also makes which surface a `?` opens
readable in the UXML tag, and lets each type carry its own icon through its own USS class.

**The request BUBBLES; the service never queries the tree.** The editor is full of pooled and
per-opening-cloned subtrees (`RawFieldFactory` rows, `RawAddView`'s regenerated fields, every
`UXML/Utils/*Item.uxml` row, the timeline drawers' pools, `ContextMenuView`'s rented buttons, every
search cell). A one-shot `root.Query<...>()` at `Initialize` sees none of them, and re-querying per
rebind would push hint wiring into every view's bind path. A button registers one handler on ITSELF
in its own constructor, so it works the instant it exists; the event then reaches the panel root,
where ONE registration covers every screen and all 22+ modals, since they are all siblings there.

**`GetTableEntry`, never `GetLocalizedString`** - in `LocalizationTextService`, the project's
key-name-to-string path in C#, most other UI strings being bound in UXML by numeric entry id.
`LocalizedStringDatabase` substitutes its `NoTranslationFoundMessage` for a missing key and NEVER
returns null, so an `IsNullOrEmpty` check would ship "No translation found for '...'" as if it were
the hint. `result.Entry == null` is the only honest miss. `GetTableEntry` is synchronous and returns
a `TableEntryResult` rather than an `AsyncOperationHandle`, which is what keeps it compiling without
the `Unity.ResourceManager` reference this assembly deliberately lacks - the same constraint
`SettingsApplier.ApplyUnityLocale` documents. Missing keys warn once per key and show
`root_hint_missing` / `root_hint_missing-tooltip` ("Missing hint: {0}") rather than an empty surface.

**Nothing is cached.** A cache would need invalidating whenever `SettingsApplier` moves
`SelectedLocale`, and the language dropdown sits on the very screen a hint can be open over. The
visible consequence: change language with a hint window open and its text stays stale until it is
reopened.

**Registered once in `RootScope`, so the hint elements live in `Root.uxml` and every screen inherits
them** - which is what `StatsOverlayView` and the loading screen get from the same arrangement.
`UXML/Root/HintWindow.uxml` and `HintTooltip.uxml` are instanced in `Root.uxml`'s `overlay-host`
as `hint-window-container`/`hint-tooltip-container`. The containers are named `*-container`
on purpose: `<ui:Instance name="x">` names the TemplateContainer, and `Q("x")` would then hand each
view the container instead of the backdrop inside it, breaking every `evt.target == Root` dismissal
check. They sit above every screen and modal but BELOW `error-screen`.

**The tooltip's backdrop does not pick, and the window's does.** That is the whole difference between
a menu and a tooltip: a modal earns the right to swallow the press that closes it, a tooltip does
not - hovering a `?` on the way to a button must not cost that button its click. `HintRouter` watches
presses and pointer moves on the panel root instead, in TrickleDown, consuming nothing.

Placement is `Services.Shared`'s `AnchoredPopupLayoutMath` (moved out of `Services.GameEditor` when
this needed it, since Root sits below that assembly). It flips at a screen edge rather than sliding;
`HintTooltipView` then lifts a vertical flip by the anchor's own height, because the shared math
flips around a POINT and a tooltip is anchored to a RECT.

Keys follow `LocalizationKeyFormat` (`BH.Shared.Utils`): `<scope>_<domain>_<key>`, at least three
segments, single `_`, kebab-case inside one. A window derives `_header`/`_body` from its base key; a
tooltip is the key itself. `Services.Editor`'s `HintKeyValidator` (`Tools/Localization/Validate Hint
Keys`) checks every authored key and catches a key used as both kinds.

## Tooltips (the `tooltip` every control carries)

**UI Toolkit draws no tooltip in a player build, and that is why this exists.**
`UnityEngine.UIElements` carries the `tooltip` property, `TooltipEvent` and `GetTooltipRect`;
everything that PAINTS one - `TooltipManager`, the IMGUI `TooltipView` window - lives in
`UnityEditor` and never ships. What shows in Play mode is an editor window over the Game view: no USS
reaches it, and it knows nothing about this project's panel, which renders into its own texture. So
the property stays the DATA channel (`tooltip=` in markup with a `LocalizedString` binding on it, or
`LocalizedBinder.BindTooltip` from C#, both still locked by `LocalizationCoverageTests`) and the
drawing is ours.

- **`Services/TooltipRouter.cs`** - one registration on the panel root, HintRouter's trick. It
  **PICKS rather than reading `evt.target`**, because a disabled element receives no pointer events
  and disabled is when a tooltip is worth most: `undo`, `redo` and `save` spend most of a session
  greyed out, and "why can I not press this" is the question they raise.
- **Touch gets a LONG PRESS**, since a finger has no hover - the wall `LongHoverGesture` documents
  from the other side, where it simply refuses to arm. An element whose hold is already spoken for
  opts out by carrying `LongPressGesture.PressTakenUssClassName` (`tooltip-press-taken`), a plain
  class-list entry matched by no stylesheet, applied by the gesture itself rather than listed
  anywhere a new caller would have to remember. The gesture always wins; the tooltip gives way.
- **The shortcut is resolved AT SHOW TIME**, never written into the text.
  `Services.Shared`'s `TooltipShortcutRegistry` maps an element NAME to a `ShortcutId` and
  `Services.GameEditor`'s `EditorTooltipShortcuts` fills it; the router appends what
  `KeybindingsService.GetDisplay` currently answers. That is what makes a rebind and a language
  change need no subscription at all - the line is composed per hover - and it is why four entries
  lost the `(Ctrl+D)` they used to carry in two languages.
- **Keyed by NAME, not by instance**, because the timeline toolbar is authored five times over plus
  once for the beat window, so `timeline-reset` is six elements with one meaning, and list rows are
  pooled. `BaseTimelineView` takes no part in it.
- **`ViewsUnmanaged/AnchoredTextPopupView.cs` is the geometry both surfaces share** - open at the
  anchor and correct on the first geometry pass, flip at a screen edge rather than slide, treat the
  anchor as a snapshot, and lift a vertical flip by the anchor's own height. `HintTooltipView` and
  `TooltipView` are what is left once that is factored out: a key resolved through `HintService`, and
  a string handed in.

## ViewsUnmanaged/

- `ViewsUnmanaged/StatsOverlayView.cs` - the diagnostics readout (frame timings always, then
  per-frame buffer usage, level size and process memory each behind their own
  `UserSettings.Interface` switch) drawn over *every* screen. Registered **once, in `RootScope`**
  against `Root.uxml`'s `overlay-host` (`RegisterViewUnmanaged`, so it belongs to no navigation stack
  and a Back press can never reach it) - a diagnostics readout missing from the one screen being
  diagnosed is the worst place for it to be missing, and one panel means it cannot be. It is
  driven purely by `UserSettings.Interface` (`StatsActive` + the alignment pair) through
  `GameData.OnSettingsChanged`; `Core`'s `UIMath.AlignmentToUIAnchor` is what turns the level-space
  alignment into UI Toolkit's own Y-down space, and `Shared`'s `FrameTimeSampler` owns the rolling
  window. Three cadences on purpose: sample every tick, rebuild the text at 10 Hz, walk the level
  (`BH.SDK.Utils.LevelStatsUtils`) once a second - a per-frame text rebuild makes the overlay show up
  in the numbers it is measuring, and the level walk is O(objects).
- `ViewsUnmanaged/LoadingScreenView.cs` - registered once in `RootScope`, in the panel's
  `overlay-host`, and it is the reason the one-panel arrangement exists at all: it has to be up WHILE
  a screen is being swapped, so it can belong to neither screen. Not a managed `View` - nothing but
  the service shows or hides it, and a Back press must never reach it. It still reads
  `LoadingScreenService.IsActive` back on build rather than being pushed at, which is what covers the
  boot, before any screen exists.
