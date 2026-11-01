# Screen orientation

Split out of the project's root `AGENTS.md`, which keeps the summary and links here.

The player can turn the phone over and keep playing, and every screen except the editor lays itself
out for whichever shape it ends up in. `Docs/Issues/ORIENTATION_HISTORY.md` is the design record.

**ACTUATION AND MEASUREMENT ARE TWO QUESTIONS, and keeping them apart is the whole design.** On a
phone the game TELLS the device which axis to hold; on a desktop nothing rotates, so it MEASURES the
window it was given. A monitor therefore behaves like a phone whose orientation is changed from
outside - the game only reports it. `Core`'s `OrientationMath` owns both answers as pure functions
(`PlatformKind` an argument, no `Application` inside, the contract `InputPlatformRules` keeps);
`Services.Root`'s `OrientationService` is the only thing that writes either.

`OrientationMath` is the whole orientation ladder in three members that must not be conflated:
`ResolveLock` is what a phone is TOLD (level beats player setting, editor beats both, reached on mobile
alone), `ResolvePortrait` is what every platform MEASURES from its own aspect, with a hysteresis band
around 1:1 because a class flip relayouts the whole panel, and `ResolveDisplayed` is what the settings
row shows - on a desktop it is an instrument reporting the window's shape, not a control. Every member
takes `PlatformKind` as an argument and reads no `Application`/`Screen`; it lives in `Core/Utils` rather
than beside `InputPlatformRules` because orientation is not input, and that file's header says so
about itself. (Split out of `Assets/Code/Core/Utils/AGENTS.md`.)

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
  written before the field reads back as the behaviour it already had, so (the field predating 1.0.0)
  neither domain's generation moved and no migrator exists. The player's default IS the zero value now, which costs
  nothing for the same reason - an absent key is never written, so the constructor's value survives.
- **What this did NOT change is the camera.** A level that declares an axis keeps it, so nothing
  reframes; the portrait cost recorded in `Docs/Issues/ORIENTATION_HISTORY.md` (a 31-42% bar on a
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
- **`OrientationService` polls and gates every write; it is the sibling of `SafeAreaService`.** It takes
  roots through Register/Unregister (so an EditMode test builds it with no panel). The resolved lock is
  computed every frame and WRITTEN only when it moved: a `Screen.orientation` or autorotate write can
  force an Android configuration change and surface recreation, and (through `OverlayUIPanelService`'s
  size check) a rebuild of the UI render texture; the class flip is gated because it is a restyle plus
  relayout. Boot is the first tick, not an `IInitializable` and not a `SettingsApplier` hook (unlike
  `AntiAliasingApplier`, whose write rebuilds URP targets so something must own the moment): polling is
  the only thing that catches the two inputs raising no settings event - the live screen and the loaded
  level. A change logs one line carrying every input, since "nothing rotated" has four look-alike causes
  (plain Game view instead of Device Simulator, desktop platform kind, a level override, context Shell).
  `Capture`/`Restore` follow `AntiAliasingApplier`, so an Editor session never leaves the device
  turned. The two jobs - WRITING the axis lock on a phone, MEASURING the aspect everywhere - are kept
  apart deliberately, and the file's header says why it gates where the file beside it
  (`Services/SafeAreaService.cs`) re-applies every frame: the opposite reason.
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
