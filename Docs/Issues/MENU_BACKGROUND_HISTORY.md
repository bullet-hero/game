# Menu background: shapes, and the inframe arena

> **Status:** built and shipped; recorded 2026-09-08.

The main menu used to draw exactly one thing behind its buttons - a thousand rotating shapes
(`BackgroundShapesService`), which is also the project's standing overdraw stress scene. It is now
one of three choices, and the new default is a **live arena**: a real avatar, played by the real
reflex bot, dodging hazards emitted in real time as **inframe objects**.

This file is the design record, and §10 describes the services as shipped
(`Assets/Code/Services/Menu/AGENTS.md` keeps the summary); read `Docs/Bots/README.md` for the bot
contract and `Docs/Architecture/RUNTIME_MODEL.md` ("Inframe objects") for what an inframe object is.

---

## 1. The setting

Three modes, one dropdown, in Settings → Interface.

`MenuBackgroundKind` (SDK, `Models/Enums/Settings/`) - `None = 0`, `Shapes = 1`, `Bot = 2`, stored on
`InterfaceSettings.MenuBackground` under a new `Names.MenuBackground` key. `UserSettings`'
The model generation does **not** bump: the same additive call `InterfaceSettings` and
`AntiAliasingGraphicsSettings` already made.

**The default is `Bot`, and the zero value is not it - which costs nothing.** That looks like it
should leave a settings file written before this key with an empty menu, and it does not: an absent
JSON key is never written, so `InterfaceSettings`' constructor value survives deserialization
untouched and no older file can read back as `None`. It is the same mechanism `OpenMenuOnLose`
already relies on. The members are therefore ordered the way the modes are **offered**, and
`InterfaceSettingsTests` pins the claim rather than leaving it as reasoning.

The dropdown is a `LocalizedEnumDropdown<MenuBackgroundKind>` read back **by index**, like every
other enum dropdown in `SettingsValues` - never by parsing the visible string, which stops being an
enum name the moment the language changes.

## 2. Why the arena is an INFRAME level and not a generated one

The first design generated a real `Level` full of authored bullets and played it. It was rejected in
favour of real-time inframe emission, and the two consequences below are what that decision buys and
what it costs. Both were established against the code, not guessed.

**What made it possible at all**: an inframe object may now carry a `ColliderId`
(`ShapeInstancesGroup.AddInframe`, `LevelStateBuilder.AddInframeShape` - the argument has no
default, so every overlay in the project states `ShapeId.Null` and stays decoration). Nothing on the
collision path ever filtered by id; `GamePlayer.Tests`' `InframeColliderTests` pins both halves.
`BuildIdsJob` puts every inframe id into every built frame unconditionally, and
`RasterizeClearanceGridJob` walks the whole `ShapeSpace` of whatever frame it is given - so the
bot's clearance field sees inframe hazards with no special case anywhere.

**What it costs - the bot in the menu is REACTIVE, not predictive.** An inframe object holds exactly
one keyframe per field (`RectInstancesGroup.AddInframe` calls `Positions.Add`, not `AddRange`), so
evaluating it at frame `N + k` returns where it is at frame `N`. The reflex ring builds K future
frames and rasterizes each; for an inframe hazard all K slots are the same picture, and collapsing
them - which only ever *forgives* a further slot, never sharpens it - yields the live frame's field.
The bot therefore walks away from where danger IS, not from where it is going.

That is a property of the design, not a defect to fix later, and the emission is tuned around it:

- **Hazards move slowly relative to the avatar** - a bullet crosses the field in seconds, not in a
  fraction of one, so "away from it now" is still away from it when it arrives.
- **Hazards are sparse and separated.** A wall with a moving gap needs timing; a reactive dodger has
  none. Nothing in the table emits one.
- **Growing hazards are the ideal shape here** and are why `Bloom` exists: an expanding ring pushes
  the field out from under the avatar continuously, so no lead time is required to leave it.
- **A hit is decorative.** `LevelPlayerInfo.LifeCount` is 0 (`Immortality`), nothing subscribes to
  `GameDeath`, and a hit spends its i-frames and knockback while the arena carries on.

## 3. The menu profile: one slot, no future

Since no inframe hazard has a future, **computing one is pure waste** - thirty slots of a ring, one
`BuildGeometry` per tick and a collapse across thirty identical grids, all to reproduce the live
frame. The menu therefore runs the reflex bot at `RingSlots = 1`, and the saving is structural
rather than tuned: `ReflexLookahead.Advance` rasterizes the head slot **from the live frame** and
then calls `BuildTail`, whose `target` is `RingSlots`. With one slot `ValidSlots` already meets the
target, so the build loop never executes - no future frame is ever built, and the ring allocates one
grid instead of thirty. `_key.IsFrozen` already forces the same `target = 1`, so this is an
exercised path rather than a new one.

**The selector is a profile, not another bool.** `ToRuntime(bool editorPreview)` becomes
`ToRuntime(ReflexProfile profile)` - `Game`, `EditorPreview`, `MenuArena` - because a second bool
beside the first would make the two silently combinable, and there is no such thing as an editor
preview of the menu arena. `LevelPlayerInfo.LaunchSource` gains `MenuBackground`, and
`ReflexBotDriver.EnsureLookahead` maps launch source to profile exactly as it already maps
`LaunchSource.Editor`. No new plumbing: the arena sets its own `PlayerInfo`, which is where the
answer already lives.

**Nothing about the shipped runtime moves, by construction rather than by promise.** `Game` resolves
to the numbers `ReflexBotSettings.asset` resolves to today, `EditorPreview` keeps
`EditorHorizonScale`, and the new branch is reachable only from a run whose `LaunchSource` is
`MenuBackground` - which only the arena sets.

What the `MenuArena` profile changes, and why each one:

- **`RingSlots` is forced to 1** and is deliberately *not* a serialized field. It is a fact about the
  content (inframe hazards are static in any built frame), not a taste to dial; a field would invite
  a 3 that costs two builds a tick and buys exactly nothing.
- **`HorizonSeconds`** gets its own smaller default. With no future to read, the horizon no longer
  sets a stride - it only sizes `WalkRadius`/`DashRadius` and the reach filter, and planning a full
  1.5 s of walking against a field that is only true right now is a longer commitment than the
  information supports.
- **`Resolution`** gets its own smaller default. Rasterizing the live frame is now the entire
  per-tick cost, and the main menu is the one screen every device opens.

**Three more are about being WATCHED rather than played**, which is a different question from cost
and the reason they are not shared with the game. In a run every number is tuned for the fastest
correct answer and nobody is looking at the avatar; behind the buttons the avatar *is* what is being
looked at, and the run's values read as a machine twitching. None of them changes where the bot goes.

- **`TargetDeadband`** is 1.0, and the number is arithmetic rather than taste - a first attempt at
  0.35 only halved the symptom, which is what makes this worth writing down.
  `ReflexMath.ArrivalMagnitude` tapers as `(d − deadband) / (arriveRadius − deadband)`, and
  `AvatarController` calls the avatar TRAVELLING - trail, squish, eyes, heading - at a fifth of
  walking speed. With an arrive radius of 1.2 the look therefore switches on at **d = 0.52**, while
  one cell of the menu grid is **0.74** across (24 × 14 over an arena of 17.8 × 10). Every
  single-cell hop of the target played a full walk cycle over a step nobody could see, and the field
  never stops moving while hazards cross it. Solving `(0.74 − D) < 0.2 × (1.2 − D)` gives `D > 0.625`;
  1 is the round number above it. A two-cell hop still reads as walking, which is correct - that is a
  real reposition.
- **`DashSteeringResponse`** is far slower (0.12 against the run's 0.01). Near zero the heading turns
  inside a frame, and since a reactive field can disagree with itself between two frames, at dash
  speed that reads as the avatar spinning.
- **`WanderWeight`** is **0**. The arena is empty most of the time, so the tie-break drift is what
  the avatar would spend most of its life doing, and a bot idling in a slow circle reads as one that
  never stops.

Everything else - comfort, erosion, hysteresis, the dash rules - is shared with the game on purpose.

## 4. The empty level, and why there is one at all

Hazards need no level - they are inframe. The *avatar* does. Four things come only from
`_data.levelInitialized`, and `PlayerService.InitLevel` is the only thing that sets it:

1. `PlayerService.AllowInput`, which is `BaseAvatarService.AllowSimulation` - without it the bot is
   never even asked for a frame of input.
2. `LevelSimulated`, which is what drives the avatar each frame.
3. `ProcessFrame`, i.e. a level clock that advances.
4. `LevelStateBuilder.AddLevel` → `AddCompositeShapes`, which registers **every game shape preset's
   triangles** into `LevelState.CompositeShapes`. That is what makes any preset `ShapeId` usable as
   a hazard's hitbox; without it the rasterizer has only the collider's box to go on.

So the menu loads a level of zero objects (`EmptyLevelGenerator`-shaped: `FrameDuration` at
`FrameRules.MaxFrameDuration`, no loop range). Building it costs nothing - there is nothing to
build.

**No loop range, on purpose.** A wrap moves the playhead backwards, and a monotonic clock at 60 fps
runs for hours before the duration is reached, which no menu session does.

**`GameData` is app-wide, and the level selection has to survive the scope teardown.**
`LevelView.Close` already documents the trap - a `ClearMeta` on the way out left `GameEntryPoint`
with a null `LevelDirectory` - so the arena obeys two rules rather than one: it sets a synthetic
`LevelMetaInfo` **only when none is valid**, and it clears one **only when the live meta is still the
one it set**. `Level` itself is the arena's while the menu is up and is cleared on teardown;
`GameEntryPoint` sets its own.

Capacity is claimed **after** `InitLevel`, never before: `EnsureLevelCapacity` measures the level
being loaded, and the arena's own peak is not in it. Under-claiming costs a reallocation and a
"grown mid-playback" warning on the first busy moment, which is exactly what
`BackgroundShapesService` already avoids with the same call.

## 5. One motion job, many attacks

Every hazard is the same kinematic entry - velocity, angular velocity, a size ramp, a lifetime - and
one Burst `IJobParallelFor` advances all of them and writes `SetInframe`, exactly as
`BackgroundShapesService` rotates its shapes. **An attack preset is a spawn pattern and nothing
else**; none of them owns motion code, which is what keeps a new pattern to a handful of lines and
keeps the per-frame cost independent of how many kinds exist.

**Speed is per preset and ABSOLUTE, in world units per second.** One shared "seconds to cross" was
tried first and is wrong: it makes a crossing take the same TIME whatever the distance, so an aimed
shot fired at the avatar ended up travelling as fast as a volley crossing the whole arena. What
decides how fast a hazard may be is the DIRECTION of the escape:

- left **sideways** (a volley, rain) - the avatar steps out of a line rather than outrunning it, so
  the hazard may cross faster than the avatar walks and still be trivially fair;
- escaped by **getting away** or **through** (an aimed shot, either ring) - the avatar is racing the
  thing itself, so it stays well under walking pace or the dodge does not exist.

The arena is 17.8 × 10 world units (`ValueRules.DefaultZoom` is 10, the width follows the aspect) and
the avatar walks at `AvatarRules.MoveSpeed` (15 a second; the speeds below were tuned at 10, so they only got fairer). Every number is read against
those two.

| Preset | What it emits | Speed | Why |
|---|---|---:|---|
| `Volley` | a line crossing the arena | 13 | sideways escape, so above walking pace is fair |
| `Rain` | a scatter from the top edge | 8 ±30% | sideways too; the jitter IS the stagger |
| `Aimed` | a small fan toward the avatar | 5 | the only one that chases |
| `Bloom` | a hollow ring growing from a point | rim 3.5 | a race against a rim |
| `Sweep` | a bar hinged on the border, one full turn | - | rotation, not travel |
| `ClosingRing` | a ring growing past the screen edge | rim 3 | **the one with no walking answer** - see below |

**A hazard fades in and out over 0.1 s, and the hitbox does not.** Only the alpha moves: a hazard is
lethal from the frame it is spawned to the frame it is despawned, both fades included, because a
collider that appeared a tenth of a second before it could be seen is exactly the unfair moment the
whole arena is tuned against. The fade needed `ShapeInstancesGroup.SetInframeColor` (`Core`) - an
inframe object holds one keyframe per field, so anything that changes over time is written from the
outside every frame, exactly like its transform.

`Sweep` is hinged on the border rather than at its centre, so its length is measured from the hinge:
reaching the opposite corner takes the whole diagonal, and at 3.6 half-diagonals it is a bar across
the screen rather than a spoke in one corner.

**`ClosingRing` is the exception to everything above, on purpose.** Every other preset can be walked
away from; this one grows until it is larger than the arena, so the rim sweeps every point there is
and retreating outward runs out of floor. The only survivable move is to cross the rim INWARD, which
is what a dash is for - the whole dash is invulnerable (`dashInvulnerabilityTime` covers `dashTime`),
so the avatar passes through the band and comes out in the empty middle.

It is **not** tuned to outrun the avatar, and does not need to be: the trap is the geometry, not the
speed. A rim faster than `moveSpeed` would only remove the seconds a bot that decides late needs to
see it coming, so the rim travels at about a third of walking pace and the dash is still the only
exit. Whether the bot takes it is `PickReflexTargetJob`'s call rather than the preset's - being
pinned with the neighbourhood lethal and a wide clear region one dash away is the case
`DashGainThreshold`/`DashUrgency` exist for. If it misjudges, the hit costs nothing.

Preset placement rules that read as arbitrary in code:

- `Aimed` is the slowest aimed thing for a reason: the arena's bot is reactive, so it only starts
  leaving once the shot is near, and the travel time is what turns that into a dodge. It aims at where
  the avatar IS, never where it will be - leading a target that cannot see it coming is a scripted hit.
- `Rain` staggers in SPEED, not start time: a hazard's motion is written from outside every frame, so
  there is no delayed start to author, and every hazard is visible from the wave's first frame.
- `Bloom` is the ideal hazard for a reactive dodger: the correct move is always "further from the
  centre", which is what a clearance field says. Its hollow branch (`RasterizeClearanceGridJob`)
  measures the ring's own triangles, so a filled circle would be a different attack.
- `Sweep` pivots on its END (`pivot.x = 0`); a centre pivot is a two-armed propeller, twice the hazard
  and half the escape. Rotation costs nothing extra: angular velocity is a field of `ArenaHazard`.
- `Volley` thins its count to fit instead of packing, so it never closes; `FitAcross` promises AT LEAST
  one, so the free-capacity guard cannot be left to it.
- `HazardLayer` is `ValueRules.FirstLayerAbovePlayer`, the upper edge of the avatar's reserved band,
  so a hazard never draws BEHIND the avatar it is aimed at (a bullet the avatar hides is a hit nobody
  saw coming).
- Waves overlap by life/gap: at a 1.3 s gap against lives of two to five seconds, three or four
  patterns are in the air; `maxHazards` is only the ceiling that stops wide waves filling the arena.
- An attack's `position` and velocity are in the CAMERA's frame (hazards are parented to
  `ObjectId.Camera`, anchor centred), the frame the clearance field is built in. The spawner is an
  argument, not part of the context, so a test hands an attack a context and a recording spawner.
- The pool, job and spawner live in `ArenaHazardField`, shared by the menu and the sandbox; the entry
  stores the FULL-STRENGTH colour and the fade is applied at spawn and by the job.

`ColliderId` is stated per hazard and is not required to match what is drawn: `Bloom`'s ring is
hollow as a hitbox because the ring shape's own triangles are, so the centre is genuinely safe.

Pacing - how often a wave fires, how many hazards are live at once, how long each flies - is a
`[Serializable] Settings` block on `MenuScope`, mirroring `BackgroundShapesService.Settings`. No new
`.asset` is created. Buffers are allocated once at first use and kept for the session (a free list,
no per-spawn allocation).

## 6. Switching modes

`MenuBackgroundService` compares `GameData.Settings.Interface.MenuBackground` against what is live
every `Tick` and swaps - the same "re-apply every frame" shape `SafeAreaService` uses, and needed for
the same reason: **Settings is opened from inside the menu**, so a change has to land at once rather
than on the next entry into the screen. `BackgroundShapesService` is otherwise untouched; it simply
stops being registered as an unconditional `IInitializable`.

## 7. Files

**SDK** - `Models/Enums/Settings/MenuBackgroundKind.cs`, `Models/Names.cs`,
`Models/SettingGroups/InterfaceSettings.cs`.

**Services.Shared** - `Utils/SettingsValues.cs` (field, dropdown, changed handler, push-back).

**GamePlayer** - `Bots/Reflex/Models/ReflexProfile.cs`, `Bots/Reflex/ReflexBotSettings.cs`
(`ToRuntime(ReflexProfile)` plus the two menu defaults), `Models/LevelPlayerInfo.cs`
(`LaunchSource.MenuBackground`). `ReflexLookahead`, `ReflexMath` and every job are untouched - the
whole saving comes from a number the ring is already written to respect.

**Services.Root** - `Services/Bots/ReflexBotDriver.cs` (launch source → profile).

**UI** - `Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml` (one `DropdownField` plus its
`HintTooltipButton` in the Interface section).

**Localization** - `enum_menu_background_none|shapes|bot`, `settings_interface-menu-background`,
`hint_settings_interface-menu-background`.

**Services.Menu** - `MenuScope.cs`, `Services/IMenuBackground.cs`,
`Services/MenuBackgroundService.cs`, `Services/BackgroundBotService.cs`,
`Services/MenuAvatarService.cs`, `Services/Attacks/` (`IMenuAttack` + `MenuAttackContext` +
`IHazardSpawner`, `MenuAttackTuning`, `MenuAttackDirector`, and one file per preset),
`Models/MenuHazard.cs`, plus `Tests/` and its new `Services.Menu.Tests.asmdef`.

**Services.Root** - `Utils/BaseInframeService.cs`: `Dispose` is idempotent now. A background has two
owners (the router that switched it off and the scope that tears it down), and `Destroy` releases
pooled `ObjectId`s, so a second run corrupts the pool rather than throwing.

**Unity assets** - `Assets/Settings/Menu/MenuScope.prefab` gained `_botBackgroundSettings` and a
`_gameSettings` reference to the same asset `GameScope` points at.

**Docs** - this file, `Assets/Code/Services/Menu/CLAUDE.md`, and the root `CLAUDE.md` line calling
the shapes background the standing overdraw stress scene: it is no longer the default, and has to
say so.

## 8. Tests

- `Services.Menu.Tests` (EditMode) was added for this - the author authorized writing the `.asmdef`
  directly. **Its AssemblyBuilder asset in `Assets/Code/Architecture/` was NOT created**: those
  reference their parents by asset GUID and are produced by the Editor tool, so the two can drift
  until one is generated from the Editor.
- What is tested is deliberately the pure half: `MenuAttackDirector`, which owns the pacing, takes
  `deltaTime` as an argument and touches no Unity type at all. Five cases, and the two that matter
  are the concurrency cap and the gap between waves - both are what keep the field open for a
  reactive dodger, and neither is visible in a screenshot.
- **The first wave is exempt from the gap**, which the test says out loud: the director is born ready
  so the arena has something on screen the moment it opens rather than one gap later.
- The attack presets themselves are not covered yet. Their geometry is testable the same way (a
  context plus a recording spawner, no level anywhere), and that is the obvious next fixture.
- `Services.Shared.Tests`' localization locks cover the six new keys automatically.
- **`GamePlayer.Tests` carries the profile locks**, and they are the ones that matter most, since
  what they protect is the shipped bot: `ReflexProfile.Game` resolves to the same
  `ReflexRuntimeSettings` the current `ToRuntime(false)` does, field for field; `EditorPreview` keeps
  the `EditorHorizonScale` result; `MenuArena` resolves to `RingSlots == 1`. Beside them, one case
  against `ReflexLookahead` itself: a one-slot ring reports **zero builds** from `Advance` and still
  decides - the direct statement of "it does not compute a future frame".

## 9. Verify by hand

Play mode, Menu screen:

1. Settings → Interface → Menu Background. Three choices, `Bot` selected on a fresh settings file.
2. Switch to `Shapes` **without leaving Settings** - the old background appears immediately. Switch
   back and the arena returns; switch to `None` and nothing is behind the buttons.
3. Watch the arena for a minute: the avatar keeps clear of hazards, takes an occasional hit, flashes,
   and carries on. It must never leave the camera frame.
4. Levels → pick a level → Play. The level that loads is the one picked, not the arena - this is the
   `GameData.MetaInfo`/`Level` handoff, and it is the first thing to break if the guards in §4 are
   wrong.
5. Return from a run to the menu. The arena comes back, once, with no doubled hazards and no
   "grown mid-playback" warning in the console.
6. The profile, which no test can show you: set `ReflexBotSettings`' `DiagnosticsInterval` to 1 and
   watch the line the bot logs in the **menu** against the one it logs in a **game run**. The menu's
   horizon must read as full at one slot and its build count as zero; the game run must read exactly
   as it did before this change. Put the interval back to 0 afterwards.

## 10. The services as shipped

Moved here from `Assets/Code/Services/Menu/AGENTS.md`, which keeps the summary and links here.

`GamePlayer.Tests`' `ReflexProfileTests` pins that `ReflexProfile.Game` did not move when
`MenuArena` was added - the menu's tuning must never reach a real run.
`UserSettings.Interface.MenuBackground` (SDK `MenuBackgroundKind`: `None`/`Shapes`/`Bot`, default
**`Bot`**) picks what draws behind the buttons.

- **`Services/MenuBackgroundService.cs`** - the router. Compares the setting against what is live
  **every `Tick`** and swaps, which is needed rather than tidy: Settings is opened FROM the menu, so
  a mode picked in the dropdown has to land while the dropdown is still on screen. Same shape
  `SafeAreaService` uses. A background is **switched**, never rebuilt - `IMenuBackground` is
  `Activate`/`Deactivate`/`Tick`, and whatever an implementation allocated for itself is taken once
  and kept for the session. Both backgrounds are registered `AsSelf()` only in `MenuScope`, so
  VContainer never initializes or ticks the one the player did not pick.
- **`Services/BackgroundBotService.cs`** - the arena, and the project's demo of an **inframe level**:
  hazards are inframe objects carrying a real `ColliderId`, emitted while the player watches, with no
  file and no authored content anywhere. It loads an EMPTY level all the same, and only for the
  avatar - `PlayerService.AllowInput` (without which `BaseAvatarService` never asks the bot for a
  frame), `LevelSimulated`, an advancing clock, and `AddLevel`'s `AddCompositeShapes`, which is what
  registers every shape preset's triangles and therefore what makes a preset `ShapeId` usable as a
  hitbox. All four come from `_data.levelInitialized`, and `InitLevel` is the only thing that sets it
  (§4). **No loop range**: a wrap moves the playhead backwards, and a monotonic clock at 60 fps takes
  hours to reach `MaxFrameDuration`. The hazard pool, the one Burst motion job and the
  `IHazardSpawner` the attacks call are `Services.Shared`'s `ArenaHazardField`; this service owns
  one. **Two rules about `GameData`**: it claims a synthetic `LevelMetaInfo` only when none is valid,
  and clears one only when the live meta is still its own - `LevelView.Close` records what
  forgetting that costs.
- **`Services/MenuAvatarService.cs`** - `GameAvatarService` minus checkpoints and respawn.
  `ActiveBot` is the constant `BotKind.Reflex` (the arena is not a launch and offers no choice) and
  `AllowInput` is **false**, which is what stops the click that opens Settings from also walking the
  avatar. It needs no gate of its own: the only level the menu ever loads is the arena's, so with any
  other background selected `PlayerService` raises none of the events it subscribes to.
- **The attacks, the hazard pool and their numbers live in `Services.Shared/Arena/`** - shared with
  the sandbox screen, whose side panel fires the same presets by hand.
  `Assets/Code/Services/Shared/Arena/AGENTS.md` carries the preset notes. `BackgroundBotService` keeps only what
  is the MENU's: the empty level, the claimed meta, the bot, and a director firing waves on its own.
- **The bot in the menu is REACTIVE, not predictive, and every number in `ArenaSettings` is tuned
  around it** (§2, §3). An inframe object holds one keyframe per field, so it stands in the same
  place in every built future frame and the reflex ring sees K identical snapshots. That is why the
  menu runs `ReflexProfile.MenuArena` (`RingSlots = 1`, so no future frame is ever built), why
  hazards are slow and sparse, why the concurrency cap is hard, why `Aimed` is the slowest preset,
  and why `Bloom` exists at all - a ring growing from a point is the one hazard that needs no lead
  time to leave. A hit is decorative: `LifeCount` is 0 (`Immortality`) and nothing subscribes to
  `GameDeath`.

### `Services/BackgroundShapesService.cs` - the shapes, and the overdraw stress scene

Spawns `_settings.Total` random rotating shapes as decorative background (parented to
`ObjectId.Camera` via `_builder.AddInframeShape`, so they render/move with the menu camera).

- **Drawn bare and tinted**, picked at random out of `GameResources.ShapePresets`, and that is what
  makes this scene measure the right thing: the cost it exists to produce is fragment overdraw, and
  a textured quad's transparent padding is exactly what real geometry removed. A library that has
  not been generated yet resolves to `ShapeId.Null` - draws nothing, visible and harmless - rather
  than throwing, because the presets are generated output and a menu that cannot open is a bad way
  to learn that.
- **No longer the default** - `MenuBackgroundKind.Bot` is - and stays reachable through the dropdown
  because it is the project's standing overdraw stress scene, which is why the ratio is a dialable
  pair rather than one number (see `GamePlayer`'s AGENTS.md, "The opaque/transparent split").
- **The count is split by render path**: `lengthOpaque` and `lengthTransparent` take the opaque and
  transparent paths; the class defaults are 700/300 but the shipped `MenuScope.prefab` currently
  carries **0/1000**, so read the prefab before quoting a ratio.
- **They are interleaved**, not split into two contiguous blocks: the layer is the loop index, so a
  contiguous split would draw every opaque shape in front of every transparent one - the most
  favourable order early-Z can possibly get, and nothing a real level reproduces. The interleave is
  Knuth's selection sampling (`_random.NextFloat() * remainingTotal < remainingOpaque`), which still
  lands on exactly `lengthOpaque` opaque shapes.
- **The opaque half is generated at alpha 1** on purpose: an opaque material does not blend, so a
  lower authored alpha would be ignored at draw time and the stored colour would be a lie.
- **Pool sizing is its own job here**: the menu loads no level, so `PlayerService`'s preallocation
  never runs, and `Create` therefore calls `LevelPlayer.EnsureCapacity` itself with the counts it is
  about to spawn - without that the pools discovered the background one frame after it existed,
  costing a reallocation plus a "grown mid-playback" warning on every entry into the menu.
- Subclasses `BaseInframeService` (`Services.Root.Utils`) - same base class `Services.GameEditor`'s
  selection/camera-bounds overlays use - and implements `Create`/`Update`/`Destroy` against
  `LevelState`/`LevelFrameState`, with the actual per-shape rotation done in a Burst
  `IJobParallelFor`. `Transform`/rotation math here follows the same `defaults.xxx`-fallback
  convention documented in root AGENTS.md, even though every shape here always sets an explicit
  transform (no empty-keyframe case in practice, but the type still flows through
  `RectTransform2D`/`FrameMath`-adjacent code).
