# Launch arguments

How a client is told what to open. **Every argument, its values, the combinations, the examples and
the Android command are public: `DocsPublic/en/docs/1_game/12_launch-arguments.md`** - a change to
any of them is not finished until that page (en and ru) says it. This file keeps what a contributor
needs: why some switches are exempt from the one-screen rule, the measuring line format, the Editor
override and where the code lives. The reasoning behind the rules is in root `CLAUDE.md`, "Launch
arguments".

## Exemptions from "run options apply to `--game` only"

`--autosave` is **not** a run option and is exempt from that rule: the others override a control the
player is standing in front of on the level screen, while this one overrides a saved setting no
screen on the way to the editor shows. It overrides for the process and never writes the setting
back, so a session launched with `--autosave off` leaves the author's own tick box untouched. The
Game Editor tab shows the forced value on that tick box, disabled, and says the argument set it.

`--suppress-game-saves` is exempt for the same reason, and with every screen argument: it answers the
process, not a launch screen. It is a flag rather than a value - there is no "force it off", since off
is what every launch without it is - and it is never written anywhere, including `settings.json`.
Nothing in the game can lift it: the Settings → Other toggle shows on and disabled, and the startup
question about newer saves hides its "Overwrite data" button, since the mode could not be left.

`--frame-stats` is a measuring switch and is exempt like the two above: it answers the process, so
the editor and the game can be compared inside one session. A line reads
`[frame-stats] <screen> #<n> view <top view> t=<seconds>s dur=<seconds>s: n, avg (fps), p50, p95, p99, max, >20 ms count (%), >33.4 ms count | gpu p50 p95 ms, cpu main p50
p95 ms` - the median is where a frame usually lands, the tail and the two counts are what "it feels
torn" means in numbers, and the GPU/CPU pair says which side is late (`FrameTimingManager`; zeroes on
a device that reports none). A line ends when the view on top of the ViewManager stack changes or
after 30 s; a view that stayed under 30 frames gets no line of its own. The first 3 s of a screen are
not counted.

Two more measuring switches existed for one investigation each and are gone: `--camera-path`
(`Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`) and `--ui-clip` (`Docs/Issues/UI_FILL_HISTORY.md`).
Those records carry what they measured; reproducing a run means reintroducing the switch.

## Rules that are about the code

- **A tab is named, never numbered.** The names come from `SettingsTab`'s own members, so a page
  added to the settings screen is addressable without a second list to update.
- **Nothing here can produce a run a player could not set up by hand.** The arguments seed the level
  screen's own controls and then press its Play, so there is one launch path and not two. A
  command-line run **is** a `LaunchSource.Menu` run and records statistics like any other.
- **On Android the `bh` extra** rather than Unity's own `unity`, which is the engine's and carries its
  single-dash switches. `Specifics.Android`'s `AndroidLaunchArgsInstaller` reads it through
  `LaunchArgsResolver.PlatformArgs`; a failure to read it is logged and the boot goes on with no
  arguments.

## In the Unity Editor

The process's own command line is not read — it describes Unity. Play mode reads
`Assets/Settings/Editor/LaunchArgsScriptable.asset` instead: one toggle, one line of arguments.
Off (the default) means Play mode behaves as an ordinary launch.

Create a new one with `Assets > Create > Game > Editor > LaunchArgsScriptable`. There must be
exactly one such asset in the project; nothing references it, so do not point a scene at it.

## Code

- `Services.Shared/Launch/` — `LaunchScreen`, `LaunchArgs`, `LaunchArgsParser`,
  `LaunchTargetMatcher`, `LaunchArgsResolver`. Tests: `Services.Shared.Tests`'
  `LaunchArgsParserTests`, `LaunchTargetMatcherTests`.
- `Services.Shared/UI/SettingsTab.cs` — the tabs and their names. Its ordinals are the settings
  screen's authored page order, pinned by `Services.Root.Tests`' `SettingsTabLayoutTests`.
- `Services.Root/Services/LaunchArgsService.cs` — reads the line once, hands out each request once.
- `Services.Editor/Launch/` — the override asset and its resolver.
- `Specifics.Android/AndroidLaunchArgsInstaller.cs` — the intent extra, installed into
  `LaunchArgsResolver.PlatformArgs`.
- `Services.Root/Services/FrameStatsReporter.cs` (registered per screen by `RootChildLifetimeScope`)
  and `Shared/Utils/FrameTimeSummary.cs` — `--frame-stats`.

The boot picks only the first screen (`ScopeManager.Boot(key)`); the level browser that opens is what
resolves `--level` and spends the request. Turning `--level` into a level means scanning every
source, reading metadata and possibly unlocking it, and both level browsers already do all three.

`LaunchArgsResolver` is the seam that keeps the Editor from reading Unity's own command line, and it
is deliberately the same shape `BuildSpecResolver` already uses for build specifications. An
unrecognized `--` token is reported rather than dropped in silence, the same discipline
`KeybindingsService` keeps for a key name nothing recognizes: every failure degrades toward the
shipped default.
