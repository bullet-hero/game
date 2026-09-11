# A non-looping effect: what it actually does, and how to fix it

Designed, not built. The fix lives in a `.vfx` asset, which only the author edits.

`EffectObjectCore.Loop` off is documented as "runs once instead of restarting". Authors report that
such an effect looks as though **alpha over life stopped working**. It did not. This is what is
really wired, measured from the asset rather than assumed, and what to change.

## What the graph actually does

Both `Assets/Art/VisualEffects/UniversalVFX_Local.vfx` and `UniversalVFX_World.vfx` — the two are
the same graph with the same node ids, so **every step below is done twice**.

```
             Loop ──────────────────────────► VFXSpawnerConstantRate.Activation
               └── LogicalNot ──────────────► VFXSpawnerBurst.Activation

     ParticleCount ──┬────────────────────► VFXSpawnerConstantRate.Rate      (particles / second)
                     └────────────────────► VFXSpawnerBurst.Count            (particles, once)

    LifetimeBounds.x ─┐
    LifetimeBounds.y ─┴─ Operator.Random ──► SetAttribute lifetime           (Initialize)
```

- There is **one** spawner context holding **both** spawner blocks, and it feeds **one**
  `VFXBasicInitialize`. `SetAttribute lifetime` lives in that Initialize.
- `Loop` therefore decides only WHICH spawner runs. It reaches nothing else.
- Colour and alpha over life are `AttributeFromCurve` / `SetAttribute` blocks in the
  `VFXMeshOutput` context, driven by the particle's own age against its own lifetime.
- The burst is `repeat: 0`, `spawnMode: Constant`, `delayMode: 0` — one batch, no delay.

**So a non-looping effect has a lifetime, and the gradient is applied to it exactly as it is to a
looping one.** What differs is the POPULATION, and that is where the three defects are.

## The three defects, in the order they bite

### 1. `ParticleCount` means two different things

The SDK calls it "how many particles the system may have alive at once - the main cost knob, and
what a level's capacity hint ultimately counts" (`EffectObjectCore.ParticleCount`).

- As a **burst Count** that is exactly right: N particles, N alive.
- As a **constant Rate** it is not: the population settles at `Rate × lifetime`, so a preset at
  `ParticleCount = 100` with a 2 second lifetime keeps ~200 alive.

Switching `Loop` off therefore does not merely change the shape of emission — it divides what is on
screen by the average lifetime in seconds. At the defaults that is most of the effect, which is what
reads as "it stopped working".

### 2. The activation links are switched per frame

`EffectMath` already states this about itself: `Render` was pushed as an attribute, and on an Adreno
618 that single per-frame `SetBool` was answered with a failed command submission and then ENOMEM.
`Loop` drives a spawner ACTIVATION slot, which is more invasive again — that comment names a level
authoring `Loop = false` as the next candidate for the same failure. It is unproven, and it is the
reason the fix below unlinks activation whether or not the population is retuned.

### 3. Past its own lifetime a one-shot draws nothing

`EffectTimeData.GetReplayStart` returns `LocalTime` (not `LocalTime - window`) for a non-looping
effect older than `LifetimeMax`, so the replay covers nothing and the graph is empty. That is
CORRECT — a one batch emitter really has nothing left — but while scrubbing it means an effect
parked more than `lifetime` seconds after its object's start is invisible, with no indication that
this is the reason. Leave the behaviour; it is the documentation and the editor's own feedback that
are missing.

## The fix

Three steps, independent. Do 1 and 2; 3 only if the author wants a one-shot that streams.

### Step 1 — gate the spawners by their NUMBERS, not by activation

In the spawner context of both assets:

- Unlink `Loop` from `VFXSpawnerConstantRate.Activation`, and the `LogicalNot` from
  `VFXSpawnerBurst.Activation`. Leave both activations at their constant `true`.
- Delete the now-unused `LogicalNot`.
- `VFXSpawnerConstantRate.Rate` ← `Branch(Loop, <rate expression>, 0)`.
- `VFXSpawnerBurst.Count` ← `Branch(Loop, 0, <count expression>)`.

A rate of zero spawns nothing and a burst of zero spawns nothing, so the two gates are equivalent to
the activation links — without touching a slot VFX Graph treats as structural. This alone changes
no level's appearance.

### Step 2 — make `ParticleCount` mean one thing

Two directions. **Take the second one** unless the author decides otherwise.

**(a) Make the loop obey the field's stated meaning.**
`rate expression` = `ParticleCount / max(LifetimeAverage, 1e-4)`, where
`LifetimeAverage = (LifetimeBounds.x + LifetimeBounds.y) * 0.5`; `count expression` =
`ParticleCount`. The population then really is `ParticleCount` in both modes and matches
`LevelCapacityUtils`' hint. **Cost: every looping effect in every existing level gets `1/lifetime`
as many particles as it has today** — a visible change to all authored content.

**(b) Make the burst match the loop.** `rate expression` = `ParticleCount` (unchanged);
`count expression` = `ParticleCount * LifetimeAverage`. A one-shot then puts on screen the same
number of particles the same preset would sustain while looping, which is what "run once instead of
restarting" should mean. **Cost: nothing already authored moves**, and the field's doc comment has
to be corrected — it is a RATE, and the capacity hint is `rate × lifetime`.

(b) is cheaper, breaks no content, and fixes the reported symptom. (a) is the honest one and is only
worth doing while the game still has no players; if it is chosen, do it in the same change as
correcting the capacity hint.

### Step 3 (optional) — a one-shot that streams instead of bursting

If "run once" should mean "emit for one lifetime and stop" rather than "one batch", the burst is the
wrong block entirely: keep the constant rate always on and bound the spawner context by its own
`LoopCount = 1` / `LoopDuration = LifetimeAverage`. That is a context setting rather than a per-frame
value, so it cannot be branched — it would need a second spawner context, or accepting that a level
cannot animate `Loop`. Not recommended without a concrete authoring need.

## Verifying it

1. Open a level with one effect object, `Loop` on, `ParticleCount` 100, `LifetimeBounds` 1..2, a
   colour gradient that goes from opaque to transparent. Note how many particles are on screen.
2. Turn `Loop` off. Under (b) the count on the first frame should be about what step 1 showed;
   under (a) both should read about 100.
3. Scrub to a frame more than `LifetimeBounds.y` seconds after the object's start — the effect is
   empty. That is defect 3 and is expected.
4. Watch the alpha across the batch's life: with a burst every particle is the same age, so the
   whole cloud crosses the gradient together. That is inherent to one batch, not a bug.

## What to pin so this cannot regress silently

`GamePlayer.Tests` already reads the compiled graph (`EffectGraphCompiledTests`,
`EffectGraphCapacityTests`). Worth adding there: both spawner blocks live in one context and that
context feeds the Initialize carrying `SetAttribute lifetime` — the invariant that makes "a one-shot
has a lifetime" true, and the one a future graph edit could break without any code changing.
