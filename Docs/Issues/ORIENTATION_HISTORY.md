# Screen orientation

> **Status:** built and shipped; recorded 2026-09-08.

The design record for the orientation subsystem. What shipped is described in `Docs/Architecture/SCREEN_ORIENTATION.md`
under "Screen orientation"; this file is why it has the shape it has, including the alternatives
that were measured and rejected.

## The problem it was built for

The whole UI was written for landscape, in percentages: `LevelView` was a `row` split 30/70,
`Settings` three columns at 15/70/15, `LevelsScreen` had empty 10% spacers on both sides,
`GameResult` was a `row-reverse` of six buttons each `width: 33%`, `ExitGame` a window at
`inset: 25%`. None of that survives a portrait frame - it either collapses into unreadable columns
or overhangs the screen.

Meanwhile the device was **already rotating**. `ProjectSettings.asset` shipped
`defaultScreenOrientation: 3` (AutoRotation) with all four `allowedAutorotateTo*: 1`, and nothing in
the game read any of it. Turning a phone produced a rotated, broken screen. That is the bug this
fixed; the feature was the second half.

## The central decision: actuation and measurement are two questions

Merging them is the obvious implementation and it is wrong on both platforms.

|  | Phone | Desktop |
|---|---|---|
| Who decides the orientation | the game writes `Screen.*` | nobody - the player drags the window or turns the panel |
| What the game does | locks an axis | **measures** the frame it was given |
| The settings row | a real control | a **readout**, disabled, reporting the window's shape |
| A level asking for `Vertical` | the phone turns to it | it plays inside pillarbox bars, and that is correct |

So a monitor behaves exactly like a phone whose orientation is changed from outside: the game only
reports it. `OrientationMath.ResolveLock` answers the first question and is reached on mobile alone;
`ResolvePortrait` answers the second and is asked everywhere. A phone locked to `Horizontal` never
measures portrait; a PC window dragged narrow measures portrait with nothing actuated at all.

**This is what lets one system serve a phone and a resized desktop window**, and it is why the
`.portrait` class is driven by aspect rather than by `Screen.orientation` - the latter is meaningless
on a desktop and would have made a narrow window impossible to lay out for.

## Why `Horizontal` is an axis and not a side

`Screen.orientation = ScreenOrientation.LandscapeLeft` was rejected outright. A concrete member picks
a *handedness*: a player holding the phone the other way then plays upside down and cannot fix it.
"Horizontal" is an **axis**, and the four `Screen.autorotateTo*` flags plus
`ScreenOrientation.AutoRotation` are the only way to say an axis in Unity's API.

Two rules follow and both are load-bearing:

- **Enable before disable.** The permitted set must never be momentarily empty - entering
  `AutoRotation` with nothing permitted leaves the device where it is with no way back.
- **`Unlock` is a write, not a skip.** It is what undoes a previous lock. That it happens to be
  identical to what `ProjectSettings.asset` already ships is precisely why `Unlock` is the honest
  name for the game's behaviour before anything managed it.

## Why two enums rather than one

`ScreenOrientationLock { Unlock, Horizontal, Vertical }` and
`LevelOrientation { NotSpecified, Horizontal, Vertical }` have the same shape and are deliberately
not the same type.

- **The zero values are different statements.** `Unlock` is an active choice a player makes and a
  real resolved answer. `NotSpecified` is an absence of opinion that resolves to somebody else's
  answer and can never itself be one. Merged, one member would have to mean both - and the
  difference between them is the entire content of the resolution ladder.
- **Different domains, different lifetimes.** One lives in `settings.json` (`UserSettings`, domain
  `(2,0)`, per device), the other travels inside `level.json` (`LevelSettings`, domain `(1,0)`). A
  shared type would put a level-format member in a settings dropdown.
- **The repo had already made this call.** `ControlMode` exists beside `KeyboardMouseControlMode`
  and friends, with `InputPlatformRules.SetMode` as the single documented conversion, exactly because
  "their values line up at 0/1/2 by design" is worth writing down rather than relying on.
  `OrientationMath.FromLevel` is this feature's equivalent, and nothing else converts.

## Why `Horizontal` was the default of both, despite not being zero

This is what made the change additive **and** safe at once. Every level and every settings file
written before the fields existed reads back as `Horizontal`, which is how the game already played
them - so no model generation moved, no migrator exists, and nothing was silently opted into a portrait
screen its content was never composed for. A `NotSpecified`/`Unlock` default would have done exactly
that to every level in existence.

### The player's half was reversed afterwards

`InterfaceSettings.ScreenOrientation` defaults to **`Unlock`** now. The argument above was about
screens with no portrait layout, and it stopped being true once every screen laid itself out from
`.portrait`: a phone the player turns over is expected to follow, and that is the whole point of the
feature. The safety half of the argument survives intact, because **the level's default did not
move**: `LevelSettings.Orientation` is still `Horizontal`, still outranks the player, and therefore
still holds every existing level on the axis it was composed for. The measured portrait cost below
is reachable only by authoring `NotSpecified` on purpose.

The two defaults now say one rule that neither of them states alone - free everywhere except a
running level that declared an axis, and except the editor - so it is pinned as a test rather than
as a comment (`OrientationMathTests
.ResolveLock_WithTheShippedDefaults_FreesEverythingButTheLevelAndTheEditor`). Six stylesheets still
carry no `.portrait` rules and are listed in the root `CLAUDE.md` follow-up; until they do, those
screens rotate but do not re-lay-out.

## What was NOT done to the camera, and why

`ScreenLimitType.None` levels squeeze horizontally on a portrait screen, and `Bounds`/`Fixed` levels
letterbox into a band - measured at 42% of the screen height for a 4:3 minimum on 9:16, 32% on 9:21,
31.6% for a `Fixed` 16:9 on 9:16. Small and bad, though not degenerate.

`CameraMath`, `GameCameraService`, `FrameMath.GetScreenLimit` and `BuildCameraJob` were left
untouched anyway, because the honest fix is the level's own preference:

- `None` is a level *explicitly asking for the screen's shape*. Giving it a different one would be
  the engine overriding authored intent - the same thing `ShaderType.Auto`'s "never changes how a
  level looks" contract refuses to do.
- A level that must be played horizontally now says so, and **because the default is `Horizontal`
  that is true of every level that already exists**, with no author action and no migration. Its
  `None` limit therefore never meets a portrait screen on a phone.
- A level that genuinely wants vertical authors a **vertical `ScreenAspect`**, and this needs no SDK
  change at all: `ValueRules.MinAspectWidth/Height` is 1 and `Max` is 100, so `ScreenAspect(9, 16)`
  has always been legal data. `GetGameAspect` returns 0.5625 for it and `CalculateCameraTargetRect`
  fits it full-height on a portrait phone.

**`ScreenAspect` did not get the metadata its own TODO asked for**, and the TODO was replaced with
the reason: `LevelSettings.Orientation` already answers "which way is this level held", once, for the
whole level, and a second answer beside two numbers that already imply it is a second source of
truth. `ScreenLimits` is also a *keyframe track*, so metadata there would be animatable - a level
that rotates the phone mid-run. That may one day be a feature; shipping it by accident is worse than
not shipping it.

## `OnScreenLayout` - the one gameplay fix

`GetRect` sized the touch controls as a fraction of screen **height**, which resolves to
`sizeFraction * Screen.height` pixels. That is right while the height IS the short axis, and wrong
the moment the phone is turned: on 1080x1920 the same control came out **1.78x** larger than on
1920x1080, and **2.33x** on a 9:21 phone.

The fix measures against the short axis instead - `min(1, aspect)` as a factor. Above 1:1 that factor
is exactly 1, so **every landscape shape the controls have ever shipped for is untouched to the
bit**, which is what `OnScreenLayoutTests.GetRect_LandscapeShapes_AreUnchanged` pins with hard-coded
rects rather than with a recomputation that could not tell.

## The gyro needs two signals, not one

`InputSettings.compensateForScreenOrientation` rotates the sensor into screen space, so a calibration
offset taken in one orientation is wrong in another. `ControlService.RecalibrateGyro()` fires on
either of:

1. the screen size changing - which is what a 90 degree turn is;
2. `Screen.orientation` reading back different - because a 180 degree flip within one axis inverts
   the compensation while leaving the size identical, and the first signal cannot see it.

Neither alone covers both. A spurious fire costs one recalibration, re-zeroing the tilt where the
phone is right now - a real cost mid-lean, and still strictly better than an offset the rotation has
already invalidated. `ResetSession()` was rejected: it also clears recency and every driver's gesture
state, and a rotation is no reason for a pad used a second ago to stop leading.

## Two CSS classes, because USS has no `:not()`

UI Toolkit's supported pseudo-classes are `:hover`, `:active`, `:inactive`, `:focus`, `:selected`,
`:disabled`, `:enabled`, `:checked` and `:root`. There is no negation, so `.landscape` is the only
way to write a rule that applies in landscape **alone** - with `.portrait` as the only class, every
such rule would have to be a base rule plus an override that undoes it.

They go on `_panel.Root` rather than on `screen-host`, because that is the only ancestor
`screen-host` and `overlay-host` share. Settings in particular is a full-screen two-column tabbed
layout that lives in `overlay-host` and will never move, since it has to survive the screen swap it
is drawn over.

A third tier (`narrow`) was considered and left out: a class nothing styles is a promise, and where a
second breakpoint belongs is a question the real portrait layouts have to answer first.

## The breakpoint has hysteresis, and that is not a nicety

A class flip is a full restyle plus a relayout of the whole panel. A desktop window dragged across
square, or a tablet held at it, would thrash it every frame. `PortraitEnterAspect = 0.95` /
`PortraitExitAspect = 1.05` is a ~10% dead band around "about 1:1"; both constants live in
`OrientationMath` so the band is testable and is one number to move.

## Where the context comes from, and why not a `[SerializeField]`

`RootChildService` pushes the orientation context exactly as it already pushes `ShortcutContext` -
set on load, back to the neutral member on unload, so between two screens the shell's answer is live.

The value itself is a `protected virtual` property on `RootChildLifetimeScope`, **not** the
`[SerializeField]` its neighbour uses, and the difference is deliberate: there is exactly one correct
value per scope *class*. A serialized field would be a way to get that wrong - an unset enum is 0, so
whichever member sat there would be applied silently to whichever prefab someone forgot - and it
would have made this an asset edit on three prefabs that buys nothing.

## Render scale had an owner already

`SettingsApplier` was pushing `LevelPlayerSettings`' per-device render scale into the live URP asset
at boot and restoring it on dispose, and a second writer (editing the URP asset's own render scale,
which `UniversalRP.asset` keeps at 1) would silently win over `LevelPlayerSettings` and desync the two. So the player-facing render-scale control did not add one: the whole job moved
into `DisplayApplier`, and the two values **compose** rather than compete - the device's authored
scale times the player's own, which makes the shipped default of 1.0 change nothing at all.

Window mode and resolution need no restore, unlike the render scale, and that is a difference in kind
rather than an oversight: the render scale is a shared project asset whose mutation outlives Play
mode in the Editor, while the window is the player's own and putting it back on dispose would be the
game fighting them.

`ProjectSettings.asset`'s `resizableWindow` moved from `0` to `1` - without it "Windowed" cannot be
resized, and resizing is the only way a desktop player changes the game's orientation.

## Known and accepted

- **A `NotSpecified` level with a `Bounds` limit on a phone renders a 32-42% band.** Shipped on
  purpose (see above) and warned about in the editor, where the caption under the dropdown says the
  game reframes nothing.
- **`UIMath.GetResolutionUI` is wrong in portrait, and this work only exposed it.** It does a linear
  `lerp` between the two reference axes where Unity's `MatchWidthOrHeight` is a log-weighted
  geometric mean. At 1920x1080 the two agree exactly; at 1080x1920 it reports ~1264x2247 where the
  panel is 1080x1920 - about 17% off on both axes. Every pointer-to-world mapping divides by it, so
  it is the most likely source of "the cursor is offset in portrait". It is a pre-existing defect in
  code this work does not own, and fixing it changes behaviour at every non-16:9 aspect including
  landscape ones, so it is its own change with its own verification.
