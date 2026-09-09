# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project overview

Bullet Hero is a rhythm / bullet-hell hybrid game, and is being built less as "just a game" and more as a universal engine for the genre — the goal is to combine more functionality than *Project Arrhythmya* and *Just Shapes & Beats* put together (though still short of *Geometry Dash 2.2*). All changes should keep that "engine, not one-off game" framing in mind: prefer generic, data-driven solutions over hardcoded one-level tricks.

- **Platforms**: PC (Windows, Linux, Mac) and mobile (Android, iOS) with full first-class support on all of them — this is the project's main differentiator from competitors. Consoles (Switch, PlayStation, Xbox) and VR (Oculus, Pico) are possible future targets.
- **Distribution**: intended for every storefront reachable — US/global (Steam, Google Play, App Store), Russian (RuStore, VK Play), and eventually Chinese (Steam China, Huawei AppGallery, Xiaomi GetApps, Tencent MyApp/WeChat, OPPO Software Store, VIVO App Store).
- **Open SDK**: the level/save data model is deliberately open-sourced at [bullet-hero-sdk](https://github.com/vertoker/bullet-hero-sdk) (vendored here as `Assets/Plugins/BulletHeroSDK`) for several reasons: guaranteed player-data longevity/readability, external integrations with other rhythm games (JSaB, PA, GD possibly), better security/bug-report turnaround, and third-party modding tools built on the save format.
- **Competitor interop**: *Afterbeat* (formerly *Project Arrhythmya*) is implemented, both directions — `.vgd`/`.vgm`/`.vgt`/`.vgp` in and out, covering levels, metadata, themes and prefabs. It lives in the SDK (`Assets/Plugins/BulletHeroSDK/Interop/AfterBeat`, read its own README for what crosses and what does not); the import is exposed as the `gen_level_afterbeat` level generator, the export as a folder write from the editor. *Just Shapes & Beats* is a goal, not code. *Geometry Dash* import is intentionally not supported yet — its level logic is different enough that it needs a more flexible engine first.
- **In-game level editor**: purpose-built to fix what the author considers *Project Arrhythmya*'s editor's biggest weakness (functional but rigid/uncomfortable) — built on UI Toolkit like a flexible web page, with a different object-handling structure. See "In-game level editor vs. Unity Editor" below.
- **Level portability**: a level is just a folder of files (images, music, etc.) that the game interprets — fully portable wherever direct file access works (zip it, send it to a friend, unzip, play).
- **Future**: a companion website in the style of *osu!*/*Geometry Dash* for level sharing and social features/multiplayer.
- **Community**: community-driven long term — there's a Discord where the author is active; the game needs a community to survive.

## Technical overview

Main philosophy: no legacy — only Unity-native APIs that are new *and* proven stable (vetted for roughly a year or more). Prefer the newest applicable API over an older one even if the older one is more familiar.

- **Engine**: Unity 6, tracking the latest stable release (not LTS).
- **Platforms**: multiple, with mobile (Android/iOS) treated as a first-class target alongside PC (Windows/Linux/Mac) — see Project overview.
- **Graphics pipeline**: URP. A custom SRP was considered but isn't technically justified — the game already runs great on URP, and URP's standard camera-effect templates (see below) would have to be reimplemented from scratch on a custom SRP.
- **Game architecture**: Unity ECS + Jobs + Burst, chosen for its deep integration with the rest of the engine's subsystems, which gives a unique speed/stability synergy over hand-rolled alternatives.
- **Rendering**: Unity Entities Graphics — the main technical reason this game should outperform competitors. Tested to support all major *Project Arrhythmya* rendering features while handling up to ~5k live objects on mobile and up to ~100k objects at 60 fps on PC. Level content draws through exactly **two** materials, an opaque and a transparent one, with per-shape baked geometry rather than textured quads — see "Shapes and the two render paths" below.
- **Effects**: Unity VFX Graph. High potential to meaningfully enrich level content if used correctly, but treated as optional — it will be dropped if it doesn't work out.
- **Text**: UniText (`media.lightside.unitext`), drawn through pooled `UniTextWorld` GameObjects that `GamePlayer`'s `TextsProvider` hands out per live text slot and `TextComposeJob` fills each frame. **TextMeshPro is gone** — no component, no asset, `Assets/TextMesh Pro` deleted; `com.unity.ugui` survives only as a transitive dependency of UniText/Localization, so the `TMPro` namespace still compiles and that is not a usage. What has *not* moved is the batching: a text is still its own GameObject rather than an entity, so it draws outside the two materials level content goes through — the remaining migration is ECS-based rendering, once UniText's author ships it.
- **Anti-aliasing**: **MSAA**, and the reason is the shape rework rather than taste — level content
  is per-shape baked geometry, so every edge that aliases is a real geometric edge, which is the one
  case multisampling resolves exactly, at full sharpness, on every platform this ships to (it would
  have bought nothing back when a shape was alpha painted into a quad). **FXAA** is the alternative
  offered, for one reason: its cost is a single full-screen pass no matter how much the level
  overdraws, while MSAA's blending resolves per sample and therefore grows with transparent
  overdraw — the trade a weak phone running the 1000-shape menu background actually faces (that
  background is no longer the default, but it is still one dropdown away — see "The menu background"
  below). **TAA/STP are
  deliberately not offered at all**: ghosting behind fast-moving bullets is a readability problem in
  this genre, and the jitter fights the Glitch effects. HDR ships **off** everywhere (nothing drawn
  needs values above 1, and it doubles the bandwidth MSAA multiplies). Depth priming stays off
  unconditionally — measured as a loss on this content — so URP's "no priming under MSAA" rule
  costs nothing here. Authored as `UserSettings.Graphics.AntiAliasing` (SDK) and applied by
  `Services.Root`'s `AntiAliasingApplier`.
- **Camera effects**: standard URP post-processing templates (also a reason to stay on URP rather than a custom SRP, which wouldn't have these).
- **Collision**: fully custom (`vertoker.CollisionDetection2D`), because a purpose-built system can skip work generic engines can't and stays fast and precise for this game's specific needs.
- **UI**: UI Toolkit — performs better than the alternatives for complex screens like the level editor. **The UI is not a screen-space overlay panel: it renders into its own render texture, which a renderer feature composites over the finished frame.** UI Toolkit's rendering is broken in the presence of URP post-processing, Bloom most sharply, and *neither* way of drawing an overlay panel survives it: drawn by URP (`DrawScreenSpaceUIPass`) its stencil-based clipping silently fails, so a `ScrollView` or an open dropdown is laid out and clickable but invisible or unclipped (only once the camera needs an intermediate texture — i.e. only with post-processing on, which is why the menu was fine and Game/Editor were not); drawn by the engine instead, clipping works but Bloom scales the whole UI into a corner by exactly its `Downscale` factor. Owning the target removes the question: the stencil lives in our own texture and no pipeline state decides where the UI lands. `Services.Root`'s `OverlayUIPanelService` owns the texture and the panel wiring (including the screen-to-panel input mapping an offscreen panel needs), `Shared`'s `OverlayUICompositeFeature` + `OverlayUIComposite.shader` composite it; those two headers record every alternative that was measured and rejected. Costs: one full-screen RGBA + depth-stencil target and one composite pass per frame.

  **The composite pass owns its viewport and paints the letterbox bars.** It runs at `AfterRendering`, which URP records after `FinalBlitPass` — so it inherits that blit's viewport, `camera.pixelRect`, and on a letterboxed screen (`GameCameraService` writes `camera.rect` every frame for `ScreenLimit`) render graph merged the two and squeezed the UI into the game frame while the panel's layout and hit-testing stayed full-screen. **Camera bounds letterbox the LEVEL, never the UI** — the HUD, Settings and the loading screen all span the whole screen, which is also the only shape that works while a modal covers a still-running game. The bars are painted by the same pass because nothing else clears them: URP imports the backbuffer with `clearOnFirstUse` off, so the region outside the frame is never resolved on a tile-based mobile GPU and flickers with old frames. `Shared`'s `LetterboxRects` is the decomposition.

### Reaching the file system on Android

A file picker on Android 10+ answers with a `content://` document uri, **not a path**, so `System.IO`
cannot open what the player chose. That is why `FileSystemService` was a no-op on mobile for so long,
and with it the whole editor's ability to take a file in or hand one out.

- **`MANAGE_EXTERNAL_STORAGE` is not the answer and never will be here.** It would hand back real
  paths and every existing line would work, but Google Play allows it only to file managers, backups,
  antivirus and document-management apps, and `Spec_ANDROID_GOOGLEPLAY` exists. It stays available as
  a possible later addition for the FREE and RUSTORE specs; it is not the foundation.
- **`SafContentStore` is the THIRD `IContentStore`**, after the SDK's directory and memory ones — which
  is exactly what that interface's own header promised would be possible. Everything above it
  (`LevelPackageBuilder`, `LevelPackageWriter`, `LevelPackageReader`, `TarGzService`) reaches Android
  with no Android in it, and **the SDK gains nothing at all**: it stays `noEngineReferences` and stays
  shippable as a server DLL. The store lives in `Specifics.Shared`, written against `ISafNative`, so
  all of it is covered by EditMode tests against a fake with no device attached.
- **`Services.Shared`'s `Storage/` is the seam.** `PickedLocation` answers "is this string a path or a
  uri" (a REAL scheme test — `C:\Levels` carries a colon exactly where a scheme's would be), and
  `PickedLocationStores` is **the only thing allowed to open a picked location**. That exclusivity is
  what lets `FileSystemService` keep returning a bare `string`: the string can lie about being a path,
  and one funnel is the guard.
- **`FileSystemService` answers FOUR capabilities, not one bool** — `CanPickFile`/`CanPickFolder`/
  `CanSaveFile`, `CanRevealFolder` and `CanUseRawPaths`. Android has the pickers and neither of the
  other two, and a button greyed on the wrong one either hides a feature that works or offers one that
  silently fails. **`CanUseRawPaths` is what gates a FEATURE rather than a button**: Afterbeat folder
  interop is `Directory.EnumerateFiles`/`File.ReadAllText` throughout and is honestly unavailable there
  until it is rewritten against `IContentStore`.
- **The pickers are `UniTask` now**, on every platform: SAF answers through an Activity result, frames
  later. The desktop path completes inside the returned task, so no desktop gesture changed.
- **Bytes cross JNI once per FILE, through a staged temporary file.** That is also what hands
  `LevelPackageReader` the SEEKABLE stream it requires and a content provider cannot give, and it makes
  `OpenWriteAsync`'s "complete once the stream is disposed" contract literally true — the commit IS the
  dispose. The store's methods run on a THREAD-POOL thread (`LevelPackageService` drives the pipeline
  through `UniTask.RunOnThreadPool`), so `SafNative` attaches the calling thread to the JVM and never
  detaches; the pickers are the opposite and must be awaited on the main thread.
- **No storage permission is declared anywhere, and none is needed.** SAF has no runtime permission on
  Android 11+: the system picker IS the consent, and `takePersistableUriPermission` is what makes it
  survive a restart. The grants are the system's own state (`getPersistedUriPermissions`), so nothing
  about them is stored in `UserSettings` and no model generation moved.
- **What replaces a permission dialog is TWO screens, and they are two because giving and taking
  back are different acts.** `Services.Shared`'s `StorageConsentView` explains the ask ONCE per
  install, before the first system picker (`FileSystemService.ConsentedAsync`, flagged in
  `PlayerPrefs` — a bool about the system's own grants has no business in `settings.json`), and the
  flag is written only on ACCEPT, so backing out asks again rather than locking the player out.
  `Services.Root`'s `StorageAccessView` — Settings > Other, beside the cache sweeps — lists the
  grants the system still holds and gives one back. It is **absent** rather than empty on desktop,
  it caches nothing (a folder can be deleted or revoked from Android's own settings without the
  game hearing), and revoking goes through `DangerousActionView` while consenting does not: taking
  access back loses something the picker has to grant again.
- The Java side is three plain `.java` files in `Assets/Plugins/Android/`, compiled by Gradle with no
  `.aar` to build. `Assets/Code/Specifics/CLAUDE.md` is the record.

### Safe area

Mobile is a first-class target, so no screen may lay itself out against the physical screen edge.
`Services.Root`'s `SafeAreaService` insets **every** screen from `Screen.safeArea`, walked down from
the panel root - a new screen is inside the cutouts without doing anything, which is the point of
driving it from the root rather than asking each screen to opt in. The numbers come from
`Services.Shared`'s `SafeAreaInsets`, resolved in FRACTIONS of the screen and multiplied by the
root's own layout size, so the panel's `ScaleWithScreenSize` mode is never reimplemented, and the Y
axis is flipped exactly once (`Screen` is bottom-up, every UI Toolkit inset is top-down).

**Every inset is a margin, never a padding**, and that is a correctness requirement rather than a
style: Unity's own docs give an absolutely positioned element a computed width of
`parent-width - left-offset - right-offset` - the parent's WIDTH, not its content box. Yoga lays an
absolute child out against the border box and never subtracts the parent's padding, and every direct
child of a screen root here is `position: absolute`, so a padding on the root is a silent no-op on
all of them. A margin is honoured on both kinds of child and on both edges.

**Every edge also has a floor** - `SafeAreaInsets.MinInset`, **12 panel points**, the same rung as
`--radius-panel`. It is a MAXIMUM against the cutout, never a sum: an edge a notch already cleared
keeps exactly the inset the device asked for, and every edge reporting nothing - which on a desktop
monitor is all four of them - still gets 12. That single number is what makes one system serve PC and
phone at once, and it is the only reason the service is worth ticking on PC at all, where
`Screen.safeArea` is the whole screen and the walk would otherwise write four zeros forever. It is in
PANEL POINTS, like every number in a stylesheet here, so it scales with the panel exactly as the UI it
holds off the edge does; it is capped at a quarter of the panel per axis, so two opposite edges can
never eat a small panel whole.

The walk makes one three-way decision per element, and two USS classes are what steer it:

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
against the parent, so the margin moves it without shrinking it and it overhangs by the inset - use
`inset: 0`, let it grow, or mark it `safe-area-bleed` and let its children take the inset.

**`safe-area-bleed` on a panel with SEVERAL children insets each of them separately**, and on a
panel laid out as a row that is a defect rather than a nuance: the two editor settings screens
(`EditorSettingsScreen.uxml`, `LevelSettingsScreen.uxml`) carried it on their `bg1` root, so the
navigation column and the view host each took the inset on all four edges - a DOUBLED gutter down
the middle where they meet, and a view stopping short of the panel it lives in on the other three.
The class says "I am a background, pass through me"; a screen PANEL is not a background and takes
one margin as a block. Reach for `bleed` when exactly one child under it is the thing to inset.

The service re-applies every frame (`ApplyEveryFrame`, a `const` to flip): the walk descends through
bleed elements only and stops at the first element it insets, so it visits dozens of elements rather
than the whole tree, and nothing depends on catching a layout or rotation event at the right moment.
`LogFirstApply` prints one line per screen with the screen size, the reported safe area, the panel
size and the resulting insets - "nothing moved" has several causes that look identical on screen
(a plain Game view rather than the Device Simulator being the most common), and the line says which.

**Nothing outside the UI reads this yet.** The gameplay camera still frames the level against the
whole screen, so a notch can cover level content on a phone; that is a separate decision about
fairness, not an oversight of this system - `SafeAreaService.NormalizedSafeArea`/`Changed` is the
hook when it gets made.

### Screen orientation

The player can turn the phone over and keep playing, and every screen except the editor lays itself
out for whichever shape it ends up in. `docs/issues/ORIENTATION_HISTORY.md` is the design record.

**ACTUATION AND MEASUREMENT ARE TWO QUESTIONS, and keeping them apart is the whole design.** On a
phone the game TELLS the device which axis to hold; on a desktop nothing rotates, so it MEASURES the
window it was given. A monitor therefore behaves like a phone whose orientation is changed from
outside - the game only reports it. `Core`'s `OrientationMath` owns both answers as pure functions
(`PlatformKind` an argument, no `Application` inside, the contract `InputPlatformRules` keeps);
`Services.Root`'s `OrientationService` is the only thing that writes either.

- **The player's setting is `UserSettings.Interface.ScreenOrientation`** (SDK
  `ScreenOrientationLock`: `Unlock`/`Horizontal`/`Vertical`), default **`Unlock`** - a phone the
  player turns over follows, which is what the setting is for. It was `Horizontal` while no screen
  had a portrait layout; screens lay themselves out from `.portrait` now. **Honoured on
  phones only** - on desktop the settings row is DISABLED and shows the window's measured shape
  instead, without touching the stored value, so a choice made on a phone survives the same file
  being opened on a PC.
- **A level carries its own** `LevelSettings.Orientation` (SDK `LevelOrientation`:
  `NotSpecified`/`Horizontal`/`Vertical`), default **`Horizontal`**, and it **outranks the player's
  setting for as long as that level is running**. `NotSpecified` defers to the player, and it is a
  CLAIM about the level rather than a default - the editor says so in an amber caption under the
  field, because the game reframes nothing to make it true.
- **Two separate enums on purpose**: `Unlock` is a choice and a real answer, `NotSpecified` is the
  absence of one and can never be an answer. `OrientationMath.FromLevel` is the single conversion,
  the same discipline `InputPlatformRules.SetMode` keeps between `ControlMode` and the device modes.
- **THE TWO DEFAULTS COMPOSE INTO THE SHIPPED RULE, and neither says it alone**: the player is
  `Unlock` and a level is `Horizontal`, so the game rotates freely everywhere EXCEPT a running level
  that declared an axis - which every level does by default - and except the editor, which answers
  to neither. `OrientationMathTests
  .ResolveLock_WithTheShippedDefaults_FreesEverythingButTheLevelAndTheEditor` is where that sentence
  is pinned, because it spans two assemblies and no single file states it.
- **A level's `Horizontal` default is not the zero value, and that is still load-bearing**: a level
  written before the field reads back as the behaviour it already had, so neither domain's
  generation moved and no migrator exists. The player's default IS the zero value now, which costs
  nothing for the same reason - an absent key is never written, so the constructor's value survives.
- **What this did NOT change is the camera.** A level that declares an axis keeps it, so nothing
  reframes; the portrait cost recorded in `docs/issues/ORIENTATION_HISTORY.md` (a 31-42% bar on a
  horizontal level held in portrait) is only reachable by authoring `NotSpecified`, which stays an
  explicit act.
- **The editor scope is locked horizontal**, preview player included. Which context is live is STATE
  pushed by each screen's `RootChildService` (`Shell`/`Level`/`Editor`), exactly as `ShortcutContext`
  is - but sourced from a `protected virtual` property on `RootChildLifetimeScope` rather than a
  `[SerializeField]`, since there is one correct value per scope class and an unset enum is 0.
- **`Horizontal` locks an AXIS, never a side.** `Screen.orientation = LandscapeLeft` would pin a
  handedness and leave a player holding the phone the other way upside down; the four
  `Screen.autorotateTo*` flags plus `AutoRotation` are the only way to say an axis. Enable before
  disable - the permitted set may never be momentarily empty. `Unlock` is a WRITE, not a skip.
- **Layout is driven by `.portrait` / `.landscape` on the panel root** - exactly one present, written
  off the MEASURED aspect with a hysteresis band around 1:1, so a narrow desktop window gets the
  portrait layout with nothing actuated. Both classes exist because **USS has no `:not()`**. It goes
  on `_panel.Root` because that is the only ancestor `screen-host` and `overlay-host` share, and
  Settings, the loading screen and the error window all live in the latter. A screen opts in by
  writing `.portrait .thing` in its own `<ScreenName>Style.uss`; there is no registration. The
  contract is restated beside `:root` in `Style.uss`.
- **Nothing in the camera changed.** A level that must be horizontal now says so - and by default
  every level already does - so its `ScreenLimit` never meets a portrait screen on a phone. A level
  that wants vertical authors a vertical `ScreenAspect`, which has always been legal data. On a
  desktop a vertical level simply plays inside pillarbox bars, which is correct rather than a defect.
- **`OnScreenLayout` measures the SHORT axis**, not the height, or the touch controls balloon by the
  aspect ratio once the phone is turned. Above 1:1 the factor is exactly 1, so every landscape shape
  is unchanged to the bit - pinned with hard-coded rects.
- **The Device Simulator is honoured, through one word.** `ControlService` resolves the platform
  from `UnityEngine.Device.Application.isMobilePlatform`, not `UnityEngine.Application`'s - the
  simulator shims the `Device.*` wrappers and only those, and outside the editor the wrapper
  forwards to the real property for nothing. It is resolved ONCE, so every per-platform answer
  downstream follows the simulated device: which control devices are permitted, whether the
  orientation row is a control or a readout, whether the display settings are live. The autorotate
  flags themselves still only mean something on a real phone.
- **Display settings** (`UserSettings.Graphics.Display`: window mode, window resolution, render
  scale) are the desktop mirror image - disabled on phones, which have one window and it is the
  screen. `DisplayApplier` is the ONLY writer of the URP asset's render scale; the device's authored
  scale and the player's own COMPOSE by multiplication, so the default of 1.0 changes nothing.

### Corners

The other half of the same decision as the safe area: once every screen is inset from the physical
edge, a panel that still meets its neighbour at a hard 90 degrees is the thing that reads as
unfinished. Nothing in the UI is square by intent any more.

- **Radii are a scale, not a number per rule.** `Style.uss`' `:root` names five rungs -
  `--radius-window` (16px, a modal card), `--radius-panel` (12px, a docked screen panel),
  `--radius-control` (8px, buttons, foldouts, dropdown popups), `--radius-field` (6px, text fields,
  dropdowns, checkmarks) and `--radius-small` (4px, timeline clips, list rows, swatches, chips). A
  rule picks the rung its ROLE sits on; a literal `border-radius` in a stylesheet is a bug unless
  the element is genuinely off the scale.
- **The ground classes carry it.** `.bg1` is always a screen panel or a modal window (never a
  decoration laid over something), `.bg2`/`.bg3` are the plates inside one, so a new panel is
  rounded by taking the ground it already needed. `.background` - the class all 22 modals already
  carried and nothing styled - is what lifts a window from the panel rung to the window rung.
- **UI Toolkit does not clip a child to its parent's radius.** A rounded container whose child
  paints into a corner needs `overflow: hidden` too, which is why `.bg1` carries both. The plates do
  NOT: the element that *directly wraps* Painter2D-drawn content (an audio waveform, a shape or
  theme preview, a curve/gradient canvas) must not open a clipping context around it - that emptied
  every shape preview once already, recorded on `SearchStyle.uss`' `.search-cell--grid`. A clip
  further up the tree is fine; all of them already draw inside a ScrollView, which clips.
- **Rounded panels need a gap.** Two rounded corners that touch leave a lens-shaped notch that reads
  as a rendering defect. `EditorStyle.uss` gives the editor's docked panels a 4px margin for exactly
  that reason - the number is that screen's, so it lives there and not in `Style.uss`.

### Keybindings

Every keyboard shortcut is a **setting**, resolved from `UserSettings.Keybindings` on top of a
code-owned catalog, and dispatched by one service — `Services.Shared`'s `KeybindingsService`. Nothing
else subscribes to input. The service is app-wide (registered in `RootScope`, like the one panel it
guards focus against); **which screen is live is state, not a constructor argument** — each screen's
`RootChildService` pushes its `ShortcutContext` on load and puts it back to `Global` on unload, and
`Global` is deliberately what is live between two screens.

- **The store is sparse.** `KeybindingsSettings.Overrides` (SDK) is a `Dictionary<string,string>` of
  shortcut id to binding string, holding **only what the player moved**. An id that is absent takes
  the catalog's default, so improving a default reaches everyone who never rebound it, and "reset" is
  a removal rather than a write. An id present with an EMPTY value is the player having unbound it —
  a different state from absent, and it must beat the default rather than fall back to it.
- **The value is a string, and its grammar lives in exactly one place** — the SDK's `ShortcutSyntax`:
  `(modifier "+")* key`, alternates separated by `|`, modifiers in the fixed order `ctrl`, `shift`,
  `alt`, everything lowercase. Canonical form is enforced (`RuleShortcutBindings`) because equality
  downstream *is* string equality: `"Shift+Ctrl+P"` and `"ctrl+shift+p"` must not be able to coexist.
- **The SDK owns the shape, the engine owns the keys.** There is deliberately no `KeyToken` enum:
  `KeyBindingMask`'s own header rejects a hand-maintained key table as "a second source of truth
  against the engine's own", and it is right — `Services.Shared`'s `ShortcutKeyNames` and
  `ShortcutKeyCodes` are both GENERATED from `UnityEngine.InputSystem.Key` and `UnityEngine.KeyCode`
  at static init. A key name nothing recognizes degrades to the shipped default with one warning;
  every failure degrades toward the default, never toward unbound, so no file can disarm the editor.
- **Shortcuts are POLLED, not `InputAction`s**, and that is what made rebinding possible at all:
  `ApplyBindingOverride` can change a binding's path but cannot turn a single binding into a
  `OneModifier`/`TwoModifiers` composite. `Assets/Settings/InputSystem_Actions.inputactions` is now
  down to what `InputSystemUIInputModule` and the avatar genuinely need — `Move`, `Interact`,
  `Navigate`, `Submit`, `Cancel`, `Point`, `Click`, `RightClick`, `MiddleClick`, `ScrollWheel`.
- **`Press` matches modifiers exactly; `Hold` matches them as a subset.** Exactness is what removes
  any longest-match tie-break (Ctrl+Shift+P cannot also fire Ctrl+P's action, and a bare T does not
  fire under Ctrl); a held modifier refines a gesture already happening, so Ctrl+wheel keeps panning
  whether or not Shift is down. Two `Hold` shortcuts may therefore share a key — multi-select and the
  timeline's pan modifier both ship on Ctrl on purpose, and `ShortcutConflictFinder` does not report
  it. It reports, per context, and it never repairs: which of two shortcuts should move is the
  author's call, the same reasoning `GraphIssue` records for levels.
- **`Cancel` and `Interact` stay `InputAction`s** and stay out of the catalog. `Cancel` is bound to
  the `*/{Cancel}` *usage*, so Unity resolves it per device (Esc, a pad's East button, an XR menu
  button) — reimplementing that over `Keyboard.current` would be strictly worse, and "rebind Back" is
  not a request anyone makes. `Interact` is gameplay input and belongs to `ControlService`'s device
  tree. `SubscribeCancel` carries a focus guard: Escape gives a focused text field up first and
  closes on the second press.
- **Labels are resolved, never stored.** `EditorCommand.ShortcutId` and `ContextMenuItem` go through
  `EditorCommandRegistry.GetShortcutDisplay`, so a rebind reaches the command palette and every
  context menu at once. The literals that used to sit there advertised `Ctrl+Z`/`Ctrl+Y` against
  bindings that did not exist at all.
- **Player-facing surface**: the Settings screen's Keybindings tab (`Services.Root`'s
  `KeybindingsView`), whose rows are built from the catalog rather than laid out in `.uxml`. Capture
  runs inside the service, since it is the only thing that can stop every other shortcut from firing
  at the key being captured.
- `UserSettings`' model generation did **not** bump for the new group — the same additive call
  `InterfaceSettings` and `AntiAliasingGraphicsSettings` made.

### Control devices

How the avatar is steered, and the one subsystem a bot substitutes into. `Services.Shared`'s
`Controls/` is the whole of it; `Docs/Bots/README.md` §3 is the substitution point.

- **Four devices, three modes, and the matrix is deliberately uniform** — `ControlDevice`
  (`KeyboardMouse`, `Touchscreen`, `Gamepad`, `DeviceGyro`) x `ControlMode` (`Absolute`, `Relative`,
  `Direction`), every combination genuinely implemented, which is what lets ONE driver interface
  cover them instead of twelve special cases. **A gamepad is one device, not three**: the Input
  System exposes neither a pad's touchpad position nor its gyro on any layout it ships, so the
  earlier split into sticks/touchpad/motion is gone and the phone's own sensor stays its own device.
- **Every active driver is sampled every frame; exactly one steers.** Sampling all of them is what
  makes "switch on the first press" work with no menu; steering with one is what stops two modes from
  fighting over one avatar. `ControlDeviceResolver` picks: **priority** decides the first frame and
  every tie, **recency** decides every hot switch after that, measured on real input rather than on a
  device merely being present.
- **Three gates, and conflating them is the mistake to avoid.** *Active* is the player's own
  checkbox (`UserSettings.Controls`); *Permitted* is static per platform and lives in `Core`'s
  `InputPlatformRules` — the only place a per-platform input decision is written down, every member
  taking the platform as an argument so the tables are testable with no device attached; *Present* is
  the hardware right now, asked every frame in each driver's `IsPresent`, since a pad is unplugged
  mid-level. There is no fourth, per-screen gate: these settings describe how the AVATAR is steered,
  and the menu and the editor drive themselves through their own input entirely.
- **The whole thing resolves to one `AvatarInput`**, which has two shapes and not three: a cursor to
  chase (every `Absolute` and `Relative` mode) or a bare direction (every `Direction` mode). The
  avatar never learns which device is driving it. **A cursor is a real inframe object in world
  space** (`Services.Root`'s `InframeCursorService`), not a UI overlay — so it letterboxes with the
  level, scales with the camera, and cannot drift away from the thing it is steering.
- **A press that lands on the UI belongs to the UI**, and nothing in the input stack says so on its
  own — a driver reads the pointer one layer below UI Toolkit. `ControlPointerGuard` answers it as
  an ALLOW-LIST ("is the pointer on the surface the game is played through", marked once per screen
  in UXML), never as a deny-list over what looks interactive.
- Player-facing surface: Settings → Controls, which is **seven panels** rather than one view
  (`Services.Root`'s `Views/Controls/`), plus the on-screen touch controls, which own no input at all
  and draw exactly what the touch driver reads (`Services.Shared`'s `OnScreenLayout`, one
  computation used twice).

### Interface sound

What the game says out loud when a player presses something. `docs/issues/UI_SOUND_HISTORY.md` is
the design record; the shape in short:

- **One service owns every sound that is not a level's own audio** — `Services.Shared`'s
  `AppAudioService`, which is the editor's audio-preview pool (`EditorAudioService`, deleted)
  promoted to `RootScope`. A pool owned by a screen dies with it, so the sound of LEAVING a screen
  was impossible before. Its three preview consumers kept the exact contract they had: `Play` hands
  back the live `AudioSource` and they drive Pause/Resume/Stop through it.
- **One registration on the panel root serves the whole game** (`Services.Root`'s `UiSoundRouter`,
  the trick `HintRouter` already banks on), and **what a control sounds like is its USS class** —
  the same call the `--radius-*` scale makes. A button cloned into a pooled row at frame 40000
  sounds without anyone having wired it, and **an unrecognized element is silent**, so the sound
  means "you hit something pressable" rather than "you pressed". The alternative was a subscription
  in each of 190-plus view files.
- **The clips are the game's own audio presets** (the two Kenney sets, `AudioResourceId` 1-121,
  CC0, already licensed in `Assets/Settings/Licensing`), so the whole feature costs **zero extra
  bytes in a build**. `UiSoundCatalog` is the one role-to-clip map, and an entry is a clip AND a
  **gain** (`UiSoundEntry`, 0 to 1, multiplying into the channel rather than replacing it): the
  library was recorded for nobody in particular, so two clips that both suit their roles can sit a
  long way apart in loudness, and balancing that by editing the .ogg would fork the asset from the
  set it came from. It is also what lets two roles share a clip and still differ - Close and Confirm
  are the same glass, and confirming is the louder of the two. **One clip per role, no variation and
  no pitch jitter**: the sound accompanies a press the player already made and must not become
  something they listen TO.
- **A ROLE MAY SHIP SILENT, AND HOVER DOES.** A pointer crossing a button is the most frequent event
  the interface can react to, and reacting to it is what became tiring first. It is said with
  `AudioResourceId.Null` in the catalog - not a missing entry, which reads as an oversight, and not
  a deleted role, which would take the router's hover handling with it.
- **THE EDITOR SOUNDS ITS OUTCOMES AND NEVER ITS ACTIONS** — it saved, it refused, it stepped back,
  it removed something, it changed mode. No click, no hover, no open, no close: a player meets a
  menu button a few times a session, an author meets the editor for hours, and the same rate of
  feedback is fatigue. Viewport clicks, gizmo and timeline drags, scrubbing, hierarchy rows, field
  edits, the transport and beat tapping are all silent by design. `Services.GameEditor`'s
  `EditorSoundService` is the only thing that sounds there.
- **`UiSoundPolicy` is where that rule lives, and it is asked inside `PlayUi`** rather than in the
  router — the router is not the only caller (the shared modals, `BusyGateService` and the editor's
  delete all reach the service directly, from both scales), so a gate in the router would be a rule
  with three holes in it.
- **Which scale is live is STATE pushed by `RootChildService`**, the third thing pushed that way
  after `ShortcutContext` and `OrientationContext`, sourced from a `protected virtual` on
  `RootChildLifetimeScope`. Two members rather than that enum's three: a running level's HUD is the
  shell's interface drawn over a level and answers exactly as the menu does.
- **Refusals come from `UserLogger`, at `Warn` and above.** There is no single "something was
  refused" observable in this project, but every refusal already goes through `WarnKey`/`ErrorKey` -
  and until now only two views inside the editor screen subscribed, so a warning raised anywhere
  else was invisible AND inaudible. **`BusyGateService.TryEnter` sounds its refusal too**: "dropped
  silently" was right about not starting a second write and wrong about saying nothing, since no
  save and no answer is indistinguishable from a button that does not work.
- **Two faders, and they differ in what they SOUND rather than in how loud they are** -
  `UserSettings.Audio.UI` and `Audio.EditorUI`, both default **0.5**. An editor preview of a level's
  audio resource plays under `Audio.Game` instead: it is the level's content, not the interface.
  Master stays `AudioListener.volume`, so a source's own volume is the CATEGORY alone.
- **Volume is PULLED at the moment of playing, never pushed** — unlike everything `AudioApplier`
  writes, a one-shot has no state to keep. It also makes the sliders live, the push path being
  debounced behind the `settings.json` write.

### Versions

**Three numbers are raised deliberately, and `Docs/VERSION-BUMP.md` is the procedure for each** —
which files to touch, in order, and how to know it worked. Read it before raising any of them; the
steps are not guessable (the Android version code moves with every `gv` and is separate from it,
`sv` lives in three files that cannot see each other, and a `mg` bump behaves differently for a
nested domain than for a root one).

- **`gv X.Y.Z`** — the client. `bundleVersion` / `Application.version`. Tagged `gv<X.Y.Z>` on the
  commit where each value first appeared; fifteen historical tags exist. **The Android version code
  (`PlayerSettings.Android.bundleVersionCode`) goes up by one in the SAME edit, every time, whether
  or not an Android build is planned** - it is one strictly increasing integer shared by every
  Android channel, a number already uploaded can never be reused, and deciding per release is how it
  gets forgotten.
- **`sv X.Y.Z`** — `BH.SDK` as a library, semver over its public API, for the site, the server, tools
  and modders. Started at 0.5.5 by duplicating `gv` once; free to diverge.
- **`mg N`** — the model format's generation, ONE integer per domain, `[ModelGeneration]` on each
  aggregate root. **Not raised at all before release** (Rule 11).

The game shows all three on one line in Settings (`gv 0.6.1, sv 0.6.1, mg 1`, clicking copies it) —
`BH.Shared.Utils.VersionText` is the only place that formats it.

**What each axis MEANS, as opposed to how to raise it, is
`Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`** — including the three other numbers here that
look like versions and are not (`LevelMeta.LevelVersion`, `BlobFormat.Generation`,
`ReflexRingKey.LevelVersion`), and why a nested domain at another generation is refused rather than
migrated.

### Build specifications

`Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md` is the specification: five platforms, six
distribution channels, and **three scripting symbols per build** — `BH_BUILD_<PLATFORM>`,
`BH_BUILD_<CHANNEL>`, `BH_BUILD_<PLATFORM>_<CHANNEL>`, set by the Unity 6 Build Profile that produces
the binary. There is no all-in-one build, so nothing here may assume one.

- **`Services.Shared`'s `Build/` owns the runtime half**: `GamePlatform`/`GameDistributionChannel`
  (the two axes), `BuildSpecifications` (the ONE `#if` block that reads the symbols), `BuildSpec`
  (the config asset), and `BuildSpecService` (the only thing screens ask). The platform falls back to
  Unity's own defines when ours are absent, since Unity cannot be wrong about it; the channel falls
  back to `Independent`, because a build with no channel symbol *is* the free one.
- **One `BuildSpec` asset per platform-channel PAIR**, named as the specification names it —
  `Spec_WIN_STEAM`, `Spec_ANDROID_RUSTORE`, in `Assets/Settings/Build Specs/`. It carries what differs
  between builds: `CommunityLinks`, `Texts` (localization keys this build answers itself), `Assets`
  (named objects — a store badge, a rating mark) and `LevelSources` (extra, READ-ONLY places this
  build reads levels from — the player's own folder is never in here, every build has it and
  `LevelsExplorer` builds it directly). Generic collections rather than a field per store, which is
  the shape this refuses. The one scalar beside them is `SteamAppId`, below.
- **A Steam build reads the workshop TWO WAYS, and what the player sees is a setting.**
  `Specifics.Steam`'s `SteamWorkshopLevelSource` is a real `ILevelSource`. It QUERIES the player's
  subscribed items (`Ugc.Query.WhereUserSubscribed`) and appends one entry per installed item's own
  `Item.Directory` — which is what makes it independent of whether the game was INSTALLED through
  Steam at all, the case every development build is in. It also READS THE DISK, through
  `Specifics.Shared`'s `SteamWorkshopPath` (`<install>/../../workshop/content/<appid>`, off
  `SteamApps.AppInstallDir`) and, when the app is not installed and that answers nothing,
  `SteamInstallLocations` + `SteamLibraryFolders` — the client's likely roots and the libraries its
  `libraryfolders.vdf` names.
  **`UserSettings.General.ShowAllFoundContent` decides which**, default **off**. Off, the query is
  the answer and unsubscribing makes a level go away. On, both run and `SteamWorkshopMerge` unions
  them, keeping what only the disk knew about. It is a GENERAL setting rather than a Steam one
  because "what a source says is yours" and "what is actually lying there" is a question every
  source could answer; today only this one does, and a source with one way of looking ignores it.
  **A LEVEL CARRIES HOW SURE ITS SOURCE WAS** — `Core`'s `LevelSourceConfidence`, three values and
  not two. `Confirmed` (zero, so every other source is unchanged) draws nothing; `NotListed` — the
  source answered and did not name it — draws "Not subscribed"; `Unverified` — the source could not
  be asked — draws "Offline". Telling a player a level is missing from their subscriptions on the
  strength of a network failure is a claim about their account, so **a failed query overrides the
  setting entirely**: both modes then list the disk and mark every entry `Unverified`. It reaches
  the card through `LevelsCache.ConfidenceOf`, recorded beside the source id with the same
  "first source wins" rule, and lands in the level browser's badge slot — which was free, the lock
  owning the icon and the source name the tag. Grid and list differ by a USS class rather than by
  which elements exist, so marking it once marks it in both.
  **No per-OS control flow exists in any of this.** Both the query and `AppInstallDir` ask the
  client; the last-resort root search is a per-platform TABLE (`SteamInstallLocations`), not
  branching. Walking up from `Application.dataPath` to a folder named `steamapps` was rejected and
  stays rejected; the registry is not merely rejected but unavailable — `Microsoft.Win32.Registry`
  is in neither the player's nor the Editor's assembly references under this project's
  `NET_Standard_2_0` profile, so a client installed outside Program Files is not found.
  **The app id is `BuildSpec.SteamAppId`** — 4546060, `store.steampowered.com/app/4546060`. It sits
  on the spec rather than on the level source that first needed it, because initializing the client
  is a second consumer and one number with two homes is two answers.
  **`Specifics.Steam` reaches UP rather than being called down into**: it compiles only under
  `BH_BUILD_STEAM`, so `RootScope` cannot name it — `SteamWorkshopSourceProvider` holds a delegate
  that `SteamWorkshopInstaller` installs on `BeforeSceneLoad`, the same inversion
  `BuildSpecResolver.EditorResolver` makes for `Services.Editor`. What `RootScope` decides is only
  whether the build HAS Steam integration; everything else is the source's own business, answered
  when a browser asks it. The settings travel as a LIVE reference, so toggling the setting takes
  effect on the next scan rather than the next launch.
  **`SteamRuntime` is the entire client lifecycle** (`Init`/`Shutdown`, one attempt per session,
  `asyncCallbacks: false`), initialized **lazily, on the first question** — `BuildLevelSources` needs
  a source while the container is still being built, and every `IInitializable` runs after that. It
  owns `AwaitPumped`, which drives `SteamClient.RunCallbacks` only while a query is in flight:
  whoever chose that flag owes the pump, and a permanent per-frame one would cost every session to
  serve a call that happens when a browser opens. `ResetForSession` on `SubsystemRegistration` is
  load-bearing — with Enter Play Mode's domain reload disabled the one-shot guard would span
  sessions, and every run after the first would fail **silently**.
  **Nothing in `Specifics.Steam` is covered by a test and none of it can be** — it is
  `Steamworks.ItemState` and a live client throughout, and mirroring those flags to make it testable
  is what `KeyBindingMask`'s header rejects as a second source of truth against the engine's own. The
  pure pieces are all in `Specifics.Shared`'s `Steam/` and are tested there. The assembly does not
  even compile without a Steam Build Profile active, which is also why a NATIVE plugin imported
  mid-session needs an Editor restart before `Init` can succeed at all.
- **The scene references exactly ONE spec, never a registry of them**, and that is the whole asset
  exclusion mechanism: Unity packs an asset because something reachable from a built scene points at
  it, so eleven of the twelve specs — and every link, icon and text only they reference — are
  reachable from nothing and are never packed. `Services.Editor`'s `BuildSpecSceneProcessor` rewrites
  `RootScope._buildSpec` on the temporary scene copy at build time (the scene on disk is never
  touched) and **fails the build** when zero or two specs claim the pair. It addresses the field by
  NAME, so Editor tooling pulls in neither `Services.Root` nor VContainer.
- **`RootScope._buildSpec` is EMPTY in the scene and `[HideInInspector]`**, because an author is not
  the one who answers it: the build writes it on the copy, and Play mode reads
  `BuildSpecResolver` instead. A value saved there is a second answer that travels through git and
  outlives the question - the scene carried `Spec_ANDROID_FREE` while every desktop session ran as
  Windows/Independent, which is what the resolver replaced. The field is hidden rather than removed
  because it must stay SERIALIZED for the build to write it.
  That leaves ONE silent path, and it is closed: `OnProcessScene` finds no scope in most scenes, so
  "found none anywhere" is only knowable afterwards - `OnPostprocessBuild` therefore **fails a build
  that assigned no spec at all** (a scene left out of the build settings, a renamed field, a scope
  moved into a runtime-instantiated prefab). `Services.Shared.Tests`' `BuildSpecAssignmentTests`
  pins both halves: a scene in the build carries the field, and it carries nothing in it.
- **A spec's `Texts` are the one text that can be kept out of other builds.** The string table is
  Addressable and ships whole no matter who references it, so a key that must not exist in another
  build cannot live there. `LocalizationTextService` consults `BuildSpecService` first and the table
  second. The cost is stated where it is paid: that text does not go through `Strings.csv`, the sheet
  or a translator.
- **Per-build CODE is gated by the symbols**, and a whole integration (a store SDK wrapper) belongs
  in its own assembly with `defineConstraints` rather than in `#if` blocks scattered across screens.
- **The profiles that set those symbols are GENERATED**, two per pair — `WIN_STEAM_Release`,
  `WIN_STEAM_Debug` — by `Services.Editor`'s `BuildProfileGeneratorScriptable` (data) +
  `BuildProfileGenerator` (logic) + its own inspector, the SO/static/CustomEditor split every
  generator here takes. **Which pairs exist is read from the `BuildSpec` assets**, so a new pair is
  created by adding a spec and there is no second list to keep in step. Unity hardcodes the output
  folder (`Assets/Settings/Build Profiles/`) inside `CreateBuildProfile` and keys each profile's
  remembered build output path on its asset path, so the profiles stay there and are never moved.
  Re-running rewrites **only** the closed list of fields the generator owns — the defines, the
  Development Build flag, Autoconnect Profiler, Android's Profileable Shell and Debug Symbol level,
  and macOS' architecture — so a profile's own compression, output path or keystore survives. The
  symbol level is a SIZE decision rather than a debugging one: Unity packs `il2cpp.usym` into the
  APK as `lib/<abi>/libil2cpp.usym.so`, measured at 25.7 MB of a 124.9 MB release build, for a file
  only Unity Cloud Diagnostics reads — and that service is off here. Release therefore ships none
  and Debug keeps them. Two traps are paid for in code and pinned by
  `Services.Shared.Tests`' `BuildProfileAuditTests`: the public `scriptingDefines` setter does
  **not** set `m_HasScriptingDefines` (left at 0 the whole list is ignored, and the build compiles
  with no `BH_BUILD_*` at all), and Development Build has no public API — it is
  `m_PlatformBuildProfile.m_Development`, reached through the managed reference by `SerializedObject`.
- **The variant is not a third data axis** — `BuildProfileVariant` lives in `Services.Editor` alone
  and there is no fourth symbol, because `Debug.isDebugBuild` already answers it. Release defines
  `BH_USE_BURST` **and `BH_NO_CHECKS`** and is not a development build; Debug is the inverse. See
  BUILD_CLIENT.md's "Build variants".
- **`BH_NO_CHECKS` is the managed half of the same decision as Burst**, and it is written by the
  same Release-only branch of `BuildProfileGenerator.Defines`. Every `[Il2CppSetOption]` in the
  project sits behind it, so a Release build drops il2cpp's null and array-bounds checks on the
  types that opted in while a Debug build of the same pair keeps them — which is how a
  Release-only crash is reproduced without editing a line. It means nothing outside IL2CPP, so no
  test can observe it and none tries; `BuildProfileAuditTests` pins only which profiles carry it.
  Which types opted in, and the rule that keeps a parser of player-supplied bytes out of that set,
  is `docs/issues/IL2CPP_CHECKS.md`. The attribute itself is the project's own
  (`Shared/Utils/Il2CppSetOptionAttribute.cs`) because Unity's copy is `internal`.
- **Which spec the Editor plays with is RESOLVED, not assigned.** `Services.Shared`'s
  `BuildSpecResolver` holds a `#if UNITY_EDITOR` delegate that `Services.Editor`'s
  `BuildSpecEditorResolver` installs on every domain load; it answers from the active build target
  and the active profile's symbols, falling back to the Windows/Independent **pair** (never to a
  direct asset reference). `RootScope.Configure` resolves it **once** and uses it twice — the DI
  parameter *and* `BuildLevelSources`, which reads the spec directly and would otherwise keep
  serving another build's level sources. It writes nothing: the scene on disk is untouched, which is
  why `Tools/Build/Assign Active Build Spec` is gone — it had to be remembered, and its answer
  travelled to every other machine as a scene diff.
- Editor commands: `Tools/Build/Audit Build Specs` (duplicates, undefined platforms, which spec the
  active target resolves to, which required symbols are missing, and which spec Play mode will
  actually use). Generation has no menu item on purpose — it acts on the settings asset an author is
  looking at.

### Launch arguments

What a client can be told before it opens anything, and `Docs/LAUNCH-ARGUMENTS.md` is the full
reference. Two axes and no third: `--menu`/`--editor`/`--game`/`--settings` say WHERE, `--level
<LevelId or folder>` says WHAT, and the five run options (`--speed`, `--lives`, `--seed`, `--bot`,
`--checkpoints`/`--no-checkpoints`) belong to `--game` alone. **`--settings` is not a scope, any
more than `--game` is**: settings is an overlay, so it boots what `--menu` boots and the menu opens
it over whatever it has just put up — which is also what keeps Back working. It takes an OPTIONAL
page (`--settings graphics`), the one value on the command line that may be absent in silence —
`Services.Shared`'s `SettingsTab`, whose ordinals ARE the screen's authored tab order and whose
command-line names are derived from its members rather than listed a second time.

- **The game owns `--` and Unity owns `-`.** Unity's own switches are single-dashed and a launcher
  appends bare tokens of its own, so both are skipped in SILENCE while an unrecognized `--` token is
  reported — there is nobody else it could have been meant for. Nothing here reimplements what Unity
  already answers (resolution, fullscreen, the log file).
- **Nothing can stop the boot.** Two screens at once, `--game` with no level, an out-of-range speed,
  a level nothing matches: each is dropped with one line in the player log and the client opens its
  usual screen. Same discipline `KeybindingsService` keeps for a key name nothing recognizes.
- **A run option can never produce a run a player could not set up by hand** — the arguments seed the
  level screen's own controls and then press its Play, so there is one launch path and not two. A
  command-line run IS a `LaunchSource.Menu` run: it records statistics like any other.
- **A passphrase is never an argument** (the process list is world-readable); a protected level asks
  on screen exactly as it always does, and plays once it is answered.
- **A level is named by its `LevelId` or by its folder, never by its title** — a title is localized,
  duplicated and edited, so "first one with this name" would silently open the wrong level. A target
  that parses as a Guid is an id and is never also tried as a path (`LaunchTargetMatcher`).
- **The boot only picks the first screen; a BROWSER resolves the target.** Turning `--level` into a
  level means scanning every source, reading metadata and possibly unlocking it, and both level
  browsers already do all three — so `ScopeManager.Boot(key)` is all the command line touches, and
  the browser that opens spends the request (once — `LaunchArgsService` hands each out one time, or
  a walk back into the menu would re-launch the level forever).
- **In the Editor the process's own command line is NEVER read** — it describes Unity, and it would
  need a restart to change. `LaunchArgsResolver` is the seam (the shape `BuildSpecResolver` already
  uses) and `Services.Editor`'s `LaunchArgsScriptable` is the Editor's answer: one asset, found
  rather than referenced, with its own on/off toggle. A project with none behaves as an ordinary
  launch. On Android and iOS there is no command line and nothing branches on the platform — the
  list simply comes back empty.
- The pure half is `Services.Shared`'s `Launch/`, covered by `LaunchArgsParserTests` and
  `LaunchTargetMatcherTests`.

## Rules

### 1. Code and text first; other files only in small, reported edits
`.cs` code and text content (mostly `.md` files) stay the primary medium — write changes there whenever the change can live there.

Unity serialized assets (scenes, prefabs, `.asset`, `.meta`, etc.) are no longer off-limits outright, but only **small, inconsequential** edits are allowed without asking: wiring up a reference, repairing a broken/dangling reference, correcting a number, or setting one field/array. **Report every such edit explicitly** — name the file and what changed, every time, no exceptions.

Anything bigger — creating/deleting an asset, restructuring a scene or prefab hierarchy, bulk edits across many assets, or any change whose effect isn't obvious from a one-line description — needs the author's explicit permission first.

### 2. No commit
Never commit. Only the author commits.

If the author ever asks for a commit explicitly, its message carries **no trailers at all** — no
`Co-Authored-By:`, no `Claude-Session:`, no "Generated with Claude Code". The author is the sole
author of every commit in this repo, and the history was rewritten once already to make that true.

### 3. Only English in the repo, only Russian in conversation
Write comments and in-repo text only in English. When talking to the author (chat replies, explanations, questions), always respond in Russian — this is mandatory, not just a preference.

**Comment placement is part of this rule, not a style preference:**
- **Never split a declaration from its XML doc.** `/// <summary>` must sit directly on top of the member, with only its attributes between them. Wedging a `//` block between the `<summary>` and the attributes/signature is forbidden — it buries the declaration and breaks the doc-comment-then-declaration shape every file here follows.
- **A long `//` explanation block goes *above* the XML doc**, separated by exactly one blank line from everything around it — one blank line before it, one blank line after it (i.e. between the block and the `<summary>` it precedes). That separation is what makes it read as a standalone note rather than as part of the member below.
- **Reserve those blocks for fundamental things** — a non-obvious invariant, a rejected alternative and why, a decision that will look like a mistake to the next reader, a cross-file contract that must stay in lockstep. Anything smaller belongs inside the `<summary>` itself, or as a short trailing `//` on the line. Don't narrate what the code already says.

### 4. BulletHeroSDK is a full part of the project
It's a separate library, deliberately designed for open source (see Project overview), but treat it as a full part of this project, just living in a different place (`Assets/Plugins/BulletHeroSDK`, its own git submodule/repo).

### 5. Only the author creates assembly files
Only the author creates/adds `.asmdef` files (including new `*.Tests` assemblies). If a task genuinely needs a new assembly, don't create the `.asmdef` yourself — ask the author to add it, and proceed with the rest of the work regardless (see Testing).

### 6. UI Toolkit: `.uxml` and `.uss` are both editable, but placement is fixed
Unlike other Unity assets (Rule 1), `.uxml` files can be edited directly — they're plain XML — and so can `.uss` stylesheets, including the shared `Assets/UI Toolkit/USS/Style.uss`. What is *not* free is **where** a declaration lands, and that is decided by scope, not by convenience:

- **`Style.uss` owns everything shared** — the `:root` token blocks (`--color-*`, `--size-*`, `--radius-*`) and every control class (`.btn1`, `.field1`, `.bg1`, …). A change that answers "what does a button look like in this project" goes here, and every screen gets it at once.
- **A per-screen `<ScreenName>Style.uss` owns every number that is that screen's own** (e.g. `EditorScreen.uxml` → `EditorStyle.uss`), sitting next to its `.uxml`. If a screen needs styling `Style.uss` doesn't cover and no such sibling exists, add one — never widen a shared class to serve one screen.
- **Never restate a shared value as a literal.** If a rule needs a colour, a size or a radius the tokens already name, it reads the `var(--…)`; a raw number in a rule is a claim that no rung fits it, and the next reader will treat it as one.
- `DarkStyle.uss`/`LightStyle.uss` are generated by the `*StyleGenerator.asset` files beside them and referenced by nothing — don't hand-edit them. `StyleLegacy.uss` is dead.

Element/class names follow `kebab-case` (e.g. `editor-screen`, `console-tab`).

### 7. Unity MCP: read and test freely, mutate only with permission
A `unity-mcp` server exposes the running Unity Editor. Use it **without asking** for anything read-only (inspecting editor/project state, reading the console, reflecting over types, querying scenes/assets) and for **running tests** (`run_tests`/`get_test_job`, EditMode and PlayMode) — running the suite and reporting real results is expected, not something to ask about.

Anything that **changes** content or editor state needs the author's explicit permission first: creating/editing/deleting assets, scripts, scenes, prefabs, components, materials, packages, builds, entering/exiting Play mode, executing menu items, or running arbitrary code in the Editor. Rule 1's "small, reported edit" allowance covers *what* may change, not *how* — going through MCP doesn't relax it, and every such change still gets reported.

**One standing exception: syncing localization.** Importing `Strings.csv` into the string table, exporting the table back out, and pulling/pushing the Google Sheet are all allowed **without asking**, `execute_code` included — the text itself was written in a file the author can read and review, and the sync only moves it between the three copies of it (see `Assets/Addressables/CLAUDE.md`, §4). Two things this exception does *not* cover: `removeMissingPulledKeys`/`removeMissingEntries: true`, which DELETE entries rather than move them, and pulling against a sheet that has not just been verified with `diff`. Report every sync run and what it moved, same as any other change.

**A second standing exception: rebuilding the SDK's Roslyn assembly.** Analyzers and source
generators are a **precompiled `.dll`** — editing a `.cs` under `Assets/Plugins/BulletHeroSDK/Roslyn/`
changes NOTHING until that assembly is rebuilt, and Unity will go on running the previous one while
every source file on disk says otherwise. So after any change there, run the build, without asking:
`Tools/BH.SDK.Roslyn/Build Analyzer`, invoked over MCP with
`EditorApplication.ExecuteMenuItem("Tools/BH.SDK.Roslyn/Build Analyzer")` through `execute_code`.
It shells out to the `dotnet` Unity ships, copies the result to
`Assets/Plugins/BulletHeroSDK/BH.SDK.Roslyn.dll`, applies the import settings, and triggers a full
recompile — see that folder's `README.md`. The equivalent by hand is `dotnet build BH.SDK.Roslyn.csproj -c Release` plus the copy
out of `bin~/`, which Unity cannot see. Report the run like any other change, and **verify it
landed**: the console line naming the imported path is the proof, and a compile that did not move is
the symptom of a stale analyzer. What this exception does NOT cover is any other menu item, entering
Play mode, or arbitrary editor mutation.

Never claim a result the MCP server didn't actually return — report what the tool reported, including failures. Absent MCP (server down, no Editor running), fall back to the author verifying by hand; don't append standing disclaimers about it to every message.

### 8. Every test carries its three attributes
No test is written without `[Author]` + the two `[Category]`s described in Testing below, and no
`Tests/` folder exists without its own `Metadata.cs`. This is a generation-time requirement, not a
cleanup pass — a test missing any of the three is unfinished work, same as one that doesn't compile.

### 9. Response style: compressed shorthand
Replies and reasoning to the author use dense telegraphic style, not full prose:
- Drop pronouns, articles, connective filler; use maximally dense phrasing — explain further only if asked.
- No politeness, apologies, or filler phrases ("вот ответ", "я думаю", "попробую", "конечно", "подожди").
- Use abbreviations ("т.е.", "т.к.", "и т.д.", "и т.п.") instead of spelling things out.

### 10. Naming the format: read `docs/NAMING.md` before adding or renaming a JSON key
One rule decides it: **a key's length is a function of how many of them a level can contain.** One
instance per file — full `snake_case` words. Thousands — abbreviate to the Linux-command register
(`f`, `e`, `v`, `intns`, `minanc`, `hvsh`). Keys are 52% of the bytes of a level file, which is why
this is a rule and not a preference. Every serialized member declares its key through `Names.cs` —
a member with no `[JsonProperty]` is still serialized, under its C# name.

### 11. No migrations before release — the format may simply break
**The game is in development and has no players, so there is no file on anyone's disk worth
preserving.** A change to the on-disk format is therefore made *in place*: change the model, change
the key, done. Do **not** write a `VX_Y/` snapshot, a migrator, a compatibility shim or a key-rewrite
pass for it, and do not bump a `[ModelGeneration]` to mark it — every domain stays at the generation it is
on until the game ships. The author's own levels are re-saved or regenerated, which costs one action
and is the whole reason this rule is cheaper than the machinery it replaces.

What this does NOT mean: **the versioning MACHINERY stays** — `[ModelGeneration]`,
`VersionedTypeRegistry`, `IMigration` and the `Versions/V0` scaffold that exercises them end to
end. What went is every snapshot written for a real change, along with the two bumps that
needed it, so **all 20 domains now read generation 1** (`ModelGenerations.Release`). A generation is
ONE integer — `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md` is the record of that and of the
other five versions this project carries. The rule describes a temporary state of the
project — the day a build reaches players, the first format change after it needs the full snapshot
plus migrator that `Assets/Plugins/BulletHeroSDK/Versions/README.md` describes, and `V0` is what
proves that path still works in the meantime. `Docs/VERSION-BUMP.md` is the step-by-step for that day,
and for the two other version axes that ARE raised in the meantime.

The cost is stated so it is not a surprise: **a level, `settings.json` or a statistics file written
before such a change reads back with defaults where the change landed, silently** — nothing throws,
because a reader that finds no key uses the constructor's value. So a format change is followed by
re-saving whatever local content matters, `TestLevels/BotCorpus` included.

## Architecture

### `Assets/Code`

Each top-level folder is its own asmdef, layered bottom-up (rootNamespace `BH` everywhere):

- **Shared** — engine-light cross-cutting utilities: `Async`, `Collections` (native collection helpers), `Extensions`, `Logging` (`BHLogger` — use this instead of `Debug.Log`), `Primitives` (bitsets, 64-bit vector types, `SerializableGuid`), `Spatial`, `States` (generic FSM), `Transforms`, `Utils` (math/pooling/reflection helpers), plus an `AsmRefs/` folder that compiles one file into Unity's own `Unity.Collections` assembly. No dependents below it.

- **Core** (depends on Shared) — engine-agnostic domain models/services: `Models` (instances, states, groups, ids, URP material components), `Services` (`ResourceManager`, Addressable/File/Web loaders, registries for colliders/textures/shape meshes/fonts), `Extensions`, `Utils`. It also owns the one Editor-only assembly that lives inside a runtime layer, `Core/Editor` (`Core.Editor.asmdef`) — the shape-mesh baker.

- **GamePlayer** (depends on Core, Shared) — the runtime level-playback/simulation engine. Heavily Unity Jobs + Burst + DOTS: `Jobs/` (`BuildInstancesJob`, `RenderShapeInstances*Job`, collision jobs, etc.), `Providers/` (`RenderInstancesSystem : ISystem` using `Unity.Entities`), `Models/` (frame/effect/audio data), `PostProcessing`.
  - Burst compilation is gated behind the `BH_USE_BURST` scripting define, and the define is **absent from Player Settings on purpose** — so the Editor, Play mode and every test suite run Burst-off. The reason is DEBUGGING: Burst-compiled code is what the profiler and the debugger cannot step into, so the author works with it off. It is **not** the VFX bug that `BuildInstancesJob`'s own TODO used to blame — that was fixed long ago, and both that comment and this line said otherwise for a while. **A shipped build has Burst ON**, and that is now a fact about the build rather than a promise: the symbol is defined by the `*_Release` Build Profiles and by nothing else (see "Build specifications"). It used to be a `BH_USE_BURST_` rename in `ProjectSettings` that an author flipped by hand, which meant shipped builds went out with Burst off whenever the rename was forgotten — which was always. Anything measured with it off is measuring the debugging configuration, not the game: the bot's rasterizer costs 22 ms a tick managed and 0.6 ms Bursted, a factor of forty, and a budget argued from the wrong one of those two numbers is worthless. Gate new jobs on the define like every existing one; do not exempt a job because it happens to be slow without it.

- **GameEditor** (depends on Core, Shared — NOT GamePlayer) — engine/UI-agnostic level-*editing* domain logic: an operation/command pattern (`LevelEditorOperation` and subclasses like `OpLevelCreateRectObject`) plus `OperationPool`/`OperationBuffer` implementing undo/redo, and `Composites`/`Values` (typed field wrappers).

- **Services.\*** (depends on Core, GamePlayer, GameEditor, Shared as needed) — the composition/UI layer, one assembly per screen. See "Composition root" below.
  - `Services.Shared` — utilities shared by all `Services` assemblies: `Views`, `Utils`, and screen-independent services.

- **Specifics.\*** (`Assets/Code/Specifics/`, depends on `Services` and never the reverse) — everything a build has because of WHERE it ships or WHAT it runs on, one assembly per integration. `Specifics.Shared` is the pure, tested half (Steam's workshop-path math; the Storage Access Framework store); `Specifics.Steam` (`defineConstraints: BH_BUILD_STEAM`) and `Specifics.Android` (`defineConstraints: UNITY_ANDROID`) are the native halves, and neither has or can have a test assembly. **Sitting above `Services`, they answer downwards only through a static delegate the lower layer owns** — `SteamWorkshopSourceProvider` and `NativeStorageProvider`, each installed on `BeforeSceneLoad`. Read `Assets/Code/Specifics/CLAUDE.md` before adding one.

- `Assets/Code/Architecture/` is **not source code** — it's a set of ScriptableObject `.asset` files consumed by the third-party `com.vertoker.assemblybuilder` package to manage asmdef references visually in the Editor. Don't confuse it with dependency injection.

### Composition root (VContainer)

- `Services/Root/RootScope.cs` is the persistent root `LifetimeScope`. It registers app-wide singletons: resource/level loading (`ResourceManager`, `FileLoaderService`, `LevelLoaderService`, `LevelStateBuilder`, `LevelPlayer`), `ScopeManager`, `UserLogger`, `RootEntryPoint`.
- **There is exactly ONE `PanelRenderer` in the game, and it belongs to `RootScope`.** Each screen used to build its own from its own `VisualTreeAsset`, which meant `ScopeManager.Load` destroyed the outgoing panel and waited frames for the incoming one — and in that gap there was no panel for the loading screen to draw into, so a screen swap flashed black no matter what the loading service said. `RootScope` builds the panel from `Assets/UI Toolkit/UXML/Root.uxml` once per session (waiting for the tree exactly as every screen used to, since `PanelRenderer` — which replaced the deprecated `UIDocument` in Unity 6.5 — keeps `rootVisualElement` internal and only a `RegisterUIReloadCallback` reaches it; `ScreenPanel` is what captures it). `Root.uxml` is two sibling hosts in a fixed order: `screen-host`, where a screen's subtree goes, and `overlay-host` after it, holding what must stay above every screen — the loading indicator, the error window, the hint surfaces and the stats overlay.
- **A screen is a `ViewLayer`, not a panel.** `SimpleUITK`'s `ViewLayer` instantiates a screen's `.uxml` into `screen-host`, registers that screen's views in the app-wide `ViewManager` **under itself as owner**, and on `Dispose` unregisters exactly those (`ClearOwner`) before detaching the subtree — in that order, because a view releases what it claimed by touching its own elements. `Services/Root/Utils/RootChildLifetimeScope.cs` is the abstract base that builds one per screen, registers `RootChildService`, then delegates to `ConfigureChild(builder, layer)`; a screen resolves its elements from `layer.Root` exactly as it used to from the panel root.
- **A screen swap is asynchronous, and the wait is the point.** `ScopeManager.Load` raises the loading screen on the screen being LEFT, waits two frames for it to be painted, and only then tears that screen down and builds the next one. Raising it after the teardown — as it did while each screen owned a panel — ran the whole swap (on the way out of a run, a whole level being disposed) inside a frame that had not drawn the indicator yet, so it appeared for the 40-50 ms left at the end. The clock starts there too, which is what makes the reported total cover the teardown; `LoadingStage.Unloading` names it, so a level's disposal is no longer charged to `Reading`. **Boot is the one transition with no loading screen**: nothing is being left, and the indicator would only stand in for the menu that is about to appear.
- **What every screen shares is registered once, in `RootScope.ConfigureSharedUI`** — Settings (with all nine Controls panels, the Keybindings tab and the Other tab's storage cleanup), the error window, the loading screen, the hint surfaces, the stats overlay, and the game's ONE context menu plus its two confirmation windows (`ContextMenuView`, `DangerousActionView`, `LevelDeleteView`). Those last three moved up from the editor when the level browser needed them: declared in `EditorScreen.uxml` they rendered UNDER the settings screens drawn over it, and `Services.Menu` cannot see `Services.GameEditor` at all. Every unmanaged view registered here implements `IInitializable` — `RegisterViewUnmanaged` does not register one AS a `View`, so nothing else runs its `InitializeImpl`, and nothing may `AddChild` it as well. They were previously registered three times over against three copies of the same markup. `KeybindingsService` moved with them and is app-wide now: which screen is live is state it is told (`SetContext`, pushed by each screen's `RootChildService` and reset to `Global` on unload), not a constructor argument.
- Three concrete screens derive from it, each its own asmdef: `Services/Menu/MenuScope.cs`, `Services/Game/GameScope.cs`, `Services/GameEditor/EditorScope.cs`. Each registers its own services and UI Toolkit views via `builder.RegisterView<T>(root, "element-name")` / `RegisterViewUnmanaged<T>(...)` (from the vendored `SimpleUITK` plugin).
- `Services/Root/Services/ScopeManager.cs` swaps the active child scope at runtime by key, using prefab bindings defined on a `ScopeManagerSettings` asset (`BootKey` + `Key -> LifetimeScope prefab` map). This is how the game transitions between Menu / Game / in-game Editor.
- `Services/Shared` holds cross-screen singletons/views used by more than one scope (`GameData`, `GameSettings`, `GameCycleService`, `KeybindingsService`, shared `SettingsView`).
- `Services/Editor` is genuine **Unity Editor** tooling (`StyleGenerator`, `PlayerPrefsViewer`, `ThemeMatrixPresetScriptableEditor`, `HintKeyValidator`, and the whole `Localization/` folder) — unrelated to the in-game level editor. It has its own `Services.Editor.asmdef`, `includePlatforms: ["Editor"]`, which is what lets it reference `Unity.Localization.Editor` and open the string table; read `Assets/Addressables/CLAUDE.md` before touching anything under `Localization/`. Two of its checks are also asserted by `Services.Shared.Tests` (`Audit Keys`, `Validate Hint Keys`) — the tests CALL these tools rather than restating their rules. The one exception to "Editor tooling lives here" is `Assets/Code/Core/Editor` (`Shapes/ShapePresetGenerator` + `ShapeIdCodeEmitter` + the settings asset that drives them), which needs `Core`'s own types and therefore has a real `Core.Editor.asmdef`.

### In-game level editor vs. Unity Editor

This project has an in-game level authoring tool that is easy to confuse with Unity Editor tooling:
- `Assets/Code/GameEditor/` = the editing domain logic (undo/redo operation buffer, operation types).
- `Assets/Code/Services/GameEditor/` = the VContainer scope + UI Toolkit screens wrapping it (`EditorScope`, `EditorView`, `InspectorView`, `LevelTimelineView`, `FrameHierarchyView`, camera/selection services, the viewport gizmo services). This is the level editor UI players/creators interact with inside the built game, not a Unity Editor extension. Its **viewport gizmos** (`GizmosModeService`/`GizmosOverlayService`/`GizmosInputService`) are likewise the in-game editor's own drag handles, unrelated to `MonoBehaviour.OnDrawGizmos` — they're built out of ordinary inframe render objects, not Unity Editor gizmo API calls.

### Frames, spans and the timeline

One convention, expressed by a type rather than by agreement. It replaced a `StartFrame`/`EndFrame`
pair that playback read as inclusive and the editor as half-open, so two objects authored back to
back both rendered on the frame they shared.

- **A frame is a cell, time is a boundary.** Frame `f` covers `[f/fps, (f+1)/fps)`. A timeline of
  `FrameDuration` frames holds `0 … FrameDuration-1`; `FrameDuration` itself is the end boundary,
  not a frame. The playhead sits on a cell, the loop end and the ruler's right edge on the boundary.
- **`FrameSpan`** (`BH.SDK.Models.Primitives`) is the only lifetime type: half-open
  `[Start, Start + Duration)`, always `Start >= 0` and `Duration >= 1` - no illegal value is
  representable, since the constructor clamps and the duration is stored biased by one. Two packed
  ints, with the two anchor flags in their sign bits (`FrameRules.MaxFrameDuration` is ~2^20, so bit
  31 is provably free). The wire form is always exactly two numbers, each negated when its own edge
  is anchored (`FrameSpanConverter`) - the in-memory packing itself never reaches the file, and an
  anchored start is offset by one on the negative branch alone, since `-0` exists in no format.
- **`LastFrame` is the only `-1` in the project**, and the only consumer is `Core`'s `IdsGroup`,
  which feeds the vendored interval tree - that tree matches on `[From, To]` with both ends included
  and has no half-open query. Nothing else may convert.
- **A child's span must lie inside its parent OBJECT's**; a root object is *not* bounded by the
  level's own length - running past the end of the level is legal, it simply never plays. The
  runtime's failure mode for a violated child is silent (`BuildInstancesParentingJob` composes an
  orphaned child against the scope root), so containment is enforced by **resolving on read, never
  by storing the clipped value**: `RectObject.Span` is the AUTHORED span and only an explicit edit of
  that object writes to it, while `Core`'s `FrameSpanFitMath.TryResolve` computes what it actually
  plays as (`false` = nothing of it plays), exactly like `LayerMath.GetGlobalLayer` computes an
  effective layer without collapsing `obj.Layer`. That is what makes shrinking a parent reversible.
  The split runs through `LevelState` too, and swapping the halves is silent: `Ids.Frame2Id` (which
  frames an object is visible on) takes the resolved span, `RectInstance.startFrame` stays authored,
  because keyframes are stored local to it. `GameEditor`'s `SpanStateResync` re-mirrors a subtree
  after an edit (no model writes, so Undo just restores the model and resyncs again). **Validation
  says nothing about an overhang**: it is legal authored data behaving exactly as designed, and
  reporting it (`GraphRule.ChildSpanOutsideParent`, removed) meant an issue logged on every load of a
  level that was fine. Fitting the lifetimes is an edit the author asks for - the SDK generator
  `mod_span_fit` (`SpanFitGenerator`), which either clamps the children in or expands the parents
  out, anchors untouched either way. **No graph finding carries a repair**: every one of them is a
  content decision the author has to make, which is why `GraphIssue` has no fix machinery at all.
- **Anchors** (`FrameAnchor.Start`/`End`) mean "this edge follows the parent's". Moving a start onto
  the parent's own start anchors it - on the move, not on the state: an edge already sitting there
  whose anchor the author explicitly unticks stays unticked (`FrameSpanView.Emit`). Forcing on the
  state instead makes the Start toggle impossible to untick, since it re-ticks itself inside the very
  emit that cleared it. Anchors are editor intent stored in the model; they change nothing at
  playback time.
- **Blending never involves a span.** `FrameMath.GetLerpT` interpolates by time between two
  neighbouring keyframes; the span only clips which frames exist.

### The operation history is a tree

Undo/redo used to be two ring buffers, and pushing an edit after an undo **destroyed** the redo tail:
it was released into `OperationPool`, whose release hook runs `Reset()`, so the abandoned line was
gone as data rather than merely unreachable. It is a tree now (`GameEditor`'s `OperationGraph`), the
editor draws it, and a click walks the level into any node of it — Level Settings > **History**.

- **The graph OWNS every operation**, because replaying a branch needs live instances. One owner,
  therefore one capacity: `LevelEditorSettings.OperationGraphLength` (512), not the 128 the two
  buffers shared, since branches multiply nodes.
- **Ctrl+Z / Ctrl+Y did not change.** `PreferredChild` is the branch most recently left or created
  and Redo follows it, which is exactly what a redo stack answered; a second branch is invisible
  until the History tab is opened, and no shortcut can wander into one.
- **A lane is assigned once and never reused or compacted.** Lane 0 is the first chain off the root,
  i.e. the main line, always leftmost; a branch keeps its column for the session even after every
  node in it is evicted. That is what makes the drawing legible across two glances, and it is paid
  for with gaps in the lane numbering.
- **A jump applies one operation per FRAME**, so the author watches the level rewind instead of
  waiting on a frozen screen — and the editor goes **read-only** for the duration rather than being
  blocked, since a full-screen panel would hide the thing being watched. The hard gate is
  `LevelEditor.IsLocked` (set by `Services.GameEditor`'s `EditorReadOnlyService`): everything that
  writes passes through Execute/Undo/Redo, so one flag covers keybindings, the command palette and a
  gizmo drag committing on release. The viewport and the transport stay live. Cancel is safe by
  construction — every step lands on a real node.
- **The capacity takes a WHOLE branch at a time, and says so.** Eviction drops the oldest abandoned
  branch entire, then slides the root; it never nibbles a branch from its tip, since a stump replays
  but no longer reaches where the author left it. `DroppedBranches`/`IsTruncated` surface both losses
  in the tab rather than letting a branch vanish quietly. **Nothing is ever left unreplayable**: every
  surviving node still walks to the root, which is what `Contains` asks and what every holder of a
  node re-checks.
- **The history is session-only.** Nothing is written to disk and a level reload clears it. A jump is
  not itself an undoable step: it moves the pointer, it pushes nothing.
- **`IsDirty` became exact** as a side effect: it compares the current node against the saved one
  rather than comparing undo depths, which two different states can share.

### The beat grid

Authoring metadata, not a game mechanic — the same call *Project Arrhythmia* and *Geometry Dash*
both make. **Nothing in `GamePlayer` reads it**; it exists so an author can place content on the
music, and so generators can act on the same beats the author sees.

- **`GameEvents.Beats` is a list of non-overlapping `FrameSpan` segments** (`BeatSegment`, SDK), each
  a stretch of constant tempo: `Bpm`, `Offset` (phase, in **fractional** frames), `BeatsPerBar`,
  plus a `Name`/`Color4` like a `Marker`'s. A span list rather than a keyframe track because a
  keyframe track cannot express a **hole** — an intro with no percussion, a break, the tail after
  the song — while its last point would otherwise reach to the end of the level.
- **Where the beats actually fall is derived, never stored**: `BeatMath` (SDK `Utils/`) resolves
  `Start + round(Offset + i * framesPerBeat)`, rounding from the segment's own start rather than
  accumulating, so the error stays at half a frame instead of growing per beat. Both halves of the
  project go through it — the editor draws and snaps with it, generators resolve beats with it.
- **Non-overlap is a graph invariant** (`GraphRule.BeatSegmentsOverlap`), not a property attribute:
  an attribute is handed one property at a time. Like every graph finding it carries no repair.
- **A segment is addressed by its own `Span.StartFrame`** everywhere — operations, selection,
  inspector — which works because segments cannot overlap. The cost is the one the level-global
  keyframe tracks already pay (`KeyId` is track + frame): an edit that moves a segment changes its
  identity, so whoever held it re-selects at the new start.
- **Editor surface: ONE WINDOW plus one lane.** The whole authoring loop — tap a tempo, see what it
  implies, commit it, correct the segment it produced — lives in the full-screen **Beat window**
  (`Services.GameEditor`'s `BeatWindowView`, opened from the toolbar, the command palette or
  `shift+t`), which carries its own time strip: the level's audio as a waveform, the segments as
  clips, the grid over both, a playhead and a transport. It exists because the feature used to be
  spread over four surfaces with **two tappers** over one shared history that were never on screen
  together. It is full screen and the level keeps playing behind it — taps taken on a stopped clock
  all land on one frame and describe no tempo at all, so a window that paused would break the
  gesture it exists for. `docs/issues/BEAT_HISTORY.md` is the record.
- What stays outside it: the **Beat lane** on the Events timeline (the only items there carrying a
  span, hence the only ones Trim/Blade act on — both surfaces drive the same `OpLevelBeat*`
  operations, so an edit on either is one entry in history), a **grid** drawn behind
  Level/Audio/Local/Events content, its own **snap toggle** separate from the ordinary magnet (that
  one lines content up with other content, this one with the music; no subdivision setting — a drag
  catches the grid the author can see), and a one-line readout in the inspector's Beat tab, which is
  what a click on a beat clip has to produce. `gen_beat_flash`'s beat input comes from this map,
  with markers as the fallback.

### Simulation pipeline

Gameplay (`GamePlayer`) builds each frame's state via a chain of `IJobParallelFor`/DOTS jobs (`BuildInstancesJob`, `BuildAudioJob`, `BuildCameraJob`, `BuildCameraColorJob`, `BuildPlayerJob`, `BuildThemeJob`, `BuildPostProcessingJob`, `RenderShapeInstances*Job`, collision jobs) driven off `FrameData`/`LevelFrameState`. Collision uses the vendored `vertoker.CollisionDetection2D` package; spatial/timeline queries use the vendored `vertoker.UnityIntervalTree` package. Colors can be theme-referenced (`ColorType.ThemeRef`, resolved against a per-level `ThemeMatrix`) instead of literal — `BuildThemeJob` resolves the active theme once per frame, `BuildInstancesJob`/`BuildCameraColorJob`/`BuildPostProcessingJob` all read it back.

**Randomness is addressed, not drawn.** A `RandomMinMax[Step]`/`RandomRect[Step]`/`RandomCircle` value resolves to `Hash(seed, keyframe frame, effective layer, span start frame, track, channel)` — no generator state, so the same level plays the same on any device, in any job order (`Shared`'s `HashRandom`, `Core`'s `RandomSource`/`RandomKey`/`RandomTracks`). The key is built from numbers the **author edits in the editor**, never from an `ObjectId`, so a run is reproduced by reproducing the layout. The layer is the effective one (`Core`'s `LayerMath.GetGlobalLayer`, parent chain summed — so reparenting rerolls a subtree, same as it moves it in draw order); two objects sharing an effective layer *and* a start frame therefore draw the same numbers, which is a documented trade-off, not a bug. The seed itself resolves in three tiers — launch override (`LevelPlayerInfo.Seed`), then `Level.Settings.Seed`, then a freshly generated one; `LevelRules.NullSeed` (0) is "not set" and is the default everywhere, so an ordinary level still rerolls on every load. VFX Graph effects are seeded the same way through `VisualEffect.startSeed`. See `Core`'s CLAUDE.md, "Determinism".

**Empty per-object keyframe collections are valid, not missing data.** An object's `Positions`/`Rotations`/`Scales`/`Sizes`/`AnchorsMin`/`AnchorsMax`/`Pivots` (each a `NativeListedHashMap<int, ...KeyState>` slice, one per field, on `RectInstancesGroup` etc.) can legitimately have zero keyframes — that just means the object uses the fallback in `BH.Shared.defaults` (`defaults.position`, `defaults.size`, ...) for that field. `FrameMath.GetGlobalFloat2`/`GetGlobalFloat`/etc. already implement this (`if (slice.Length == 0) return fallbackValue;`) — any other code that reads one of these slices directly (`TryGetSlice` + `slice[0]`) must apply the same `defaults.xxx` fallback explicitly instead of assuming at least one keyframe exists, skipping the object, or throwing on an empty slice.

**`Layer` is parent-relative everywhere, never absolute.** An object's effective draw order is its own
`Layer` plus every ancestor's, both at runtime (`RectTransform2D.Apply` does `layer += parent.layer`)
and at edit time (`Core`'s `LayerMath.GetGlobalLayer` walks the `IObjectScope` parent chain — use it,
don't read `obj.Layer` and call it the answer). Authored layers are clamped to
`ValueRules.[Min|Max]Layer`; the bands above that (`MinLayerSelection`, `MinLayerGizmos`) are reserved
for the editor's own overlays so they always draw on top of level content.

### Checkpoints

A `Checkpoint` (SDK, `Level.Game.Events.Checkpoints`) is where a lost run comes back to. The data has
existed since the format did and **nothing consumed it** until now - a death stopped playback and
opened the result window, whatever the level had authored. `Services.Game`'s `CheckpointService` is
the one place that decides otherwise; that folder's own `CLAUDE.md` is the record.

- **Which checkpoint a run has reached is DERIVED, never accumulated** - a pure function of the
  playhead (`Core`'s `CheckpointMath`), so a rewind seeking backwards needs nothing undone and no
  scrub, restart or editor round trip can leave a stale one behind. The launch's own
  `LevelPlayerInfo.UseCheckpoints` folds in there, not at each reader.
- **A death takes one of two routes and the PLAYER picks which** - `UserSettings.Interface
  .OpenMenuOnLose`, **off by default**. On, playback stops and the result window opens as it always
  did. Off, the run rewinds itself: the level clock eases to a stop over 0.5s of REAL time, the
  playhead jumps to the checkpoint, and the clock eases back up to the run's own speed. The whole
  effect is `PlayData.speedModifier`, which the level clock and every `AudioSource`'s pitch already
  read - so the music bends down with the level for free, and a modifier of 0 pauses it.
- **A rewind is not a restart.** `PlayerService.SeekFrame` moves the playhead of a run that is still
  going and fires nothing; `RestartFrom` is what the **Restart from Checkpoint** button in the pause
  and result windows takes. Nothing checkpoint-shaped went into `LevelPlayer.Simulate`.
- **A respawn resolves its position one frame late, on purpose**: a `CheckpointSpace.Camera`
  checkpoint is a point inside a shot, and the shot is the one being resumed into.

### The avatar's movement

One value, one place, and eleven constants nobody may retune. `docs/issues/MOVEMENT_HISTORY.md` is
the design record.

- **`BH.SDK.Rules.AvatarRules` is the balance, frozen as `public const`** — walk and dash speed, the
  dash/cooldown/i-frame/knockback windows, the damage timeout, the avatar's scale and its hitbox
  fraction. **`GameSettings` was deleted along the way**: it was a `ScriptableObject` holding the
  timeout and nothing else, and four scopes carried a `[SerializeField]` for it. It was ten
  serialized fields on `AvatarController.Settings` with `AvatarSettings.asset` overriding them, which
  meant two answers per number, and they had **drifted**: the asset played `dashTime` 0.15 against a
  code default of 0.2, `dashCooldown` 0.25 against 0.5, `damageTime` 0.2 against 0.3, `collisionScale`
  0.4 against 0.5, and `knockoutSpeed` **50 against 2**. The shipped values won. `AvatarRulesTests`
  names every one of them a second time, so moving one fails there rather than in a level.
- **Why frozen rather than tuned**: levels are authored against `DashSpeed * DashTime` = 7.5 world
  units, the bot corpus compares runs across sessions, and `Docs/Bots/README.md` promises a bot and a
  player share these. None of that survives a number anyone can drag in an inspector. What stays on
  the asset is exactly the cosmetics — squish, eyes, eyelids, hands, shadows, effects, emotes.
- **Dash spam is never immunity, and it takes TWO gates to say so.** `DashCooldown` (0.30) is measured
  from the dash's LAUNCH and outlasts `DashInvulnerabilityTime` (0.20), so 0.10 s of every cycle - a
  third - is exposure no input can close. **That ordering is what makes the cooldown irreducible**:
  the i-frames must outlast the dash for dashing THROUGH a solid obstacle to work, and the window
  needs the cooldown to outlast the i-frames, so `cooldown > i-frames > dash` and "a dash with no
  cooldown" is not expressible without giving up the obstacle crossing - see `docs/issues/
  MOVEMENT_HISTORY.md` 13. That window is worth nothing on its own: the
  collision pass is a per-frame POINT SAMPLE (`GameAvatarService` sizes an i-framed avatar's collider
  to **zero**, so the narrowphase never runs at all), and at the old 0.05 s window a phone at 15 fps
  skipped it entirely on **43%** of dash cycles - below ~6 fps, on all of them. So
  `AvatarMovement.ExposedSinceDash` makes the gap a COUNTED SAMPLE as well as a duration: a dash waits
  until a frame has actually been observed while touchable. **Every consumer calls `Observe` once per
  simulated frame** - `AvatarController.UpdateAvatar` (game, editor preview and menu arena at once)
  and `WarmBake.StepReplay` - and forgetting it fails CLOSED, that avatar dashing once and never
  again. A bot goes through the same `CanDash`. `docs/issues/MOVEMENT_HISTORY.md` §10 is the record.
- **`BH.SDK.Avatars.AvatarMovement` is the mechanism**, a `readonly struct` owning the position, the
  dash and damage timers and both directions, with `Step` on it. It is a VALUE because the warm bot's
  repair pass rewinds by restoring one wholesale; the game just reassigns its copy each frame.
- **It touches no Unity runtime** — no `Time`, `Transform`, `Camera`, `Screen` or `UnityEngine.Random`.
  The clock arrives as a `float`. That is what lets the game (level clock, bent by playback speed and
  the checkpoint ramp) and the bake (the frame being replayed) share one implementation.
- **It replaced THREE copies of the same state machine**: the controller's loose fields, the per-frame
  `AvatarStepState`, and `GamePlayer`'s `WarmReplayCheckpoint`, which restated it by hand because the
  `TimePoint` it needed was private to a class three assemblies above it.
- **A knockback with no direction moves nothing, and that is the determinism fix**: `AvatarController
  .Damage` used to draw `UnityEngine.Random.Range` when the avatar stood exactly on the collision
  point, on a path the bot corpus replays. **What makes "no direction" rare is the collision POINT,
  and it did not used to be**: `CollisionResult.CollisionPoint` is the closest point on the collider
  only while the avatar is OUTSIDE it, since `TriangleUtils.GetClosestPointOnTriangle` answers with
  the query point itself for the whole interior - so an avatar deep inside a shape was handed
  `position - position` and was the one case that produced no shove at all. `CollisionCircleShapeJob`
  resolves that to the object's own CENTRE, which every shape has and which is where its baked
  geometry is centred; the residual is an avatar sitting exactly on that centre, and it stays
  unshoved rather than being given a drawn direction. See `docs/issues/MOVEMENT_HISTORY.md` §11.
- **Screen clamping is NOT in it.** `BaseAvatarService.ClampToCameraView` still does that, because it
  reads the level's own camera rect for the frame.

### Bots

A bot plays a level in the player's place. **`Docs/Bots/` is the record** — `README.md` for what is
true of every bot, then one file per bot (`REFLEX_BOT.md`, `WARM_BOT.md`). Read it before touching
any of this; only the load-bearing shape is repeated here.

- **`BotKind` (SDK) names WHO plays** — `None`/`Reflex`/`Warm`, `byte`, `None = 0` so an older
  settings file needs no migration. **The version is never in the enum**: it lives in the display
  name ("Reflex Bot v1"), because a member is what the player CHOSE and a version is what the
  implementation currently IS. **A RUN is the only place the choice lives** (`LevelPlayerInfo.Bot`,
  picked beside lives and speed) — a run is the unit a player compares in. The editor's preview
  player keeps a plain `bool` (`EditorPlayerSettings.BotControl`) because only the reflex bot fits
  that screen: it needs nothing prepared and survives a scrub, where a baked route has nothing to
  replay while the level changes under it. `EditorAvatarService` maps the bool to `BotKind.Reflex`.
- **`IBotDriver` (`Services.Root/Services/Bots/`) is the whole contract**: `Invalidate()` and
  `bool TryGetInput(controller, out input)`. **`false` is a legal answer** — the player keeps their
  own device for that frame — which is what lets a kind ship before its implementation does, and what
  a bot whose preparation was cancelled says. `BotService` is the dispatcher and the only thing that
  knows there is more than one bot: it owns the per-frame cache, every invalidation subscription, and
  the laziness that keeps a session which never autoplays from allocating anything.
- **`IBotPrebake` is an OPTIONAL capability beside that contract**, not a second half of it: a bot
  with work to do before the run implements it too, and `BotService.PrepareAsync` type-checks. Only
  the warm bot does. **`Services.Game`'s `GameEntryPoint` is the one place it is called** — between
  the level being built and the game screen being shown — which is what makes "the warm bot bakes in
  normal play only" a fact about the call graph rather than a flag: `PlayerService` is shared with
  the editor and must not pay for it. Playback is paused across the bake and the level restarted
  after it, since both load paths end in `Restart` and `PlayerService` ticks whether or not a screen
  is drawn.
- **The loading screen learned a percentage and a Cancel, for that stage alone.**
  `LoadingStage.Baking` is the first stage with an honest fraction behind it (slots swept out of slots
  to sweep), so `ILoadingProgress.ReportProgress` lets a stage OFFER a number and every other stage
  declines by never calling — an ordinary load looks exactly as it did. Cancel rides on the session
  (`LoadingScreenService.Begin(stage, Action)`), so the button cannot outlive what it cancels, and it
  abandons the BAKE rather than the load: the player then steers.
- **One substitution point**, `BaseAvatarService.GetInput(AvatarController)`, and **two gates**:
  `AllowInput` is about the human's hands (a gizmo drag, a focused field), a bot answers to
  `AllowSimulation`.
- **A bot cannot cheat, by construction rather than by promise.** The only thing it may produce is
  one `AvatarInput` — the same struct a keyboard produces — so it has the same speed, dash, hitbox
  and damage a player has. Anything that would let a bot act outside that struct is a bug in this
  design, not a feature to add. **The numbers behind that promise are frozen** (`AvatarRules`, see
  "The avatar's movement" above), so "the same speed" no longer depends on what a settings asset
  happens to hold. The player is told this, and the four other promises, in
  `hint_menu_level-bot_*` and `guide_workflow_bot_*`.
- **Nothing bot-shaped goes into the simulation core.** `LevelPlayer.Simulate` has not gained a line
  for either bot, because the editor simulates while paused — anything folded in there is paid for
  on the one screen where bots are off by default.
- **Measured by `BotCorpusTests`** (`Services.Game.Tests`, the project's only PlayMode assembly):
  real levels the bot must clear untouched, kept outside git. A corpus run cannot be interrupted and
  belongs in a ParrelSync clone; its noise floor at three seeds is 1-3 hits, so **a count that moved
  is not a defect that was seen**.

### Statistics and progress

What a player has done, kept on disk. `docs/issues/STATISTICS_HISTORY.md` is the design record; the
folder `CLAUDE.md`s carry the rest.

- **`<persistentDataPath>/stats/` is a SIBLING of `levels/` and `backups/`**, for the reason backups
  already are: a level folder is a portable document that gets zipped, shared and deleted, and
  progress must survive that. Progress travelling *with* a level would also arrive already won.
  `statistics.json` is device-wide; `<LevelId>.json` is one level. Keyed by `LevelId` because
  `LevelMeta` has always declared it the thing scores attach to - a title is edited, translated and
  duplicated, an id is not.
- **One file per level, never one document holding all of them.** The menu needs a handful to draw a
  list and the game needs exactly one; a single document would be rewritten whole for every run of
  every level, putting the entire history at risk on each write.
- **A record is filed under a `RunProfile`** - lives, speed, checkpoints, bot. Three lives at half
  speed with a bot is not the same achievement as one life at double speed, and a single "best" over
  all of them is meaningless in exactly the cases a player cares about. `BestRun` carries none of
  those four numbers; the key does.
- **An editor run COUNTS but never RECORDS.** It plays a level that exists only in memory and
  differs from the file on disk, so a record set on it is reproducible by nobody - but an author
  testing a ten-second passage starts it hundreds of times an evening, and folding those into
  `Attempts` would make the clear rate meaningless for everyone. The menu background arena is
  excluded structurally instead: it runs in `MenuScope`, and the collector exists only in
  `GameScope`.
- **Three traps in the player lifecycle shape the collector**, all invisible from outside:
  `LevelStopped` fires on a RESTART (so the close is deferred one frame - a `LevelStarted` arriving
  first means restart); a DEATH does not end a run under the default settings (the level rewinds to
  its checkpoint and play continues, so deaths come from `GameDeath`, progress is a MAXIMUM, and
  lives are read at the close); and an Editor->Game round trip never initializes the level, so
  nothing may hang off `LevelInitialized`/`LevelDisposed`.
- **Everything decidable is pure** (`Services.Shared/Statistics/`: `RunAccumulator`, `RunSnapshot`,
  `StatisticsMath`), because the service driving it lives in `Services.Game`, whose only test
  assembly is the PlayMode bot corpus. The services above it hold wiring and nothing else.
- **Time is REAL seconds.** The level clock is bent by the launch speed and by the checkpoint ramp,
  so it answers "how much level was played" rather than "how long the player sat there".
- **The store does not use `FileLoaderService.DebounceSave`**, which holds one process-wide
  `CancellationTokenSource` and cancels it before writing - reaching the token a different caller is
  already writing under. It writes through `SaveAtomic` (temp file plus `File.Replace`) on its own
  token: time enters the model every second, the disk every thirty, plus immediately at the end of a
  run, on a screen swap and on `Application.quitting`.
- **Both of them can now be DELETED, and both outliving the level is exactly why.** A level is
  removed from either browser through `Services.Root`'s `LevelDeleteService`, and the confirmation
  (`Services.Shared`'s `LevelDeleteView`, the one delete window in the game) carries two toggles,
  both **off** by default - taking the statistics and taking the backups are second decisions, not
  consequences. What is left behind when they are not ticked is swept by **Settings > Other**, whose
  four buttons are `LevelCacheCleanupService`: the orphaned half of each store, or the whole of it.
  An orphan sweep REFUSES on a scan that found no levels at all, since that is what a folder not yet
  mounted also looks like.
- Player-facing surface: the result panel (authored long ago and empty until now), a progress badge
  on level cards **in the menu only** - the editor hands the shared browser no progress source and
  therefore opens no statistics file at all - a record block on the level screen that follows the
  selected launch options, and Settings > Profile.

### The menu background

What the main menu draws behind its buttons is a **setting** with three values —
`UserSettings.Interface.MenuBackground` (SDK `MenuBackgroundKind`: `None`/`Shapes`/`Bot`), default
**`Bot`**. `Docs/issues/MENU_BACKGROUND_HISTORY.md` is the design record; `Services.Menu`'s own
`CLAUDE.md` describes what shipped.

- **The default plays itself.** `Bot` is a live **arena**: a real avatar, driven by the real reflex
  bot through the ordinary substitution point, dodging hazards emitted in real time. It is the
  project's demo of an **inframe level** — every hazard is an inframe object carrying a real
  `ColliderId`, with no file, no authored content and no `Level` behind it.
- **It still loads an empty level, and only for the AVATAR.** `PlayerService.AllowInput` (without
  which `BaseAvatarService` never asks a bot for a frame), `LevelSimulated`, an advancing clock and
  `AddCompositeShapes` (what makes a preset `ShapeId` usable as a hitbox) all come from
  `_data.levelInitialized`, and `InitLevel` is the only thing that sets it.
- **The bot there is REACTIVE, not predictive, and that is a property of inframe data.** An inframe
  object holds exactly one keyframe per field, so it stands in the same place in every built future
  frame and the reflex ring sees K identical snapshots. The menu therefore runs
  `ReflexProfile.MenuArena` — `RingSlots` forced to **1**, so no future frame is ever built and the
  ring is one grid instead of thirty — and the content is tuned for a dodger with no lead time:
  slow, sparse, a hard concurrency cap, and growing hazards it can always simply walk out of. A hit
  is decorative (`LifeCount` 0, nothing subscribed to `GameDeath`).
- **`ToRuntime` takes a `ReflexProfile`, not a bool.** `Game` resolves to the shipped numbers,
  `EditorPreview` keeps `EditorHorizonScale`, `MenuArena` is the above; which one applies is read off
  `LevelPlayerInfo.LaunchSource` and from nowhere else. `GamePlayer.Tests`' `ReflexProfileTests` pins
  that `Game` did not move.
- **`Shapes` is the old field of rotating shapes** and remains the standing overdraw stress scene —
  one dropdown away rather than gone.

### Shapes and the two render paths

What used to be a `TextureObject` — a quad with a shape painted into its texture — is now a
`ShapeObject` with **real geometry**. The rename is project-wide and breaking by decision; no
migration, no compatibility shim. The `ObjectType` value and every persisted key stayed put, so only
names moved. Identifiers that genuinely mean a `Texture2D`/atlas/image (`TextureResourceId`,
`TextureRegistry`, `AddTexture`, …) deliberately **keep** the Texture name.

The motive is measured, not aesthetic: on an Adreno 618 the 1000-shape stress scene spends 95-97% of
GPU time shading fragments at ~60-70x overdraw, and a shape covered only 29.4% of its quad — the rest
was transparent padding thrown away by `clip()`, which also disables early-Z. Real geometry removes
the padding *and* the `clip()`, which is what makes an opaque path possible at all.

- **The 497 built-in shapes are GENERATED, not authored**, from four axes: a form (Square, Circle,
  RightTriangle, Triangle, then regular polygons 5-12 and 16), a sector (whole / half / quarter /
  eighth, with a second quarter where it is not a rotation of the first), a thickness rung (filled,
  T2, T4, T8, T16, T32) and an invert flag. `BH.SDK.Services.Shapes.ShapeCatalogService` owns which
  combinations exist and builds the geometry; `Core/Editor/Shapes/ShapePresetGenerator` bakes them
  into one asset and emits the `ShapeId` constants. Each entry is consumed twice: as a `Mesh` for
  rendering and as a triangle soup for collision.
- **A `ShapeId` IS its parameters**, one axis per nibble, so an id is decodable, a new side count or
  a whole new axis leaves every id already written alone, and nothing is renumbered by an insertion.
  The library this replaced numbered its 78 shapes by array position, which is why the change is a
  hard break: every retired id decodes to nothing on purpose. See `ShapeCatalogService`'s header for
  the six rules that keep the layout extensible.
- **Geometry is centred on its BOUNDING BOX, and a shape's centre of mass is a pivot.** Fitting each
  form by its bounds means every one measures exactly 1 across its longer axis and sits inside
  `[-0.5, 0.5]` — so the object's rect really is what it draws, which is what the editor's picking,
  gizmos and overlays already assumed. Rotating about the centre of mass instead is
  `alignment.equilateral3/5/7/9/11` and `alignment.rightTriangle`, offered as pivot presets on the
  Pivot field alone. Slices, rings and inversions of a form all share that form's own offset, so
  switching an object to a slice truncates it where it stands.
- **The game ships no texture of its own.** The shapes also existed as cells of a 2048 atlas, and
  that second copy is deleted — the atlas' preset tier, `TextureResourceId`'s 78 named ids and the
  bake's per-cell opacity measurement are all gone (`Core`'s CLAUDE.md, "The texture preset tier
  is gone"). Every texture a level sees is its own; the atlas and its `.psd` sources stay on disk,
  referenced by nothing.
- **A shape and a hitbox are the same kind of data**, so one id type (`ShapeId`, SDK) describes both,
  and `ShapeObject` carries **two** of them: `ShapeId` is what is drawn, `ColliderId` is what is hit.
  Neither derives from the other — a telegraph beam that is drawn but harmless, a hitbox simpler than
  the art it guards, and an invisible wall (`ShapeId` Null + a real `ColliderId`) are all ordinary
  authored content. Both resolve against the same two collections: the game's own presets, or
  `Level.Resources.CompositeShapes`, which is why a level-authored shape is usable for either or both.
- **`RectObject.Active` replaced `Visible`**, and it gates rendering *and* collision, inherited down
  the hierarchy. The old flag gated rendering only, so an object hidden in the editor went on killing
  the player.
- `ShapeObject.ShaderType` (`Auto`/`Opaque`/`Transparent`, SDK) picks the path; `Auto` resolves once
  at load under a hard contract — **it never changes how a level looks**, so anything unprovable
  resolves to transparent. Geometry is not an input: the resolver reasons about alpha only.
- Opaque and transparent shapes are separate entity archetypes sharing one partitioned index space,
  which is why nothing may loop `[0, shapeCount)` over shapes any more. See `GamePlayer`'s CLAUDE.md,
  "The opaque/transparent split".

### Loading a level's images

Every image a level carries is the author's own file (the game ships none), decoded at runtime by
`ImageConversion.LoadImage`. **How it is decoded is split in two, and the split is the design**: the
author says what the picture IS, the player's device says what to do with pictures of that kind, and
neither can express the other's half. A level has to play the same everywhere, so an author may not
author a device's memory budget; a player must never be asked what a picture depicts.

- **The author's half is six fields on `TextureResource`**, six independent axes, none of them a
  format, a size or a memory budget. `Kind` (SDK `TextureKind`: `Auto`/`Photo`/`Graphic`/`PixelArt`/
  `Gradient`) names what the picture is. `Alpha` (`TextureAlpha`: `Auto`/`Opaque`) answers the one
  question about it a device can read the file and still not know — `ImageHeaderReader` proves a
  file *cannot* be transparent, but proving an alpha channel that EXISTS is 255 everywhere needs
  every pixel read, which `Core`'s CLAUDE.md rejects, so the author is the only one who can say it.
  `Sampling` (`TextureSampling`: `Auto`/`Smooth`/`Sharp`) is whether the pixels are blurred together
  or drawn as hard squares. `Compression` (`TextureCompressionKind`: `Auto`/`Allow`/`Refuse`) is
  whether a lossy format may be used at all. `WrapU`/`WrapV` (`TextureWrapKind`: `Clamp`/`Repeat`/
  `Mirror`, **per axis**) say what lies past its edges, which is what finally makes
  `TextureResourceUV`'s tiling half mean something — that data always reached the shader as
  `_BaseMap_ST` while the decoder hard-coded `Clamp`, so tiling could only stretch an edge.
  Each is edited on the row in the editor's resources list and written by its own
  `OpLevelTextureResource*` operation. All are additive with a zero default except the wrap pair,
  which REPLACED a single `Wrap` under new keys (`wrap_u`/`wrap_v`) — so a level written before them
  reads back as `Auto`/`Auto`/`Auto`/`Auto`/`Clamp`/`Clamp`, and a level that had authored a repeat
  needs one re-save (Rule 11).
  **`Alpha = Opaque` is an unchecked CLAIM**, unlike `ShaderType.Auto`, whose contract is that it
  never changes how a level looks: a wrong one flattens an authored fade. The editor's per-row
  readout is what makes that visible rather than mysterious.
  **`Sampling` and `Compression` are the two halves `Kind` used to carry on its own behalf**, and
  splitting them out is what made a real case sayable: a photograph an author refuses to have
  compressed is not a `Gradient`, and a crisp hand-drawn sprite is not pixel art and must not lose
  its mip-maps for wanting hard edges. A kind still SEEDS both, so nothing authored before them
  changed.
- **The player's half is five settings** — `UserSettings.Graphics.Textures`
  (`TexturesGraphicsSettings`: `Compression`, `SizeLimit`, `Mipmaps`, `Filtering`,
  `CompressionQuality`), every one of them defaulting to `Auto` and resolving per platform: a phone
  compresses and caps at 2048, a desktop keeps the full image and caps at 4096, mip-maps are on
  everywhere, and sampling blends between mip levels. Read when a level's resources LOAD, so nothing
  pushes them the way `AntiAliasingApplier` pushes its own; the editor's Reimport button is what
  applies a change to an already-open level.
  **The last two used to be derived from the author's `Kind`, and only one of them belonged here**:
  the encoder's effort produces the same size in the same format either way, so all it costs is the
  player's own loading time. `Filtering` is SHARED, because its four members conflate two questions —
  sharp against soft is a look and costs the same on every GPU, so `Sampling` overrules `Point`,
  while bilinear against trilinear is a real device cost and stays the player's. `Auto` reproduces
  the old derivation exactly — except `Filtering`, which now resolves to Trilinear wherever mip-maps
  are on, a deliberate change from the Bilinear every level sampled with before.
- **The two meet in exactly one place**, `Core`'s `TextureLoadPlanner`, and its resolution order is
  itself the rule: player first, author second, header veto third, cross-field consistency last.
  **What the author may do to the player's answer differs per axis, and the three cases ARE the
  design**: a MEMORY axis (`Compression`) may only be REFUSED, never demanded, and the size cap may
  not be touched at all — that one is what bounds the worst case a level can inflict on a device; a
  LOOK axis (`Sampling`) wins outright, because point and bilinear cost the same silicon so there is
  no budget to protect; a COMPOSITION axis (the wrap pair) has no player half at all. Mirrored across
  the split, the encoder's EFFORT is the player's alone. The one veto a kind still owns by itself is
  **mip-maps** — a lower mip level is a blurred copy, which is exactly what `PixelArt` exists to
  forbid — and `Auto` on the two split axes is where its old vetoes live on as a seed.
  **An author refusing compression everywhere is a known cost**: it quadruples a phone's texture
  memory and only the cap still holds. That was already reachable by calling everything `Gradient`
  and is now reachable honestly, which is the trade a look-and-content vocabulary buys.
- **SAMPLING AND RESAMPLING ARE TWO QUESTIONS**, and conflating them is the defect that split
  fixed. `TextureLoadPlan.Filter` is how the finished texture is drawn (the player's `Filtering`,
  overruled by the author's `Sampling`); `Resample` is how it is filtered while being RESIZED, and
  that one answers to `Kind == PixelArt` and to nothing else. They were one member only while the
  sole producer of `Point` was `PixelArt` — the moment a player could choose Point globally,
  `TextureDecoder.Repack` would have taken the direct-blit path on a photograph, keeping one pixel in
  sixteen going 4096 → 1024, which is aliasing the mip chain then cannot repair. **`Sampling.Sharp`
  is deliberately NOT wired to `Resample` either**, for the same reason: refusing to be averaged is a
  property of pixel art, while asking for hard pixels on screen is a look.
- **The plan reaches a loader through `ResourceContext`**, which carries the player's settings as a
  LIVE reference into `UserSettings` (so a change is picked up by the next load with nothing to push)
  plus the one resource's `TextureAuthoring` — the author's six answers as one value — spliced in
  per resource by `RegistryManager`. Addressables ignore it: a shipped asset's format was decided by
  its importer.
- **`Core`'s `TextureDecoder` executes it**, and three measured facts shape what it does
  (`Core.Tests`' `TextureDecodeContractTests` pins all three): `LoadImage` picks the format from the
  CONTAINER, so every PNG decodes WITH an alpha channel whether or not it uses one; `Compress` picks
  BC1 or BC3 from whether the source had alpha; and `Compress` on a side that is not a multiple of
  four does **nothing at all** except log an error. So an opaque PNG is repacked into an alpha-less
  format — which is the one change here that is not a quality trade at all, since an alpha channel
  is exactly what forces a shape onto the transparent path — and a size is rounded before
  compressing.
- **What an image actually BECAME is derived and never stored** (`Core`'s `TextureLoadReport`,
  shown per row behind the editor's resource foldout). Every failure mode here is silent on screen —
  a level that quietly loaded at half its authored resolution, one whose compression was
  unavailable, one whose transparency was thrown away on a wrong `Opaque` claim — and all three look
  exactly like a level that loaded normally. Both halves of the answer are already in hand wherever
  it is asked (the file is on disk, the texture is in `TextureRegistry`), so it reads them and
  formats; a report recorded at decode time and threaded back would be one more thing that can
  disagree with what it describes. It takes no `Texture2D` and no `Profiler`, which is what makes it
  testable.
- **`ImageHeaderReader` answers "can this file be transparent" from 33 bytes**, without decoding.
  Content is deliberately never scanned: reading every pixel of every user image at load is the cost
  `Core`'s CLAUDE.md already rejected, while the header is free and correct for the case that
  matters.
- **Nothing keeps a CPU copy any more.** Every path ends at `Apply(false, true)`, which halves what
  an image costs on its own, and no consumer needed one: the generators' pixel input goes through a
  blit and a readback instead.

### Prefab system

Levels support reusable **Prefabs**: a `Prefab` resource (`Level.Resources.Prefabs`) holds its own
template `Objects`/`ObjectIdCounter`, and a `PrefabObject` placement instantiates one into a level
(or into another `Prefab`'s own template, nested). Placement is *materialization*, not load-time
resolution: `Core`'s `PrefabMaterializer` writes real, permanent, positively-id'd copies of the
template's objects directly into the hosting scope's `Objects` dictionary the moment a placement's
`PrefabId` is set (`GameEditor`'s `OpLevelObjectPrefabId`) — `LevelStateBuilder` never resolves
placements at level-load time, so a materialized child is an entirely ordinary object by the time a
level loads. Editing the template later re-propagates via `PrefabMaterializer.Resync` to every
placement referencing it, including nested ones (up to `ResourceSettings.Prefabs_MaxInheritanceLevel`).

A placement can diverge from its template through **per-instance overrides**: `PrefabObject
.Modifications` (`Dictionary<ModificationKey, Modification>`, SDK) records "in this placement, that
template object's that field is this value instead", keyed by the *template-inner* `ObjectId` + a
`[JsonProperty]`-name field path so the key survives re-materialization. `PrefabMaterializer
.ApplyModifications` re-applies them on top of a fresh template copy after every materialize/resync;
`GameEditor`'s `ModificationRecorder` (+ each operation's opt-in `ModificationPath`) is what records
one whenever a direct edit lands on a materialized child outside Prefab Mode. Editing the *template*
(inside Prefab Mode) records nothing — that's a template change, not an override.

A placement is created either empty (`Add Prefab`, the author picks the template afterwards in the
Inspector) or already pointing at a template (**Place Prefab**, in the viewport's context menu and the
command palette). The second is what makes the **device-wide prefab library** usable in one gesture:
the prefab picker offers it as its own tier (`SearchOrigin.Library`), and choosing an entry from it
imports the resource, creates the placement and materializes the template as ONE undo step - see
`Services.GameEditor`'s CLAUDE.md under "Search". The library remains the only cross-level sharing
mechanism a prefab has, since prefabs have no game-defined preset tier.

The in-game editor exposes this as **Prefab Mode**: `Services.GameEditor`'s `PrefabModeService`
repoints `GameData.ActiveObjectScope`/`ActivePrefabId` at a template — reached either through a
placement that references it or straight off the level's prefab list (no
synthetic `Level`/isolated undo stack) — so every existing operation/view keeps working against
whichever scope is currently active — see `GameEditor`'s own CLAUDE.md ("Prefab Mode /
`TargetScope`" section) for how `LevelEditorOperation.TargetScope`/`TargetCounter` thread this
through the operation/undo-redo layer, and `Services.GameEditor`'s CLAUDE.md for the UI side
(`InspectorPrefabView`, `PrefabTimelineView`, `LevelPrefabsService`, the device-wide
`PrefabLibraryService` in `Services.Root`). Nested Prefab Mode (editing a nested placement's own
template while already inside another Prefab Mode session) isn't supported yet.

**Flattening is the inverse of placing, and it is bookkeeping removal rather than a rebuild.** The
link to the template goes, every object the placement materialized stays exactly where it is as an
ordinary object, and the templates stay in `Level.Resources.Prefabs`. It costs nothing to do because
materialization is not lazy — the copies are already permanent, positively-id'd objects, and a
placement's `Modifications` are applied ONTO them, so dropping the table loses no authored value. The
placement itself becomes a plain `RectObject` under the same `ObjectId`, which is what keeps its
children parented and its transform composing. **Nothing about the level looks different afterwards**,
which is exactly why every surface confirms first.

**A flatten always takes the placement's whole CHAIN of `PrefabObject`s, and that is correctness, not
a convenience.** A template holding a nested placement materializes FLAT, so the nested placement
arrives in the host as an ordinary entry that is still `PrefabObject`-typed while its `ObjectIds`
names ids in the template's own scope; `PrefabMaterializer.FindPlacements` skips it only because its
id appears as a value in the outer placement's table. Break that and the next resync writes over
unrelated host objects, silently.

Three pieces: `BH.SDK.Utils.PrefabFlattenUtils` (the pure half — which objects one flatten touches,
and what a flattened placement becomes), `GameEditor`'s `OpLevelObjectPrefabFlatten` (one placement,
undoable, never calling the materializer), and the SDK generator **`mod_prefab_flatten`** (the whole
scope at once, with opt-in switches for the level's own templates and for sweeping templates nothing
references any more — both level-scope only, both off by default). `Services.GameEditor`'s
`PrefabFlattenService` is the one place the editor flattens from, shared by the inspector button, the
hierarchy's context menu and the command palette, and it owns the confirmation all three show.

### Level packages: import, export and password protection

A level is a folder of files, and a **package** is that folder made portable. Three artifacts, and
the test of each is that something other than this game opens it: `<name>.tar.gz` (`tar -xzf`,
Explorer, 7-Zip), `<name>.tar.gz.gpg` (`gpg -d | tar -xz`), and — for a level protected on disk —
`level.json.gpg` (`gpg -d`). **Open standards only**; an in-house container was designed, rejected by
the author and recorded as rejected. The whole design record, including what ZIP bought and what was
given up with it, is `docs/issues/PACKAGE_HISTORY.md` — read it before touching any of this.

- **The SDK owns the format and nothing else.** `Services/Content` (`IContentStore`, rooted by
  construction — a directory or memory), `Services/Archive` (tar.gz), `Services/Crypto` (OpenPGP
  symmetric, SEIPD v1 because GnuPG does not implement RFC 9580) and `Services/Package` (what a
  package contains, written and read). Which folder the author picked and which thread the
  compression runs on are the host's, which is what lets the same classes serve the editor and a
  future server.
- **The "SDK reads no files" rule is lifted.** Several headers used to state it as a motive and have
  been corrected; `Interop/AfterBeat` still reads none, and says so about itself alone.
- **Composition is computed from the MODEL, never from a directory listing**, and a resource living
  outside the level folder (`AbsolutePath` — what creating a level around a song produces) is
  **collected** into the package with its key rewritten, on a `Level.Copy()`. Otherwise the commonest
  way to start a level exports silently mute.
- **Only `level.*` is ever encrypted.** The metadata, the cover and the media stay readable so a
  browser draws the card without the passphrase; what is protected is the content. A protected level
  is `level.json.gpg`, the inner extension kept because it answers "which `SerializationType`" with
  no header byte — and `FileLoaderService.DeleteOtherFormats` sweeps those twins, or removing
  protection leaves a file that asks forever for a password that no longer exists.
- **The passphrase lives in RAM for the session** (`Services.Root`'s `LevelProtectionService`,
  `char[]`, never serialized or logged), asked once by whichever level browser is open, before the
  scope switch.
- Import is a level generator (`gen_level_package`) for the same reason the Afterbeat import is one;
  export is a host service, since it consumes a level and writes files.

### Level data / SDK

Level format models, serialization, validation rules, and Roslyn source generators live in `Assets/Plugins/BulletHeroSDK` (namespace `BH.SDK.*`), a separate git submodule/repo (`vertoker/bullet-hero-sdk`) — see Rule 4. Check its own README/TODO before making structural changes, and prefer editing the submodule's repo directly over patching it in place here.

**Every model's `IModel<T>` contract is GENERATED, and so are both of its codecs.** A model file holds
its members, its constructors and whatever is genuinely its own; `Copy`/`Clone`/`Reset`/`Update`/
`Pull`/`Equals`/`GetHashCode`, the `.blob` `Write`/`Read` and the JSON `WriteJson`/`ReadJson` are all
written by `BH.SDK.Roslyn`'s `ModelGenerator` for every type carrying `[GenerateModel]`. Adding a model means writing
`[GenerateModel] public sealed partial class`; adding a member means adding the property. Three
types opt out on purpose and say why in their own headers (`FrameSpan`, `ModificationKey`,
`Modification`). The generator REFUSES rather than degrades: a member it cannot encode, a type that
forgot `partial`, a base it does not also own are all errors naming the thing, because a member
quietly missing from one of seven bodies is the defect it exists to end.

**The rule walk is generated too, and it is the SECOND generator rather than a part of the first.**
`BH.SDK.Roslyn`'s `ValidationGenerator` writes a `Validate` for every `[RuleContainer]` type - 200 of
them - so `RuleAnalyzer` stops reading properties by reflection; `RuleWalk.Node` dispatches through
`IValidatable` and falls back to the reflective walk for anything without one. Two facts to carry
into any work on it, both measured rather than assumed: **validation runs on the EDITOR's load path
only** (`Core`'s `LevelLoaderService` defaults `LoadLevel` to `LevelValidation.Skip` and
`LoadLevelProtected` to `Report`), and the speedup is **1.9x, not the order of magnitude `.blob`
bought** - three quarters of it came from hoisting `rule.IsValidType` off the per-node path rather
than from generating anything. `[RuleContainer]` is INHERITED while `ForAttributeWithMetadataName`
sees only DECLARED attributes, which is the one trap in the arrangement. See the SDK's own
CLAUDE.md, "Rules & validation".

**A level has two formats and `.blob` is the fast one.** `level.json` stays the readable, diffable,
portable one and is what the project's longevity promise is about; `level.blob` is the same data
through the generated codec, and the difference is measured on the real corpus rather than
estimated — volcano (15.7 MB, 19 341 objects) reads in **203 ms against JSON's 9 946 ms**, writes in
147 ms against 9.6 s, and occupies a third of the bytes, round-tripping `Level.Equals`-identical.
**The `.json` path is generated too**, and its acceptance test is that the format did not change by
one byte — checked against the corpus, volcano included. Reading one is six times faster (11 249 ms
to 1 837 ms); writing is unchanged, because reflection dominates reading while writing is the text
writer, which both paths do identically.

**BSON is gone** (it was never the fast format — 5% faster to read, 30% larger to write) and so is
the level cache it stood in for: a side-car has to decide when it is stale, while a format cannot
disagree with the file because it IS the file.

**The Roslyn half is compiled separately and must be rebuilt by hand.** `Roslyn/` holds real,
running analyzers and incremental generators (`BH.SDK.Roslyn`), and Unity loads them only as the
built `.dll` sitting in the SDK root — the asmdef beside the sources (`BH.SDK.Roslyn.Src`)
exists so the IDE resolves them and is used by nothing else. Editing a source there and refreshing
does **not** change what the compiler runs; `Tools/BH.SDK.Roslyn/Build Analyzer` does (Rule 7's
second standing exception says to just run it). `Assets/Plugins/BulletHeroSDK/Roslyn/README.md` is
the record: why the artifact lives in the SDK root (analyzer scope follows asmdef REFERENCES, not
folders), why `Refs/` is installed rather than committed, and which Roslyn version the Editor binds
against. The tooling itself ships with the SDK, in `UnityExtensions/Editor/`.

### Localization

**Any task touching UI strings, localization keys, the string table, the localization CSV or the
Google Sheet starts by reading `Assets/Addressables/CLAUDE.md`.** It carries the key grammar, which
of the three copies is authoritative, the sync tool, and a list of traps that have already cost a
session each — including two (`GetLocalizedString` never returning null for a missing key, and
`Csv.Export` silently corrupting an entry whose key is empty) that fail quietly rather than loudly.

Note that a LEVEL's own strings are a different system entirely — inline per-language text with no
keys, resolved through `BH.Core.Services.LocalizationService`. That file explains the split.

### Third-party & vendored code

- **Git submodules** (see `.gitmodules`): `Assets/Plugins/BulletHeroSDK`, `Assets/Plugins/UnityIntervalTree`, `Assets/Plugins/UnityCollisionDetection2D` — separate repos, all owned by the same author. Changes meant to be reusable belong upstream, not as local patches.
- **Vendored (non-submodule) plugins**: `Assets/Plugins/SimpleUITK` (the `RegisterView`/`RegisterViewUnmanaged`/`ViewManager` helper used by every scope), `Assets/Plugins/URPGlitch` (backs the two Glitch post-processing effects, see `GamePlayer`'s `PostProcessingProvider`), `Assets/Plugins/StandaloneFileBrowser` (native OS file-picker, used by `Services.GameEditor`'s `FileSystemService`).
- **Package manager deps** (`Packages/manifest.json`): VContainer (DI), UniTask, UniRx, NaughtyAttributes, UniText (`media.lightside.unitext`, via a custom scoped registry), Addressables, `Unity.Entities`/`Entities.Graphics`, Input System, URP, VFX Graph.
- **NuGet deps** (`Assets/packages.config`, installed by NuGetForUnity into `Assets/Packages`): `Newtonsoft.Json.Bson` (the SDK's BSON half), `BouncyCastle.Cryptography` 2.7.0 (OpenPGP — pure managed, AOT/IL2CPP-safe) and `SharpZipLib` 1.4.2 (tar; gzip comes from the BCL). Both crypto/archive packages must resolve their **zero-dependency** target folders — netstandard2.0 for BouncyCastle, **netstandard2.1** for SharpZipLib, whose netstandard2.0 group would pull `System.Memory` and `System.Threading.Tasks.Extensions`; the latter defines `ValueTask` a second time and breaks the build with `CS0433`. `Assets/link.xml` preserves both assemblies whole, since BouncyCastle resolves its algorithms by name and the Android linker cannot see that. `com.unity.sharp-zip-lib` was removed from `manifest.json` when this landed — it was never referenced.
- FMOD and HotReload csproj files exist at the repo root but are not currently wired into `Assets/Code` — don't assume they're active integrations.

## Conventions

- Log via `BH.Shared.Logging.BHLogger`, not `Debug.Log` directly (it handles Editor vs. Android/runtime formatting).
- Events go through UniRx (`private readonly Subject<T> _x = new(); public IObservable<T> X => _x;`), not plain C# `event Action<T>` — this is the pattern used everywhere across `Services.*`/`GameEditor` (`SelectionService`, `LevelTimelineView`, etc.). Dispose the `Subject`s alongside the rest of the type's own disposables (e.g. in `DisposeImpl`/`Dispose`).
- New gameplay/editor features that need DI should register in the relevant `*Scope.cs`, not resolve services manually.
- New asmdef reference changes should go through the AssemblyBuilder assets in `Assets/Code/Architecture/` (Unity Editor menu tool) rather than hand-editing generated `.asmdef` GUID lists, to keep the two in sync.
- Prefer generic/data-driven implementations over per-level or per-pattern special cases, in line with the "engine, not just a game" goal (see Project overview).
- **Anything that WRITES takes the single busy slot** (`Services.Shared`'s `BusyGateService.TryEnter`, `using` the handle), whether it goes through `EditorService` or does its own file IO in a view — a second press is then dropped silently instead of starting a concurrent write against the same path. Greying the button (`BusyButtonView`) is an affordance on top of that and never a substitute: a shortcut and the command palette reach the service without one. `BH.Shared.Async`'s `AsyncRunner` is **not** a guard either — `CallAsync` cancels the run in flight and starts another. See `Assets/Code/Services/Shared/CLAUDE.md`.

## Testing

- Structured project-owned test assemblies exist per-layer, all NUnit and all `defineConstraints: UNITY_INCLUDE_TESTS`: `Assets/Code/Shared/Tests` (`Shared.Tests.asmdef`), `Assets/Code/Core/Tests` (`Core.Tests.asmdef`), `Assets/Code/GamePlayer/Tests` (`GamePlayer.Tests.asmdef`), `Assets/Code/GameEditor/Tests` (`GameEditor.Tests.asmdef`), `Assets/Code/Services/Shared/Tests` (`Services.Shared.Tests.asmdef`), `Assets/Code/Services/GameEditor/Tests` (`Services.GameEditor.Tests.asmdef`), `Assets/Code/Services/Root/Tests` (`Services.Root.Tests.asmdef`), `Assets/Code/Services/Menu/Tests` (`Services.Menu.Tests.asmdef`), `Assets/Code/Specifics/Shared/Tests` (`Specifics.Shared.Tests.asmdef`), plus the SDK's own `Assets/Plugins/BulletHeroSDK/Tests` (`BH.SDK.Tests.asmdef`) and `Assets/Plugins/BulletHeroSDK/UnityExtensions/Tests` (`BH.SDK.UnityExtensions.Tests.asmdef`). All of those are **EditMode**; `Assets/Code/Services/Game/Tests` (`Services.Game.Tests.asmdef`) is the one **PlayMode** assembly in the project — the bot corpus, see "Bots" above and that folder's own `README.md`. Copying an EditMode asmdef to make a PlayMode one silently loses `[UnityTest]`. **Four assemblies have no test project of their own and three of them need none**: `Core.Editor` is already referenced by `Core.Tests` and `Services.Editor` by `Services.Shared.Tests`, so their tests go there rather than into a new assembly; `Specifics.Android`/`Specifics.Steam` cannot be tested at all (live client and JNI — their pure halves are in `Specifics.Shared.Tests`); only `Shared.Editor` (three `PropertyDrawer`s) is reachable from nothing. Where a genuinely new assembly IS needed, per Rule 5 write the test file in a local `Tests/` folder anyway and ask the author to add the `.asmdef`. **A `Tests/` folder without its own `.asmdef` compiles INTO the assembly above it**, which drags NUnit into a runtime assembly and breaks the build — so that ask blocks the file rather than merely delaying it.
- **`Services.Shared.Tests` also carries the project-wide localization locks**, which is worth knowing before adding a reference to it: `LocalizationCoverageTests` reads files only, `LocalizationTableTests` opens the string table and calls `Services.Editor`'s own audits. That assembly is `includePlatforms: ["Editor"]` and references `Unity.Localization`/`Unity.Localization.Editor`/`Services.Editor` for exactly that — added through the AssemblyBuilder asset, never by hand. See `Assets/Code/Services/Shared/CLAUDE.md` and `Assets/Addressables/CLAUDE.md`.
- `Assets/Code/Test/` contains ad-hoc manual/PlayMode test scripts (no asmdef, compiled into the default assembly) — not an automated suite.
- Submodule plugins ship their own tests (`BH.SDK.Tests`, `vertoker.UnityIntervalTree.Tests`, `vertoker.CollisionDetection2D.Tests`).
- **Goal**: most of the codebase should end up covered by tests. Whenever a change or new solution can reasonably be tested, write the tests in the corresponding assembly.
- **Location**: put new tests in that assembly's own `*/Tests/` directory (e.g. `Assets/Code/Core/Tests/`). If that directory (or a `*.Tests.asmdef` for it) doesn't exist yet, create the directory and test file anyway — don't skip writing the test over a missing folder/asmdef — but also ask the author to add the proper `*.Tests.asmdef`, since only the author creates assembly files (Rule 5).
- **Coverage priority** (soft priority, not a hard gate — use judgment):
  1. Data models (external classes and internal structs), generic data collections, and plain extensions/math functions — anything that doesn't directly touch Unity.
  2. Jobs not tied to `Providers/` — Unity-touching but still testable in isolation.
  3. Services and operations (DI-dependent code — `Services.*`, `Core/Services`, `GameEditor` operations).
  4. Everything else.

### Test metadata — mandatory, no exceptions (Rule 8)

**Every `*/Tests/` folder owns a `Metadata.cs`.** It's a verbatim copy of `Assets/Plugins/BulletHeroSDK/Tests/Metadata.cs`; only two things change — the `namespace`, and `Category.Self`, which is that namespace minus the trailing `.Tests` (`BH.Shared.Tests` → `"BH.Shared"`, `BH.Services.GameEditor.Tests` → `"BH.Services.GameEditor"`). The formula is restated as a comment in the file itself; keep it there. A new test folder gets its `Metadata.cs` before its first test, not after.

**Every test method carries exactly three attributes**, between the test attribute(s) and the signature:

```csharp
[Test]
[Author(Metadata.Author.Vertoker)]
[Category(Metadata.Category.Self)]
[Category(Metadata.Category.Normal)]
public void Foo_DoesBar() { }
```

- `[Author(Metadata.Author.Vertoker)]` — authorship, identical on every test.
- `[Category(Metadata.Category.Self)]` — which layer the test belongs to, so one filter can select or exclude a whole assembly's worth.
- `[Category(Metadata.Category.<difficulty>)]` — exactly one difficulty, never two, never none.

Order matters for readability, not for NUnit: `[Test]`/`[TestCase]`/`[TestCaseSource]`/`[UnityTest]` stay on top (adjacent to nothing in particular), the three metadata attributes sit directly above the signature. Parameterized tests get one set for the whole method, not one per `[TestCase]`.

**A parameterized method carries `[TestCase]` ALONE — never `[Test]` as well.** NUnit reads the bare `[Test]` as a case with no arguments and errors on the method, so the two together do not merely read oddly, they fail to run. `Services.Shared.Tests`' `AvatarDashInvulnerabilityTests` is the shape to copy.

**Difficulty scale** — runtime cost first, setup weight second:

| Category | What lands here |
|---|---|
| `VeryEasy` | Pure arithmetic/struct logic. No allocation, no Unity objects, microseconds. |
| `Easy` | A handful of asserts over small managed objects or one small native collection. |
| `Normal` | Native collections with an `Allocator`, `GameObject`/UI Toolkit elements, editor operations, loops over dozens of items. |
| `Hard` | Defragment/growth paths, randomized or invariant-sweeping runs, disk IO, whole-model serialization or validation. |
| `Extreme` | Stress runs over thousands of elements, a full `Level` round trip, or anything a corpus drives. |

Judge per test, not per file — a randomized stress case inside an otherwise `Easy` fixture is `Hard` on its own.

**`Extreme` is also a MEASURED threshold, not only a shape: over five seconds is `Extreme`, whatever the test looks like.** The categories are this project's only mechanism for keeping a slow test out of a fast lane (see below), so the line has to be a number rather than a judgment — a test that crosses it gets promoted even when nothing about it reads as stressful, and a fixture whose cases sit either side of the line splits across two categories. Measure before promoting: `run_tests(include_details: true)` reports `durationSeconds` per test.

The difficulty constants carry an ordinal prefix in their *string* value (`VeryEasy = "1_very_easy"` … `Extreme = "5_extreme"`) purely so the Test Runner's category dropdown lists them cheapest-first instead of alphabetically. Code always refers to them by member name (`Metadata.Category.Hard`), never by the literal — the prefix only matters where the raw string surfaces, i.e. a category filter.

**Categories are the only mechanism used to mark heavy tests.** `[Explicit]`, `[Ignore]`, and `[ConditionalIgnore]` are deliberately not used — a test that never runs rots silently, whereas a categorized one stays in the suite and is merely filtered out of the narrower run modes. Filtering: the Test Runner's category dropdown, `-testCategory "4_hard"` / `-testCategory "!5_extreme"` in batch mode, or `run_tests(category_names: [...])` over MCP (include-only — it has no exclude parameter).

### The four run modes

**There are FOUR modes, and which one applies is decided by what the session is DOING** — not
per task by judgment, and not by how risky the change feels. Picking by feel is how a session ends
up either running the whole suite after every edit (and then, when that costs minutes, running
nothing at all) or shipping a task having exercised one assembly.

| Mode | Scope | Taken when |
|---|---|---|
| **Pinpoint** | only the tests this session itself wrote or edited | while writing code — every iteration |
| **Pinpoint assemblies** | every test in the assemblies those tests live in, minus `5_extreme` | the final run of a task |
| **Broad** | every project assembly, minus `5_extreme` | by necessity, on Claude's own call |
| **Everything** | every assembly, every difficulty | ONLY with the author's explicit permission |

**Pinpoint** is `test_names` and nothing else — a fixture name is usually the right granularity:

```
run_tests(mode: "EditMode", test_names: ["BH.Core.Tests.FrameSpanTests"])
```

**Pinpoint assemblies** is those tests' own assemblies at every difficulty but the last:

```
run_tests(mode: "EditMode",
  assembly_names: ["Core.Tests", "..."],
  category_names: ["1_very_easy", "2_easy", "3_normal", "4_hard"])
```

`run_tests` has no exclude parameter, so "everything but extreme" is spelled by listing the other
four categories. **`5_extreme` stays out even here — unless the session WROTE one**, in which case
that test is pinpoint work and runs by `test_names` whatever its category says.

**Broad** is the same category list over all eleven EditMode project assemblies: `Shared.Tests`,
`Core.Tests`, `GamePlayer.Tests`, `GameEditor.Tests`, `Services.Shared.Tests`,
`Services.GameEditor.Tests`, `Services.Root.Tests`, `Services.Menu.Tests`,
`Specifics.Shared.Tests`, `BH.SDK.Tests`, `BH.SDK.UnityExtensions.Tests` — the ones whose `Self`
category is `BH.`-prefixed, which is
the same set expressed as a layer filter instead of an assembly one. Take it when a change
plausibly reaches past the assemblies it was made in: a model, a rule, a shared service, an SDK
contract. That call is Claude's and needs no permission, only a reason to state.

**Everything** — every assembly at every difficulty, `Services.Game.Tests` included — is the
author's to ask for. **That assembly is on no other mode's list on purpose**: it is PlayMode, every
case is `5_extreme`, one run plays whole levels end to end, and it belongs in a ParrelSync clone
with `Assets/Code/Services/Game/Tests/README.md` read first.

**`5_extreme` on its own is Claude's to run without asking** — by necessity, never by routine. A
change to SDK serialization, crypto, packaging or AfterBeat interop, or to `Core`'s
file/envelope/backup services, is a change to exactly what those fixtures cover, and running them
then is the whole point of their existing.

The two filter kinds **AND** across each other and **OR** within one, and both are needed:
`assembly_names` alone drags the heavy tests back in, `category_names` alone pulls the vendored
packages in. Fixed overhead per run is a couple of seconds, so narrowing is nearly free.

Everything under `vertoker.*` (`vertoker.UnityIntervalTree`, `vertoker.CollisionDetection2D`) stays
out of every routine run: vendored packages with their own repos and release cycles, stable, and
they don't change when project code changes. Run that package's assembly on its own when its own
code was touched.

Every project test assembly also carries a `BH.`-prefixed `Self` category, for when a run needs to
be filtered by layer instead of by assembly.

## Verification

Automated tests are Claude's to run via `unity-mcp` (Rule 7) — run them after a change that touches tested code and report the actual numbers. Everything the suite can't answer (does it *look* right, does it *feel* right, does it hold up in Play mode) stays with the author, so still end each task with explicit, concrete steps to check it by hand: which scene/screen to open, what to click, what output/behavior confirms success. There is no separate lint/format command; code style is enforced via ReSharper/Rider `.DotSettings` files checked in alongside each `.csproj`.
