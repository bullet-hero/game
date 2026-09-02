# MOVEMENT_HISTORY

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
| `dashCooldown` | 0.5 | **0.25** (0.35 since §10) |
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

One `readonly struct` in `BulletHeroSDK/UnityExtensions/Avatars/`, owning the position, both timers,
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

`BulletHeroSDK.UnityExtensions` gained `Unity.Mathematics` and `Unity.Collections` (the latter for
`RectTransform2D.GetCorners` alone). Its charter widened from "Unity-type conversion glue" to
"everything that genuinely needs Unity", which the transforms' `ApplyTo` overloads fit exactly and
`AvatarMovement` fits only in the weak sense of needing `float2`.

A **second SDK test assembly** was unavoidable: `BulletHeroSDK.Tests` is `noEngineReferences: true`
and cannot reference `UnityExtensions` at any price. `BulletHeroSDK.UnityExtensions.Tests` holds the
moved fixtures plus `Approx.cs`, a helper that delegates to `BHSDKMath.Approximately` so the tolerance
still lives in one place.

References were propagated through `Assets/Code/Architecture/` rather than by hand: the
`BulletHeroSDK.UnityExtensions` builder asset was `_readonly: 1` (which makes `Build()` return without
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
much larger question.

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
