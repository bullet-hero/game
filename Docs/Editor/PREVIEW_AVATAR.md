# The editor's preview avatar

`EditorAvatarService` (`Services.GameEditor/Services`) is this screen's `BaseAvatarService`, the sibling
of `Services.Game`'s `GameAvatarService`. What it claims from the control core and why is below; the
device and mode model is `Assets/Code/Services/Shared/Controls/CLAUDE.md`.

## What it claims, and why each claim is released with the scope

`ControlService` is a root singleton that outlives every screen, so every claim is released on
`Dispose` and none is left to the owner's disposal order.

- **The play/pause key is not a dash.** Play/pause belongs to this screen, so the control core must
  not read the key it sits on as a dash. The claim is DERIVED from the shortcut (it is rebindable) and
  re-issued on a settings change; it is plain assignment with no refcount, so the old set is released
  first or a rebind leaks the previous key.
- **Steering moves to the secondary mouse button** (`EditorInputRoles.AvatarSteeringButton`,
  `Controls.OverrideHoldButton`): the primary one is this screen's own (`EditorInputCameraView` pans,
  selects and drags handles with it). The player's authored button is untouched.
- **Viewport touches** go to the avatar only when the AUTHOR steers it, and only while it exists. A
  bot-driven preview reads no touch, so taking them away left a phone with a viewport that could not
  be panned. The setting is read live, not `Active`: a departure plays with `Active` already false.
  Taking ownership drops the gizmo mode to `None` (`Player.ResetGizmos`), one-way on purpose -
  restoring it on exit would undo a gizmo picked while the player was up.

## Input gating

- **`AllowInput` is a deny-list**: blocked only while UI focus is inside a text-accepting field (WASD
  typed there must not move the avatar). An allow-list ("focus inside `input-panel`") blocked WASD
  whenever any other panel held focus, e.g. just opening the Inspector.
- **A gizmo drag also blocks it.** The avatar reads the mouse straight off the Input System, so unlike
  the camera (`ClaimPointer`) it cannot be kept out of that gesture and asks instead.
- **The dash alone is gated** (`DriveAvatarGated`): Shift dashes and is also pressed to reach half of
  this screen's UI. Moving stays ungated - it is what the preview is for, and denying it whenever a
  panel holds focus is the allow-list regression. The test is "focused elsewhere"
  (`UIFocusUtils.IsFocusOutside`), since nothing here is focusable by default.

## Damage and lifecycle

- **It reacts to a hit but never dies.** `GameDamage` fires before `GameCycleService.ProcessDamage`
  tests `LifeCount <= 0`, so refilling `LifeCount` in the subscriber keeps `ProcessDeath` from running.
  The life ring is therefore permanently full, which is the honest picture of a preview. During a
  video export a hit shows nothing at all (no blink, no knockback), so the bot is not seen losing
  ground it never risked.
- **The collider fill blinks across a dash.** `ColliderOverlayService` reads the player's circle from
  `OverlapDetectionProvider.CircleData`, which the i-frame gate removes - the only on-screen tell that
  i-frames exist.
- **The toggle spawns, it does not reset**: re-enabling must not teleport the avatar to the origin.
  Turning it off is a request - the departure plays and `OnLevelSimulated`'s `IsDespawned` branch
  destroys the avatar when it lands. All three avatar services keep ONE lifecycle for this.
- **The first drawn frame is the creation frame**: `AvatarData.Add` seeds the INIT pose at the origin
  and the run data only reaches the objects in `OnLevelSimulated`, so `AvatarController.Spawn`
  zeroing the scale is what makes that frame correct and invisible.
- **`DestroyIfExists` is called explicitly** by `EditorService` before it disposes the level, for a
  normal exit and for an Editor -> Game round trip. VContainer's dispose order across independently
  registered singletons is not guaranteed, so a reactive `LevelStopped` cleanup can run after the
  level is gone. It is guarded on `LevelState.Initialized`: collections may already be disposed.
- **A video export overrides the avatar** for its duration (none, the reflex bot, or the warm bot
  playing a route) and the author's toggle is put back afterwards. Both directions are immediate,
  since the export's pre-roll starts the moment the override is set (`VideoExport/CLAUDE.md`).
