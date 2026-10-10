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
`SteamRuntime.Shutdown`. The screen unload on quit (`ScopeManager`) is documented in
`Assets/Code/Services/Root/Services/CLAUDE.md`.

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
