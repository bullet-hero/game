# Quitting the app: order of the hooks and `QuitProcessTerminator`

Status: `QuitProcessTerminator.Enabled` is false. The hook order below is measured and is what
every shutdown write relies on.

## The order of the hooks

Measured in a build (one instrumented quit, same second):

```
20:55:40.122  OnApplicationQuit - calling Shutdown
20:55:40.126  Shutdown returned
20:55:40.126  Application.quitting
```

`Application.quitting` fires LAST, after every `OnApplicationQuit`, and it is where everything that
must reach the disk lives: `StatisticsStore.FlushBlocking`, the settings debounce flush,
`SteamRuntime.Shutdown`. It is the only moment a synchronous write is both possible and necessary
(an awaited write started there never resumes - the editor tears the domain down and a build exits
the process), which is what `FileLoaderService.SaveBlocking` exists for.

`SteamRuntime.Shutdown` is subscribed on `SubsystemRegistration`, so it runs FIRST among the
`Application.quitting` handlers, and raises `SteamRuntime.BeforeShutdown` before it takes the client
down. The cloud sync's final push hangs there and flushes statistics and settings itself; the handlers
after it find nothing left to write (`CLOUD_SAVES.md`, "When it runs").

## The screen unload on quit (`ScopeManager`)

**The active screen is unloaded on `Application.quitting` as well as from `Dispose`, and both are
correctness requirements rather than tidiness.** The visual tree belongs to the one `PanelRenderer`
fed by the shared `PanelSettings`, and `OverlayUIPanelService.Dispose` clears the asset's
`targetTexture`, which makes UI Toolkit release every element of the panel. VContainer disposes in
reverse registration order, so `ScopeManager` goes first - either the screen unloads there, while the
tree is alive, or its views are disposed against a released one ("You can't modify a VisualElement
after its resources are released", thrown once per view whose teardown touches its own elements, e.g.
`SourcesEditorView.ClearRows`).

On the way OUT of the app, `Dispose` alone is too late for a different reason: it runs from
`LifetimeScope.OnDestroy`, by which point Unity may already have destroyed the screen's own
`PanelRenderer` object, so the ordering above has nothing left to order. `Application.quitting` fires
before any `OnDisable`/`OnDestroy`, so the screen unloads against a live tree there; `Unload` is
idempotent, so the `Dispose` that follows finds nothing to do.

**It does NOT fire before `OnApplicationQuit` - that one runs FIRST** (measured above, `.122` against
`.126`). Nothing in `ScopeManager` depended on the wrong half, but `QuitProcessTerminator` did (below).

`ErrorView` additionally ignores a report whose panel is already gone - reports keep arriving from
the log callback during teardown, and writing to a released element raised a second exception inside
the handler for the first.

## `QuitProcessTerminator`

A workaround that kills the process (`TerminateProcess`, not `Process.Kill`: the managed call is a
Mono path IL2CPP builds do not take reliably) once Unity has finished quitting. It targets a Unity 6
bug on Windows 11: a player built against the Input System package stays alive as a background
process after its window closes. Unity's tracker has it on 6000.0.31-34 and again from 6000.2.14,
blaming the unload of `Windows.Gaming.Input.dll` inside `RoUninitialize`; this project runs 6000.6
with that package.

- **Why it is off.** It was placed in `OnApplicationQuit` on the belief that `Application.quitting`
  fires first. It does not (above), so terminating from there cuts off exactly the writes it was
  meant to follow: the session's statistics and any setting changed in it. Anything that re-enables
  it owes it a new home: the LAST subscriber to `Application.quitting`, and nothing earlier.
- **The symptom it was written for was never ours.** A Steam client left the app in "Stopping" after
  every exit. That was chased to the end: an unrelated third-party program under the same app id hung
  the same client the same way, while this build, terminator included, exits cleanly on another
  machine. No known symptom is left for it to treat.
- **Switching it on made every exit abnormal**, and an experiment about how the process ends cannot
  run with something that changes how it ends: it terminated from `OnApplicationQuit` (order between
  two MonoBehaviours is undefined), beat the diagnostic probe measuring the exit, and that probe's own
  Steam shutdown never ran. The process was verified to exit on its own, in the task list and the log.
- **Delete it** once a normal quit on some Unity version leaves no `Bullet Hero.exe` in the task list.
  Check on every engine upgrade; `Enabled` is the one edit.
- **`!UNITY_EDITOR` is not optional.** `BH_BUILD_WIN` is defined in the Editor too whenever a Windows
  build profile is active, so without the guard leaving Play mode would terminate Unity itself.
