# CLAUDE.md — Assets/Code/GamePlayer/Utils

Read `Assets/Code/GamePlayer/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Utils/

static math/helpers consumed by the Jobs (`FrameMath`, `LevelPlayerMath`,
  `AudioMath`, `EffectMath`, `PostProcessingMath` — parallel to `EffectMath`/`AudioMath`, one `Get*`
  per effect, theme-aware for Bloom/Vignette/LiftGammaGain/ShadowsMidtonesHighlights,
  `CollisionUtils`, `NameUtils`).
  - **The avatar's movement is NOT here any more** — it is the SDK's `BH.SDK.Avatars.AvatarMovement`
    (`Assets/Plugins/BulletHeroSDK/UnityExtensions/Avatars/`). It used to be `AvatarStepMath` plus
    three value types in `Models/`, placed in this assembly because `Services.Shared` references it
    and not the reverse, so the bake — native, jobs-bound, therefore this assembly's — could reach it
    while `AvatarController` could not have been reached the other way. Moving it into the SDK put it
    below BOTH of them and collapsed something the old note got wrong: **there was exactly one copy of
    the ARITHMETIC and three of the STATE MACHINE around it.** The controller held the timers as loose
    fields, a per-frame `AvatarStepState` re-assembled them, and this assembly's own
    `WarmReplayCheckpoint` restated the whole thing by hand — its header said so — because the
    `TimePoint` it needed was private to a class three assemblies above. `WarmBake` now replays an
    `AvatarMovement`, which is the value the player's avatar is moved by.
  - **`AvatarStepResult.TargetSpeed` is the speed TRAVELLED, not the setting** (over in the SDK with
    the rest of it, but recorded here because this assembly is where the bug it fixes was seen), and
    the distinction is what separates
    a crawl from a sprint for everything downstream. In target mode the last fraction of a unit is
    approached at the speed that fraction needs; the position is identical either way (the snap onto
    the target was already exact), but `AvatarController` reads it back to decide whether the avatar
    is travelling at all. Before that, following a route reported full walking speed for a step of a
    hundredth of a unit, so the move trail was emitted at sprinting velocity while the avatar
    crawled - the particles sat under it instead of behind it - and the flag flipped at frame rate
    around `ArrivedDistance`, blinking the trail and restarting the stop-squish spring several times
    a second. **The dash and the knockback are deliberately exempt**: both cover a distance the
    balance is built on rather than closing on a point.
