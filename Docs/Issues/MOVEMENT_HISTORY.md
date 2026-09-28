# MOVEMENT_HISTORY

> **Status:** built and shipped; recorded 2026-09-08, extended 2026-09-17 with 18 (the balance read
> against Just Shapes & Beats, and the dash rebuilt around a target), 2026-09-24 with 19 (the
> shortest-dash floor at one body, the walk at 15), and 2026-09-28 with 20 (the floor moved to
> `ArrivedDistance`, the knockback shortened and brought closer). The constants are decided in the
> public `DocsPublic/en/docs/1_game/6_avatar.md`, which is the source of truth; `Docs/Architecture/AVATAR_MOVEMENT.md` is the
> mechanism.

The design record for the avatar's movement moving into the SDK: its balance frozen as constants, its
mechanism collapsed into one value type, and `Transform2D`/`RectTransform2D` following it down.

Read `CLAUDE.md`'s "The avatar's movement" for what shipped. This file is why.

## 1. Three tiers, and they had drifted

The avatar's tuning lived in `AvatarController.Settings`, a nested `[Serializable] class` whose
fields carried initializers, with `Assets/Settings/Game/AvatarSettings.asset` overriding them. Two
answers per number, and nothing anywhere compared them. Measured out of the asset YAML by hand:

| field | field initializer | shipped in the asset |
|---|---|---|
| `dashTime` | 0.2 | **0.15** |
| `dashCooldown` | 0.5 | **0.25** (0.35 in §10, 0.30 since §13) |
| `damageTime` | 0.3 | **0.2** |
| `collisionScale` | 0.5 | **0.4** |
| `knockoutSpeed` | 2 | **50** |
| `rotateLerpSpeed` | 0.3 | **30** |
| `moveSpeed`, `dashSpeed`, `avatarScale`, `dashInvulnerabilityTime` | — | unchanged |

`sizeSpeedInfluence` was worse than drifted: the field was added after the asset was last written, so
it appears in no serialized data at all and its shipped value rested entirely on `= 1f`.

The knockback is the one that mattered most, and it was invisible: `AvatarStepMathTests` pinned
`KnockoutSpeed = 2f`, so the shove was never once exercised at a twenty-fifth of the speed it has.
The tests were green and had never tested the game.

## 2. Why constants rather than better-kept settings

The obvious repair — make the asset authoritative and delete the initializers — was rejected. These
numbers are not a designer's to retune, for three reasons that all outrank the convenience:

- **Levels are authored against a derived quantity.** One dash reaches `DashSpeed * DashTime` = 7.5
  world units. A level built around crossing a hazard in one dash stops working the moment that
  product moves, however carefully either factor was adjusted.
- **`Docs/Bots/README.md` promises a bot and a player share them** — same speed, same dash, same
  hitbox, same damage. A promise about numbers does not survive numbers anyone can drag.
- **The bot corpus compares runs across sessions.** A count that moved because a slider moved is
  indistinguishable from a count that moved because a bot got worse.

So `BH.SDK.Rules.AvatarRules`, twelve `public const`s plus `ArrivedDistance`, in the SDK core (they
are plain floats and need no `float2`). It sits in `Rules/` and is the odd file there: every other
one bounds what an author or a player MAY set, and nothing in this one is settable at all.

`AvatarRulesTests` spells each value out a second time rather than reading the constant back — a test
that merely echoes the constant passes whatever anyone types. It also pins the RELATIONS: the 7.5
reach, a dash outrunning a walk, i-frames outlasting the dash, and the hitbox being smaller than what
is drawn.

The ten fields left `AvatarController.Settings` entirely (`DamageTimeout` came from elsewhere and
took a whole ScriptableObject with it — see §9). What stays there is exactly the cosmetics,
and that is now the membership test for the type.

## 3. Three copies of one state machine

The mechanism was already half-extracted — `AvatarStepMath` plus three value types in `GamePlayer` —
and `GamePlayer/CLAUDE.md` claimed "there is exactly one copy on purpose". That was true of the
ARITHMETIC and false of the STATE MACHINE around it, and the document did not distinguish them:

1. `AvatarController` held `_dashTime`, `_damageTime`, `_dashDirection`, `_knockoutDirection` and
   `_initialDashHasMove` as loose fields, plus a `TimePoint` **private to itself**.
2. `AvatarStepState` re-assembled the same six values every frame to hand to a free-standing `Step`.
3. `WarmReplayCheckpoint` (the warm bot's route verifier) restated the whole machine by hand —
   windows, sentinel and all. Its own header admitted why: *"TimePoint.IsActive is `window >= delta &&
   delta >= 0`, restated below rather than reached for, since that type is private to a class in
   another assembly."* It even carried a second "never" sentinel (`-1e9f` against `int.MinValue`).

The third copy was not carelessness. It was the only thing possible: `Services.Shared` sits three
assemblies above `GamePlayer`, and a private nested struct is reachable from nowhere. Moving the
mechanism BELOW both of them is what removes the reason.

## 4. `AvatarMovement`, and why it is a value

One `readonly struct` in `BH.SDK/UnityExtensions/Avatars/`, owning the position, both timers,
both directions and the launch flag, with `Step` on it. `AvatarStepState` and `WarmReplayCheckpoint`
both dissolved into it; `AvatarStepSpeeds` and `AvatarStepResult` moved across unchanged.

**A value, not an object**, and that was forced rather than preferred. The bake's repair pass REWINDS:
it keeps one of these per slot boundary and restores it wholesale when a window is re-planned. A
mutable controller would have to be unwound field by field, and the first field anyone forgot would
make the replay disagree with itself across a repair — the exact class of bug a verifier must not
have. The game simply reassigns its own copy each frame, which costs it nothing.

**It touches no Unity runtime**, which was the author's constraint and is what makes the sharing
possible: the clock arrives as a bare `float`, so the game passes the level clock (bent by playback
speed and the checkpoint ramp) and the bake passes the frame being replayed, and both get the same
arithmetic. `TimeData` could not be used — it is a `Core` type, and `Core` is above the SDK.

**One window stayed a parameter**: the i-frame one, because **0 is a real value** there — it switches
i-frames off, which a level authored around solid obstacles needs, and the bake is handed that choice
per run. `DamageBlocked`'s timeout was the other candidate and did not stay; see §9.

**Screen clamping was deliberately left out.** `BaseAvatarService.ClampToCameraView` reads the level's
own camera rect for the frame; pulling it in would make the mechanism depend on level state.

`AvatarStepSpeeds` kept its three fields instead of collapsing to a bare scale, even though all three
are constants now: `Step`'s behaviours worth testing — the arrival clamp suppressed during a dash,
damage outranking a dash, a knockback outrunning a walk — are about the RELATIONS between them, and
pinning those needs the freedom to vary them. `Default(scale)` is what the game and the verifier call.

## 5. The determinism defect found on the way

`AvatarController.Damage` drew `UnityEngine.Random.Range(0f, 2pi)` for the knockback direction when
the avatar stood exactly on the collision point. Two problems at once: a Unity-runtime call the new
struct may not make, and a break of the project's own rule that randomness is ADDRESSED, not drawn
(root `CLAUDE.md`; `Shared/Utils/HashRandom`) — on a path the PlayMode bot corpus replays across
sessions.

`AvatarMovement.Damage` takes the direction resolved and treats a zero one as "nowhere to be shoved".
That is the honest answer: the avatar was on top of what hit it, so there is no "away". Everything
else about the hit — the window, the effect, the lost life — still happens. Hashing a direction was
considered and rejected as inventing motion nobody asked for; the verifier had already made the same
call for the same case.

## 6. The transforms, and the two bridges they needed

`Transform2D` and `RectTransform2D` moved from `BH.Shared.Transforms` to `BH.SDK.Transforms`. Nothing
about either struct changed — same fields, same `Apply`, same `ApplyTo` overloads — so 70 files took
one `using` and nothing else, and the inspector-serialized `RectTransform2D` fields on
`AvatarInitData` were untouched (field names are what the YAML keys off).

`Transform2D` has **no production consumer at all** — only its own file and its tests — and was moved
rather than deleted on the author's call: an unused type in a library is ordinary.

Two dependencies blocked the move, since `Shared` references the SDK and never the reverse:

- **`BHMath`'s rotation primitives.** They moved down as `BH.SDK.Math2D`, deliberately as
  **non-extension statics**: `BHMath.RotateVector(this float2, …)` already exists, and a second
  extension with the same signature is ambiguous in every file with both namespaces in scope — which
  is most of the project. `BHMath` keeps its extension form and delegates, so ~200 existing call sites
  compile unchanged and there is still one implementation.
- **`BH.Shared.defaults`.** Only its eight TRANSFORM fields moved, as `BH.SDK.TransformDefaults`;
  `defaults` delegates them. Moving the type whole was rejected — it reaches for `alignment` and
  `color`, which stay in the consumer, and it is what every `GamePlayer` job falls back to for an
  empty keyframe collection.

## 7. Assemblies

`BH.SDK.UnityExtensions` gained `Unity.Mathematics` and `Unity.Collections` (the latter for
`RectTransform2D.GetCorners` alone). Its charter widened from "Unity-type conversion glue" to
"everything that genuinely needs Unity", which the transforms' `ApplyTo` overloads fit exactly and
`AvatarMovement` fits only in the weak sense of needing `float2`.

A **second SDK test assembly** was unavoidable: `BH.SDK.Tests` is `noEngineReferences: true`
and cannot reference `UnityExtensions` at any price. `BH.SDK.UnityExtensions.Tests` holds the
moved fixtures plus `Approx.cs`, a helper that delegates to `BHSDKMath.Approximately` so the tolerance
still lives in one place.

References were propagated through `Assets/Code/Architecture/` rather than by hand: the
`BH.SDK.UnityExtensions` builder asset was `_readonly: 1` (which makes `Build()` return without
writing anything at all) and is now a real node with its own parents, `Shared` gained it as a parent,
and `Tools/AssemblyBuilder/Build All` pushed the reference into every assembly that transitively needs
it. The builder rewrites `references` only — platforms, define constraints and precompiled references
survive it.

## 8. What was measured, and what a later session must not re-litigate

- The constants are the ASSET's values, read out of the YAML by hand. Do not "restore" any of them
  from the old field initializers; those never shipped.
- `AvatarStepMathTests`' `KnockoutSpeed = 2f` was a fixture bug, not a balance choice. The fixture
  reads `AvatarRules` now.
- The `WarmReplayCheckpoint` tests were not rewritten — they moved, because they were always tests of
  the state machine rather than of the bake, and they are the coverage `AvatarController` never had.

## 9. `GameSettings` deleted

`DamageTimeout` was left on an asset in the first pass, on the grounds that it is about the RESPONSE
to a hit rather than about moving and was therefore a designer's to tune. That distinction did not
survive contact with what the number actually is: it is how long a hit lasts as an EVENT, it sits
directly beside `DamageTime` in every piece of reasoning about damage, and the warm bot's verifier
counts a replayed hit with it — the same "a replay's count only means what the run's means" argument
that froze everything else.

So `AvatarRules.DamageTimeout` (1, the value the asset shipped — no drift this time), and
`Assets/Code/Services/Shared/GameSettings.cs` plus `Assets/Settings/Root/GameSettings.asset` are
gone. The type held one field and nothing else, so deleting it removed rather more than it looks:

- four scopes (`RootScope`, `GameScope`, `MenuScope`, `EditorScope`) lost a `[SerializeField]` and a
  `RegisterInstance`, and four YAML files lost the reference line;
- `GameCycleService`, `BotService`, `BotDependencies` and `WarmBotDriver` each lost a constructor
  parameter — `BotDependencies`' own header had explained why it carried a gameplay rule at all, and
  now carries none;
- `WarmBakeContext` lost its last avatar-shaped field and is down to **four**: framerate, duration,
  seed, start position. It began this work at fifteen;
- `AvatarMovement.DamageBlocked(time, timeout)` became `DamageBlocked(time)`, matching `InDash`,
  `InDamage` and `CanDash`, which had already stopped taking their windows.

**`BotCorpusTests` still restates the number**, and the comment there now says why that is deliberate
rather than a leftover: a corpus run only means something against runs it can be compared with, so the
test must fail when the constant moves rather than silently follow it.

## 10. The vulnerability window between two dashes

Reported as a suspicion — "if I can dash off cooldown, am I ever actually hittable?" — and it was
half true, which is the worse half.

**The intent was already in the constants.** `DashCooldown` is measured from the LAUNCH, not from
the landing, so the gap between `DashInvulnerabilityTime` ending and the next dash being legal is the
window in which a player who never stops dashing can be hit. In continuous time the mechanic worked:
0.25 minus 0.20 is 0.05 s of exposure per cycle, and no input could close it.

**What broke it is that the collision pass is a per-frame POINT SAMPLE.** `GameAvatarService` does
not ignore an i-framed avatar's collisions, it sizes its collider to zero — `CircleCollisionData
.IsValid` requires `Radius > 0`, so an invulnerable frame skips the whole `CollisionCircleShapeJob`
dispatch. `PlayerService` is an `ITickable` on raw `Time.deltaTime`, with no fixed step anywhere in
the avatar path. So the question is not "is the window open" but "did a frame land inside it", and a
0.05 s window is under one frame below 20 fps.

Simulated over 400k frames of perfect dash spam with a jittered frame time, at the old numbers:

| fps | touchable samples per dash | dash cycles with NONE |
|---|---|---|
| 60 | 3.0 | 0% |
| 30 | 1.5 | 0% |
| 20 | 1.0 | 7.9% |
| 15 | 0.57 | 42.7% |
| 10 | 0.50 | 50.3% |
| 6 | 0 | 100% |

A phone dropping to 15 fps under a heavy level spent nearly half its dash cycles literally
untouchable, and at 6 fps dash spam was permanent immunity. Nothing reported it, because a run that
takes no damage looks exactly like a run played well.

**Two changes, and they answer different halves.**

`DashCooldown` moved **0.25 → 0.35**, widening the window to 0.15 s — three sevenths of every cycle,
and wider than a frame at anything above ~7 fps. That is the balance answer, and it is the one a
player feels: dashing constantly now costs a real share of exposure rather than a rounding error.

`AvatarMovement.ExposedSinceDash` is the correctness answer, and it makes the gap a COUNTED SAMPLE
rather than an elapsed duration: a dash is refused until the avatar has actually been observed while
touchable at least once since the last one. `CanDash` is two gates now, and neither is redundant —
the cooldown answers the balance, the flag answers the frame rate. Below the frame rate where the
timed window fits between two frames, the dash simply comes back slower, which costs the player
rather than paying them; that is the only direction this may fail in.

**Every consumer calls `Observe` once per simulated frame, and the failure mode is fail-CLOSED** —
an avatar whose consumer forgets dashes once and never again. There are two: `AvatarController
.UpdateAvatar`, which covers the game, the editor preview and the menu arena at once, and `WarmBake
.StepReplay`. Both call it immediately after `Step` and after the dash decision, so a launch frame is
invulnerable when it is observed and cannot count as its own exposure — the same instant and the same
window the collider is sized from a moment later.

**Rejected: testing the frame INTERVAL instead of the instant.** Asking whether `[t - dt, t]` was
fully covered by the i-frames would also restore the guarantee, in one line and with no new state.
It was rejected because the launch frame's interval starts before the dash, so the frame a dash is
taken on becomes hittable — which breaks crossing a solid obstacle by dashing through it, the thing
the i-frames exist for. Fixed-stepping the avatar was rejected as the right answer to a different,
much larger question — and that question has since been settled the other way:
`PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §1 rejects the fixed step outright, so `ExposedSinceDash` is the
permanent answer here rather than a stand-in for one. It also records why the avatar's position was
never the frame-rate problem: `Step` is linear in dt.

**What it cost the bots.** Neither reads `DashCooldown` directly; both go through `CanDash`, so the
longer cooldown reaches them for free and the gate reaches them the moment `Observe` does. The one
real edge was in the warm bot's PLANNER: `WarmMath.CooldownSlots` rounded up with `ceil`, which lands
exactly ON the boundary when the cooldown divides the slot evenly — and the earliest legal dash is
now one verified frame PAST the cooldown, so the plan would have asked for a dash the verifier
swallows. It is `floor + 1` now, which differs from `ceil` in exactly that case. At the shipped
settings (`_verifyStride` 1, `_preferredStride` 2) it changes nothing; it keeps the "this pass may
only ever under-claim" promise true rather than nearly true.

The reflex bot needs no change, but it does get **less dash to spend**: it has three reasons to dash
(reach, escape, time) sharing one cooldown, and `WARM_BOT`'s own history records a corpus run where
eleven of twenty-two dashes went on reach and the cooldown was still running when the thing that
killed it arrived. `dashForReach` is already gated on nothing being due inside the horizon
(`settledGround || Recovering`), which is why this is a note rather than a second change — but it is
the first thing to look at if the corpus regresses.

**Pinned by** `AvatarDashGateTests` (SDK), whose frame-rate sweep asserts the game rule directly:
spam the dash at 240 down to 3 fps and every dash cycle must contain at least one touchable sample.
`AvatarRulesTests` gained `TheCooldown_OutlastsTheIFrames` and
`TheVulnerabilityWindow_IsWiderThanAFrame`, so the ordering can never be closed by a later edit.

**The corpus has to be re-baselined.** `DashCooldown` is one of the frozen numbers §2 froze, and this
is exactly the deliberate, whole-game change that paragraph describes — not a test to update.

## 11. The knockback that never fired, and why §5 read as if it could not happen

§5 above ends with "the avatar was on top of what hit it, so there is no away", and every word of it
is true of the case it was written for - what it did not say is how often that case comes up. It is
not the avatar landing exactly on a contact point. It is the avatar being INSIDE the collider at all.

`CollisionResult.CollisionPoint` came from `TriangleUtils.GetClosestPointOnTriangle`, which opens
with `if (u >= 0f && v >= 0f && u + v <= 1f) return p;` - the closest point on a FILLED triangle to a
point inside it is that point. So `AvatarController.Damage`'s `avatarPosition - CollisionPoint` was
exactly zero for the entire interior of every shape in the game, and `AvatarMovement.Damage` dropped
it as a zero-length direction. Getting well into a collider - the case a player most expects to be
thrown out of - was the one case that produced no shove whatsoever. Nothing threw, nothing logged,
the life was still lost and the damage window still opened; the avatar simply stood where it was.

`CollisionPointShapeJob` was worse in principle and harmless in practice: `PointTriangle` only
reports a hit for a point inside, so its collision point was ALWAYS the query point. Nothing consumes
it for a knockback today (the game and `WarmBake` both take the circle overload), which is why it
never showed.

**The fix is the object's own centre**, resolved in the job because the job is the only place that
holds the transform. Three reasons it beats the alternatives:

- Every shape has one, and it is where the baked geometry actually sits: `CollisionUtils
  .LocalToGlobalFast` maps local `0` to exactly `RectTransform2D.GetCenterPoint()`, and a shape's
  geometry is fitted to its bounding box (`Assets/Code/Core/CLAUDE.md`, "Shapes: geometry and the two render paths").
- The nearest EDGE was the obvious competitor and is wrong for composite shapes: the nearest edge of
  the triangle the avatar happens to be in is frequently an INTERNAL one shared with the next
  triangle, so pushing out through it pushes the avatar deeper into the same shape.
- It needs no second field. `CollisionPoint` has exactly one consumer shape - "the point to be shoved
  away from" - so restating the contract cost nothing and left `WarmBake` fixed for free.

The trigger is `math.length(closest - origin) <= math.EPSILON` rather than the barycentric inside
test, deliberately: what is being detected is "this point carries no direction", which also catches
an avatar centred exactly on a boundary edge, where the narrowphase reports a hit and the projection
returns the point unchanged.

**The residual is one case and it is not a defect**: an avatar sitting exactly on the object's centre
still has nowhere to be shoved, and it stays unshoved. Drawing a direction there is the thing §5
removed and it may not come back - the bot corpus replays these paths across sessions.

**Pinned by** `GamePlayer.Tests`' `CollisionKnockbackPointTests`: inside reports the centre and the
direction points away from it, outside still reports the real contact point, and the exact-centre
case is asserted to have no direction so the residual cannot be mistaken for a regression later.

## 12. The avatar that kept walking through a pause

Pausing just after a hit left the avatar sliding across the screen for as long as the pause menu was
open, over a level whose effects stood still and whose two clocks were both, verifiably, stopped.

`GameData.PlayerTime` is a `TimeData` - a `Time` and a `DeltaTime` - and it is the SNAPSHOT of the
inframe clock. `PlayerService.ProcessTime` only ever wrote it inside `if (_data.playInframe)`, so a
pause did not stop it, it FROZE it: `Time` stopped advancing and `DeltaTime` kept the value of the
last frame that really happened. That pair describes no moment at all, and the two halves of the
avatar read one each.

- Every window test takes `Time`: `InDash`, `InDamage`, `CanDash`, `InInvulnerability`. Frozen, a
  window that was open when the pause landed never closes.
- Every step takes `DeltaTime`: `AvatarMovement.Step` computes `targetSpeed * deltaTime`.

`AvatarInput.None` - which is what `BaseAvatarService.GetInput` returns the moment `AllowInput` goes
false - was not enough to stop it, and the reason is `GetTargetMove`'s branch order. Its first two
branches supply a direction of their OWN (`KnockoutDirection`, and the dash's launch direction or the
idle angle) rather than taking one from the input, precisely so that a hit cannot be steered out of
and a dash cannot be re-aimed. Only the third branch - ordinary walking - takes the input's direction,
which is why walking stopped. `PlayerService.Tick` raises `LevelSimulated` every frame whatever the
play state (the editor simulates while paused, by design), so `GameAvatarService.OnLevelSimulated`
went on calling `DriveAvatar` throughout.

**Which of the two actually slid is worth being exact about**, because it is not the one the symptom
suggests. The knockback always did, at `KnockoutSpeed` - 50, five times the walk - for every frame of
a pause taken inside the 0.2 s damage window. The dash did only when it was launched from a
STANDSTILL: `DashHadMove` makes a steered dash scale its speed by the length of the input still being
held (`targetSpeed = DashSpeed * length`), so an empty input takes that one to zero on its own, which
is also what releasing the stick mid-dash does in ordinary play. A dash tapped without a direction
falls back to full `DashSpeed` along the idle angle and slid like the knockback.

**The fix is the clock, not the avatar**: `ProcessTime` writes `PlayerTime` on both branches now, with
`DeltaTime` 0 while `playInframe` is false. A stopped clock reporting a zero delta is a consistent
state - windows hold where they are, every `x * DeltaTime` adds nothing, and a resumed run picks the
dash up exactly where it left off. Gating `DriveAvatar` on `AllowSimulation` instead would have fixed
the avatar and left `ReflexBotDriver` and the menu arena reading the same impossible pair.

**Why it reads as a gamepad bug.** Nothing here is device-specific, and the settings file says so:
the pad is on `Direction` mode with `dash_buttons` at the shipped `South | RightShoulder`, and Cancel
is `East` - no overlap, no second code path. What a pad changes is how often the windows are open when
Cancel is pressed: the dash button is under the thumb next to it and a Direction-mode player is inside
somebody's hitbox constantly. The same pause a moment later, on any device, behaves perfectly - which
is exactly what made it look like a property of the pad.

**Pinned by** `BH.SDK.UnityExtensions.Tests`' `AvatarPausedClockTests`: a zero delta moves the avatar
on none of the four ways into the step - walking, a steered dash, a standing dash, a knockback - and a
live delta still carries both the dash and the knockback, so the cases cannot pass by the step being
broken outright. **The clock half is not covered and cannot
cheaply be**: `PlayerService` needs a `LevelPlayer` and a built `LevelState` to construct, and
`Services.Root.Tests` has neither.

## 13. Dash cadence: why the cooldown cannot become the dash

Asked as a balance change - "make the dash have no cooldown, level the cooldown down to the dash
time, shorten the distance to compensate" - with a specific pair in mind: `DashTime` 0.20,
`DashCooldown` 0.20, `DashInvulnerabilityTime` 0.15. What came out of costing it is that the first
half is not reachable and the second half was answering a question that is already closed.

**Spam was never going to be immunity, and the i-frame window is not what decides that.** `CanDash`
is two gates, and `ExposedSinceDash` (§10) is only released by an `Observe` on a frame where
`InInvulnerability` was false - which is the same frame `GameAvatarService` gave the avatar its real
radius and the narrowphase actually ran. So at least one true collision sample separates any two
dashes, at any frame rate, by construction rather than by duration. Lowering the i-frames to 0.15
buys none of that guarantee; all it sets is how WIDE the window is.

**And 0.05 s is the exact width §10 measured and rejected.** With `ExposedSinceDash` in place it is
no longer immunity - but it makes the dash's CADENCE frame-rate dependent, since below ~20 fps the
dash waits for its sample rather than for its cooldown: 0.2 s between dashes at 60 fps, nearer 0.27
at 15. The balance would then be held up by the safety net, which is what
`TheVulnerabilityWindow_IsWiderThanAFrame` exists to forbid.

**THE STRUCTURAL RESULT, and it is the useful half of this entry.** Three relations, two of them
already pinned as tests:

- `DashInvulnerabilityTime > DashTime` - `IFrames_OutlastTheDash`. This is what makes crossing a
  SOLID obstacle by dashing through it work, and levels are authored against it.
- `DashCooldown > DashInvulnerabilityTime` - `TheCooldown_OutlastsTheIFrames`. Without it there is
  no window at all.
- therefore `DashCooldown > DashInvulnerabilityTime > DashTime`: **the cooldown is strictly longer
  than the dash by construction, and "a dash with no cooldown" is not expressible** without giving
  up the obstacle crossing.

Equalising them does not merely shrink the window, it MOVES it inside the dash - the avatar becomes
touchable while still travelling at `DashSpeed`. That is the worst place to spend exposure against a
point-sampled narrowphase: at 0.2 s and 37.5 u/s one frame at 60 fps covers 0.6 world units, so the
avatar tunnels past thin content that the same 0.05 s would have caught at rest. The gap belongs
after the dash.

**What the options actually cost**, at `MoveSpeed` 10, spam throughput measured as
`(reach + walk x (C - DashTime)) / C`:

| | reach | exposed | i-frames | spam | travel while touchable | invariants |
|---|---:|---:|---:|---:|---:|---|
| before | 7.50 | 0.15 s (43%) | 57% | 27.1 u/s | 1.50 u | all hold |
| asked for (0.2 / 37.5 / .15 / .2) | 7.50 | 0.05 s (25%) | **75%** | 37.5 u/s | 1.88 u | 2 of 3 broken |
| asked for, `DashSpeed` kept at 50 | 10.00 | 0.05 s (25%) | 75% | 50.0 u/s | 2.50 u | 2 of 3 broken |
| gap inside the dash (0.2 / 37.5 / .10 / .2) | 7.50 | 0.10 s (50%) | 50% | 37.5 u/s | **3.75 u** | obstacle crossing gone |
| **shipped: cooldown 0.35 -> 0.30** | 7.50 | 0.10 s (33%) | 67% | 30.0 u/s | 1.00 u | all hold |

Worth reading the second row twice: the change as asked makes the avatar both **faster and harder to
hit** (i-frames 57% -> 75%), so old levels would have become easier rather than unplayable. Either
direction is a break, which is exactly why it is settled before release rather than after.

**What shipped is one number.** `DashCooldown` 0.35 -> 0.30, and nothing else moved: `DashTime`,
`DashSpeed`, `DashInvulnerabilityTime` and therefore `DashSpeed * DashTime` = 7.5 are all untouched,
so **no authored level changes meaning**. The window goes 0.15 s to 0.10 s - a third of every cycle
instead of three sevenths - and the dash comes back 17% sooner. 0.30 is the floor: the window is
then exactly the tenth of a second `TheVulnerabilityWindow_IsWiderThanAFrame` requires, and that
test now compares against `0.1f - Tolerance` because sitting ON a floor must not be decided by float
subtraction.

**What it costs the reflex bot**, without a line changing: `PickReflexTargetJob`'s `escapeIsDue`
dead zone is `(DashInvulnerabilityTime, DashCooldown]`, so it narrows from 0.15 s to 0.10 s - the
time dash is disciplined in a narrower band and will spend slightly more often. Both bots read the
constant through `CanDash`, so the shorter cooldown reaches them for free.

**The corpus has to be re-baselined**, for the reason §2 gives: this is a deliberate whole-game
balance change, not a test to update.

## 14. The avatar that would not die

Reported as "the player dies and the avatar stays alive". Both halves of that turned out to be true
in different ways, and neither was the one the phrasing suggests.

- **`OpenMenuOnLose = false`, the DEFAULT**: there is no death event for the avatar at all.
  `CheckpointService` eases the clock, and `GameAvatarService.ApplyRespawn` TELEPORTS the avatar to
  the checkpoint on the next simulated frame. It does not die - it blinks.
- **`OpenMenuOnLose = true`**: `LevelStopped` reaches `DestroyAvatar`, which removes the inframe
  objects on the spot. Not "stays alive" but the opposite - gone with no frame in between.

**`Core`'s `AvatarPresenceRamp` is the answer to the first**, and it is deliberately the same shape
as `CheckpointRamp`: a pure value over REAL seconds, so the one piece of arithmetic in the feature is
exercised in EditMode rather than only by eye. `AvatarController` holds the `presence` it produces
and MULTIPLIES it into `avatarScale`, which buys three things without a line anywhere else:

- a level that shrinks the player through its own Player Size track still shrinks it while the spawn
  plays, and one that hides the player outright wins over an arrival still running;
- `CollisionRadius` is that same scale times `CollisionScale`, so an avatar at presence 0 has radius
  0 and `CircleCollisionData.IsValid` skips the whole narrowphase dispatch - departure costs nothing
  rather than being filtered somewhere;
- the editor's preview player and the menu arena drive the same controller, so both get it.

**The spawn is on `Reset()` and that is the whole of its wiring.** Every route back into a run
already goes through it - a level starting, the pause menu's Restart, a checkpoint respawn - so none
of the three had to learn the animation exists. A death cannot be expressed that way (it is not a
fresh start), so `Despawn()` is its own call, made by `GameAvatarService` off
`GameCycleService.GameDeath`.

**The two eases are not symmetric, and that was the point of asking for them separately.** A spawn is
`OutBack`: it goes past its own size and settles, which reads as being PUT into the level. A despawn
is `OutQuad` decaying - presence drops fast and the last of it lingers, so the body compresses to a
point and the point holds for a beat instead of blinking out. Reversing either makes a birth read as
a deflation and a death as a snap. `AvatarRules.SpawnTime` is ONE number (0.2 s) for both, because
what a player reads is the shape of the curve rather than its length, and two durations would be two
knobs for one decision.

**The spawn overshoot reaches the hitbox, and it is safe by a margin rather than by a clamp.**
`OutBack` peaks near 1.1, `CollisionScale` is 0.4 of the drawn body, and `0.4 x 1.1 = 0.44` is still
inside the `0.5` the silhouette occupies - so even at the peak of the pop the hitbox is smaller than
what is drawn, which is the promise `AvatarRules` makes about it in the first place. That relation
spans two assemblies and is therefore asserted rather than left to two constants:
`AvatarPresenceRampTests.TheSpawnOvershoot_KeepsTheHitboxInsideTheSilhouette`. Clamping the presence
instead was rejected - it would have taken the pop with it.

**The clock is the inframe one and needs no new plumbing.** `PlayData.timeInframe` accumulates raw
`Time.deltaTime` with no `speedModifier` on it, so an arrival takes `SpawnTime` whatever speed the
run was launched at, and freezes with a pause - which is only true since §12 made a stopped clock
report a zero delta rather than its last live one.

**THE AVATAR IS REALLY REMOVED, and that landed in a second pass.** It first shipped scaled to
nothing and still present, which left a corpse standing at size zero; each avatar service now
destroys it on the frame `AvatarController.IsDespawned` goes true, which is the LOCAL half of
`Docs/Plans/MULTIPLAYER_PLAN.md`'s asynchronous removal - the request is `Despawn()`, the ramp is the
delay, the destroy is the removal. Two consequences worth knowing before touching that code:

- **`GameAvatarService.ApplyRespawn` moved above the `HasAvatar` guard and creates the avatar it
  needs.** A death now really removes it, so by the time the checkpoint rewind asks for a respawn
  there is nothing left to move - left below the guard, a run would die once and never come back.
- **A teardown may not wait.** `DestroyAvatarNow` is what `OnLevelStopped` takes: the frame that
  stops playback is the frame `LevelState`'s native collections go away, so an unfinished ramp
  would write into freed memory. The departure is a nicety on every path that has a future and is
  skipped outright on the one that does not - which is why the `OpenMenuOnLose = true` route, the
  menu arena's exit and the editor's still show no departure.

**AND THE RAMP REFUSES COMMANDS.** Steering and the dash are both gated on it (`steerable` in
`UpdateAvatar`, an early return in `Dash`), because an avatar being put into a level is not yet the
player's to steer and one compressing to a point is no longer theirs. What is blocked is the
COMMAND, not the physics: a knockback in flight still carries, and none can start, since the whole
ramp is invulnerable.

## 15. The dash that twitched on the spot

Reported as: with a cursor mode on, dashing without giving a direction makes the avatar jitter in
place instead of dashing. It is one of the oldest-looking symptoms in the game and neither half of
its cause reads as wrong on its own.

`AvatarInput.GetDashDirection` returns the vector to the cursor, or ZERO when the avatar is already
standing on it - which is exactly the case a player produces by tapping dash without moving the
cursor first. `AvatarMovement.StartDash` records that as `DashHadMove = false`, and `DashHadMove` is
what arms the branch in `Step` that pins a dash to its launch direction while a target is being
chased:

    if (hasTarget && inDash && DashHadMove) { direction = DashDirection; length = 1f; }
    else if (hasTarget) { /* chase the cursor */ }

Unarmed, every frame of the dash took the chase branch. `GetTargetMove`'s dash branch then threw the
avatar out along its snapped idle angle at `DashSpeed`, and the very next frame the chase hauled it
back to the cursor at the same speed. **A dash that is not locked is a dash fighting the thing that
asked for it**, once per frame, for the whole of `DashTime`.

**The fix is to make sure the argument is never zero**, not to special-case the branch: with a real
direction `DashHadMove` is true, the lock applies, and a directionless dash behaves exactly like a
steered one. That also matches what a dash IS - accelerated movement that cannot be stopped - rather
than adding a fourth case to a state machine whose branch ORDER is already the load-bearing part.

**The substitute direction is ADDRESSED, NOT DRAWN**, and this is the second time that rule has
decided an avatar question (§5 was the first, for the knockback). `UnityEngine.Random` here would
make two replays of one run diverge, on a path the PlayMode bot corpus compares across sessions.
`AvatarController.ResolveDashDirection` hashes the run's own seed against the dash's ordinal
(`HashRandom`, its own channel) into an angle: arbitrary to a player, identical to a replay, and a
different one for every dash of the run rather than the same escape hatch every time.

**Pinned by** `AvatarPausedClockTests.ADashWithADirection_KeepsItWhileATargetIsChased`, which puts
the target BEHIND the avatar - the exact pull that used to win - and asserts the dash travels its
launch direction anyway, plus its twin asserting that a zero launch does not arm the lock, so the
contract the controller is upholding is written down where the mechanism lives.

## 16. The heading read off the SPEED, and the warm bot walked sideways

Reported as "the warm bot moves sideways, functionally it is fine". Both halves were exact: the
position was right on every frame and only the direction the avatar FACED was wrong.

**The look is gated on speed, and the heading was riding along with it.**
`AvatarController.UpdateAvatar` decides a travelling look from `step.TargetSpeed` against
`TravelSpeedThreshold` (a fifth of what this frame's scaling allows) plus a `TravelHoldTime` tail -
which is right for the trail, the squish and the eyes, all of which flicker if a crawl counts as
travel. The heading was assigned inside the same two branches: `step.MoveAngle` in the travelling
one, `targetIdleAngle` - a snap to the nearest quarter turn - in the other.

**A followed route reports the ROUTE's speed, not a walking one.** The warm bot steers by TARGET, and
`AvatarMovement.Step` deliberately reports the speed actually TRAVELLED when a target is being
chased: an avatar following a baked route lands exactly on its target every frame, so the number the
look reads is the route's own speed. A plan that crosses a wide camera on a coarse stride moves well
under a fifth of walking speed for long stretches, so the look said "standing still" for most of a
run - and the heading was therefore being lerped onto an axis while the avatar slid along a diagonal.
That is the whole of "sideways". The reflex bot never showed it: it steers by DIRECTION, where
`TargetSpeed` is the setting rather than the travel, so its look is travelling whenever it moves.

**The zero direction was the sharper half.** `AvatarStepResult.MoveAngle` is `atan2(0, 0) = 0` when
nothing drives the avatar - "facing +X", not "no answer" - and `TravelHoldTime` keeps the travelling
branch alive for a tenth of a second after the last moving frame. Every arrival inside that tail
therefore yanked the heading towards the right at `RotateLerpSpeed`, on a route AND on a cursor: a
player releasing a key was turned to face right while stopping, which nobody had named.

**The fix is one decision, lifted out of the branch**: `AvatarController.ResolveHeading` faces the
direction the avatar is DRIVEN in whenever there is one (the drive direction, not `Moving`, so a
dash launched from a standstill still faces the way it is thrown), holds the current angle while a
stop is still settling, and only settles onto the idle snap once the avatar has genuinely stopped.
The travelling look keeps its threshold; it just stopped answering a question that was never about
speed. Pinned by `Services.Shared.Tests`' `AvatarHeadingTests`.

## 17. The third dash gate, and the dash the warm bot threw away

`AvatarController.CanDash` asked `AvatarMovement.CanDash` and nothing else, while `Dash` refuses
first on `_presenceRamp.IsRunning` (§14) and says nothing about it. A player cannot tell: the press
is simply not taken. **A bot can, and it is what a bot reads before deciding a dash is available.**

`WarmBotDriver.ConsumeDash` marks a route slot's press SPENT the moment it believes the dash was
taken - the debounce that turns a slot into an edge - so a route dashing across its first slot lost
that dash for good and walked into the thing the dash existed to cross. Every run opens inside the
ramp (`AvatarRules.SpawnTime`, 0.3 s), and so does every checkpoint respawn. This is the same
failure the cooldown already produced once, from a second source, which is why the driver's own
comment now names all three questions rather than two.

**`CanDash` asks exactly what `Dash` asks now**, ramp included, and the warm bake's route verifier
sits through the opening ramp for the same reason (`WarmBake.StepReplay`): a replay that walked those
frames certified the rest of the level from a position the game reaches late or not at all. Only the
start is modelled - a route has no respawns in it, for the same reason it has no life count.

## 18. Read against Just Shapes & Beats, and the dash that aims at a point

The avatar's balance was re-read against the genre's reference implementation, and the dash was
rebuilt around a target rather than a direction. Both landed together because the second was only
worth doing once the first had said what the numbers were for.

### What was measured, and how

*Just Shapes & Beats* v1.6.50 is IL2CPP, so its decompiled dump carries names and field offsets but
**no method bodies** - every value lives in `GameAssembly.dll`. The numbers below were read by
disassembling each method at its dumped RVA and resolving the rip-relative float constants: not from
the wiki, and not inferred from play. Every one is a literal in a `.ctor` or a `start()`.

**Its clock is a FRAME, not a second.** `SimpleTimer.update` subtracts exactly `1.0` per tick
(`0x4DEB9C`), and the simulation runs in `FixedUpdate` at a Fixed Timestep of `0.0166667`
(`globalgamemanagers`, TimeManager) - so every window it has is a tick count at 60 Hz. Its speeds are
**units per frame**, integrated with no delta (`PhysicComponent.update`, `0x109F32D`).

**Its world is 1280 x 720 units** (`ResolutionManager.FLASH_WIDTH/HEIGHT`, `0xB98A8E` / `0xB98AA2`),
which `CameraFlash.boundsFOV` divides by the zoom. `Stage.STAGE_WIDTH/HEIGHT` (720 x 480) is legacy
Flash scene furniture and is NOT what gameplay is clamped to - taking the wrong pair puts every
conversion out by a factor of 1.5. Against this game's 10-unit camera height, **1 JSaB unit = 1/72
world unit**.

### The two games side by side

Converted at that factor, against this game's values as they stand after this section:

| | JSaB | in this game's units | Bullet Hero | |
|---|---|---|---|---|
| Walk | 5 u/frame | 4.17 u/s | **10 u/s** | 2.4x faster here |
| Dash speed | 20 u/frame (x4 walk) | 16.7 u/s | **50 u/s** (x5 walk) | |
| Dash duration | 9 frames | 0.15 s | **0.15 s** | identical, arrived at independently |
| Dash reach | 180 u | 2.5 u | **7.5 u** | 3x further here |
| Dash cooldown | 10 frames, from the LANDING | 0.167 s (0.317 from launch) | **0.3 s from launch** | effectively the same |
| Dash i-frames | 19 frames | 0.317 s | **0.3 s** | |
| Knockback | 10 u/frame, no decay | 8.3 u/s, 4.2 u | **50 u/s, 10 u** | |
| Knockback lockout | 30 frames | 0.5 s | **0.2 s** | |
| I-frames after a hit | 60 or 120 frames | 1.0 / 2.0 s | **1.0 s** | theirs varies with save progress |
| Hitbox radius | 8 u | 0.111 u | **0.15 u** | |
| Body half-extent | ~20 u | ~0.278 u | 0.25 u | near enough to equal |
| Hitbox / body | 0.4 | | **0.6** | theirs is the more forgiving |

**The scales turned out to be the same game.** A body of 0.278 against 0.25, at screen heights that
differ by a factor nobody chose - that is the genre's own sizing arrived at twice, independently.
What differs is the TEMPO: this game walks 2.4x faster and dashes 3x further, and that is a
deliberate difference in what a level may ask for rather than an error to be corrected.

### What was taken, and what was refused

**Taken: the hitbox came in**, 0.4 of the drawn body to 0.3 (radius 0.2 to 0.15), most of the way to
their 0.4-of-half-extent and reading as the same generosity.

**Refused: their i-frame arrangement.** In JSaB the dash's i-frames (19 frames) are EXACTLY the dash
plus its cooldown (9 + 10), so a player holding the dash button is **literally invulnerable** - there
is no frame at all between one dash's protection ending and the next beginning. That is coherent for
a game about surviving a song, and it is not this one: 10 and 13 are what this project spends to keep
dash spam costly. What WAS taken is the shape - i-frames covering the whole cycle - with the one
frame of exposure 13 requires put back by construction rather than by a gap in seconds.

**Refused: their knockback.** 4.2 units over half a second reads as a nudge; this game shoves 10
units over 0.2 s, because a hit here has to RELOCATE the player rather than annotate them. Theirs
also never decays (`vx`/`vy` are integrated untouched, `PhysicComponent.update`), which is what lets
it afford to be slow.

**Not applicable: the dash attack.** `HeroDashComponent.startDash` ends with
`CollisionCircleComponent.attackTargets(hero, Enemy.allCollision, x, y, 75, vx, vy)` (`0x8CD6E8`) - a
one-shot circular query of radius 75 u (1.04 units here) at the instant of launch, calling
`onHitByTarget` on whatever it finds. It deals no damage itself: what happens is each target's own
business, and almost no content responds, which is why a player never notices the mechanic exists. It
is a hook for level scripting rather than part of the loop, and this game needs no equivalent.

### The dash that aims at a point

The measurement answered a question it was not taken for. A direction player steers their dash frame
by frame - `GetTargetMove` reads this frame's stick - while a cursor dash was LOCKED to its launch
direction (15's fix), so the two inputs were not the same mechanism and the cursor was the worse one.
JSaB cannot answer this, having no cursor mode at all.

**A dash is now one shape scaled by one number.** `AvatarMovement.DashFraction` scales the travel,
the i-frames and the cooldown TOGETHER; `ResolveDashFraction(distance, reach)` turns a cursor
distance into it. Beyond the reach it saturates at 1; inside the reach it is `distance / reach`, so
the dash ends exactly on the point; below `AvatarRules.MinDashFraction` - one world unit of reach -
it is zero and **no dash is taken at all**.

**Scaling all three together is what makes the two inputs equal**, and it is the whole of the
argument: two half dashes cost exactly the time one full dash costs and cover the same ground, so
neither input is faster down a straight line. The cursor buys the ability to stop on a point, and
pays one extra touchable frame per dash for it, since every launch has one. Scaling the travel alone
would have handed a cursor player a free dash for aiming close, which is the exploit this forecloses.

**The floor is mechanical rather than a balance decision.** Without it the fraction runs to zero as
the cursor approaches the avatar, and a pointer resting a hair away launches a dash every frame -
each one a trail, a sound and a statistic. One unit (two avatar bodies) holds the shortest dash at
0.02 s with 0.04 s windows. It was 1/3 of the reach first, which held the cooldown at 0.1 s and the
rate at ten a second; a unit trades that headroom for being able to dash a gap two bodies wide.

**The launch direction left the value entirely**, and 15's fix with it. The lock existed because a
re-aimed dash oscillated around a point it had overshot - and a dash sized to its target cannot
overshoot, so there was nothing left to prevent. `Step` clamps the travel to the distance remaining,
which is the guarantee that survives a level moving its Speed track mid-dash.

**A dash with no direction is refused now**, which deleted `AvatarController.ResolveDashDirection`
and a `HashRandom` channel with it. 15 gave a standstill dash an ADDRESSED random angle - arbitrary
to the player, identical in a replay - because the alternative on offer was the twitch. Refusing
costs the player nothing they can see and removes a number from a path the corpus replays: a
reproducible random direction is still a direction the player did not choose, which is precisely what
a high-skill player cannot build on.

**Both bots moved with it.** Reflex is a direction bot and keeps full-length dashes, but its
`escapeIsDue` guard - `secondsToHit > i-frames && secondsToHit <= cooldown` - became EMPTY the moment
those two constants became equal, and was removed as dead code rather than repaired. The warm bot is
a CURSOR bot (`AvatarInput.FromTarget`), so the rules apply to it whole: its route target used to be
an interpolated point, which at the launch frame sits exactly on the avatar and asks for a fraction
of zero - the bot would have lost every dash it planned. Its follower now aims at the far end of a
dashing leg for that leg's whole length.

**The player-facing statement of all of this is `DocsPublic/en/docs/1_game/6_avatar.md`, and it is the SOURCE OF
TRUTH rather than a summary**: the values are decided there, and `AvatarRules`, `AvatarRulesTests`
and both bots are built to match it.
## 19. The shortest-dash floor at one body, and the walk at 15

**The floor went to zero and came back at its minimum.** `AvatarRules.MinDashFraction` was one world
unit of reach (18). It was first removed outright: `ResolveDashFraction` refused only at
`ArrivedDistance`, and a cursor a hair away got a dash a hair long, rate-limited by
`ExposedSinceDash` alone to every other frame - each one a trail, a sound and a statistic for a move
nobody could see. The author then asked for the floor back at its minimum. That is **one avatar body
(`AvatarScale`, 0.5 u) of reach**, 1/15 of a full dash: the smallest distance at which a dash carries
the avatar off its own footprint. The shortest dash runs 0.01 s with 0.02 s windows, and those
windows cover the next frame at 60 fps, so the ceiling is every third frame, 20 a second.
`TheShortestDash_StillWaitsForAnObservedFrame` pins the one-frame exposure at that length.

**`MoveSpeed` went from 10 to 15**, by the author's decision after the comparison below. The dash
(`DashSpeed` 50, reach 7.5) and the knockback (50) were left alone, so both are now 3.3 times the walk
rather than five.

The comparison that preceded it, in screen heights (this game 10 u, Afterbeat 40 u at its neutral
zoom, JSaB 720 px) and in the player's own body widths (0.5 u, 1 u, ~0.56 u respectively):

| | Bullet Hero (at 10) | Afterbeat | JSaB |
|---|---|---|---|
| Walk, screens/s | 1.0 | 0.55 (`VGPlayer.DEFAULT_SPEED` 22) | 0.42 |
| Walk, bodies/s | 20 | 22 | 7.5 |
| Dash reach, screens | 0.75 | 0.1-0.5 (boost 80 u/s held 0.05-0.25 s), plus a decay tail | 0.25 |

So at 10 the walk was already the fastest of the three in screens and level with Afterbeat in bodies;
15 puts it ahead on both. What the table does not measure is how a cursor player feels in a precise
section: the avatar chases the pointer at the walk speed, so the lag after a flick is distance over
`MoveSpeed`, and that latency is what 15 cuts by a third.

**What moved with it**: `AvatarRulesTests.MoveSpeed_IsFifteen`, and every bot number derived from the
walk - the warm bake's stride calibration (`StrideForCell`) reads `AvatarRules.MoveSpeed` and adapts
by itself, while a corpus run taken at 10 is not comparable with one taken at 15. The menu arena's
attack speeds were tuned against 10 and were not retuned; a faster avatar only makes them easier.

## 20. The floor dropped to arrival distance, and the knockback pulled in

Two more constants moved on 2026-09-28, on the author's call, independently of each other and of §19.

**The shortest-dash floor left `AvatarScale` and became `AvatarRules.ArrivedDistance`.**
`AvatarRules.MinDashFraction` was one avatar body (`AvatarScale`, 0.5 u of the 7.5 u reach, §19). It
is now `ArrivedDistance` (0.01 u) - the same constant `AvatarInput` already uses to decide "you are
standing on your cursor", so the floor and the arrival test are now the same distance rather than two
numbers that happened to disagree. A cursor target nearer than `ArrivedDistance` is still refused (the
avatar is already there); everything else gets a dash that ends on the cursor. This is not a return to
the zero-floor tried and reverted at the start of §19: that attempt refused only at `ArrivedDistance`
too, but the floor now sits exactly there rather than one body above it, so the two are functionally
the same change arrived at twice. At the bottom of the range `ResolveDashFraction` returns a fraction
under 0.002, which makes the dash's own travel, i-frames and cooldown far shorter than a single frame
- `ExposedSinceDash` (§10) is now the only thing that paces a chain of minimum dashes, so the ceiling
is a dash at most every other frame rather than a duration expressible in seconds. Nothing about
`DashFraction`, `ResolveDashFraction` or `ExposedSinceDash` changed; only where the floor sits moved.

**The knockback shortened in time rather than in speed.** `DamageTime` (the knockback's own window)
moved 0.2 s -> 0.15 s. `KnockoutSpeed` stayed at 50 u/s, so the shove distance came down with it,
10 u -> 7.5 u - exactly one full dash, three quarters of a default screen height. `DamageTimeout` (the
separate 1 s hit-debounce) is untouched, so it now covers very nearly seven times the knockback
instead of five.

Cutting the speed instead (to 30 u/s, holding 0.2 s for the same 6 u) was tried first and read as a
nudge rather than a knockback - the earlier hit still registers as a hit, but the avatar barely moves,
which undersells the shove. 10 u had been thrown out for the opposite reason: in dense sections it
routinely landed the avatar somewhere it could not recover from before the next hazard. Shortening the
window instead of gentling the speed keeps the shove feeling like a shove and only shrinks how far it
carries.

| | before | after |
|---|---|---|
| `DamageTime` | 0.2 s | **0.15 s** |
| `KnockoutSpeed` | 50 u/s | 50 u/s (unchanged) |
| shove distance | 10 u | **7.5 u** |
| `DamageTimeout` | 1.0 s | 1.0 s (unchanged) |
| timeout : knockback ratio | 5x | ~6.67x |

**The corpus has to be re-baselined for both changes**, for the reason §2 gives: these are the
deliberate, whole-game balance changes that paragraph describes, not test data to update. A run taken
before 2026-09-28 is not comparable with one taken after it - the dash floor changes how often a
minimum-length dash fires under a resting cursor, and the shove changes how far a hit displaces the
avatar and therefore what a level's recovery room has to allow for.
