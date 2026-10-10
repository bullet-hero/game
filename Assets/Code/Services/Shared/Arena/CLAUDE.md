# CLAUDE.md - Assets/Code/Services/Shared/Arena

Read `Assets/Code/Services/Shared/CLAUDE.md` first. This file is folder-local.

An **arena** is an inframe level played for real: hazards are inframe objects carrying a real
`ColliderId`, spawned in code while the player watches, with no file and no authored content. Two
screens run one - the menu's background (`Services.Menu`'s `BackgroundBotService`, a bot dodging
waves a director picks) and the sandbox (`Services.Sandbox`, a player dodging what they fire from
the side panel). Everything they share is here; what differs - who loads the level, who decides
what fires - stays in each screen.

- **`ArenaHazardField`** - the pool, the one Burst motion job and the `IHazardSpawner` every attack
  calls. Allocated on the first `Ensure`, kept until `Dispose`. `Tick` moves and sweeps; `DespawnAll`
  must run BEFORE the owner disposes its level, since `DisposeLevel` does not know about inframe
  hazards and the ids go back to the pool here.
- **`ArenaSettings`** - every number (pool size, pacing, per-preset speeds and counts, colour).
  Its field names are the ones `BackgroundBotService.Settings` had, which is what let
  `MenuScope.prefab` keep its serialized `maxHazards` across the move: Unity matches a serialized
  class by field name.
- **`ArenaAttacks` + `ArenaAttackKind`** - the preset table, in one place; the enum value IS the
  index a director picks, so a screen that fires presets by hand names them with it.
- **The presets** - one spawn pattern per file (`Volley`, `Rain`, `Aimed`, `Bloom`, `Sweep`,
  `ClosingRing` - the last is the only one with **no walking answer**: it grows past the screen edge,
  so the rim sweeps every point and the sole exit is a dash INWARD through it, on the dash's own
  invulnerability),
  `ArenaAttackTuning` (the numbers they share), `ArenaAttackDirector` (pacing - pure, no `UnityEngine`,
  covered by `ArenaAttackDirectorTests`; the presets' placement by `ArenaAttackTests`). **An attack owns no motion at all**: every hazard is the same
  `ArenaHazard` entry - velocity, angular velocity, a size ramp, a lifetime, a colour - so one
  job moves all of them and the per-frame cost is independent of how many kinds exist.
- **Speed is per preset and ABSOLUTE (world units a second), never a shared "seconds to cross".**
  That was tried and is wrong: it makes a crossing take the same TIME whatever the distance, so an
  aimed shot travelled as fast as a volley crossing the whole arena. What bounds a speed is the
  DIRECTION of the escape - a volley and rain are left sideways and MAY outpace the avatar's walk
  (`AvatarRules.MoveSpeed`), while an aimed shot and both rings are races against the hazard itself
  and stay well under it. The speeds were tuned while the walk was slower, so a faster walk only made
  them fairer (`Docs/Issues/MENU_BACKGROUND_HISTORY.md`).
- **A hazard fades in and out over 0.1 s; its hitbox does not.** Only the alpha moves - a collider
  that appeared a tenth of a second before it could be seen is the unfair moment the arena is tuned
  against. The fade is what `Core`'s `ShapeInstancesGroup.SetInframeColor` exists for: an inframe
  object holds one keyframe per field, so anything that changes over time is written from outside
  every frame, exactly like its transform.
