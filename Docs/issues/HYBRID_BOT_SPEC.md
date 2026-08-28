# Hybrid Bot — specification, not implementation

**Status: designed, built once, reverted whole on 2026-08-28 at the author's call.** Nothing of it is
in the tree. This file exists so it can be rebuilt in an afternoon rather than re-derived, and so the
one non-obvious thing about it — *why it is safe* — is not lost.

Read [Docs/Bots/README.md](../../Docs/Bots/README.md) first, then `REFLEX_BOT.md` and `WARM_BOT.md`.
Everything below assumes both of those bots exactly as they ship.

---

## 1. What it is, and why it was worth building

The two shipped bots fail in exactly complementary ways, and both failures are measured rather than
argued:

- **Reflex** decides every frame against half a second of future. It is as responsive as the avatar
  can be, and it is **cornerable** — a pattern that had to be entered correctly a second earlier is
  one it meets from the inside, because it never saw the second earlier.
- **Warm** works the whole level out before the run and is not cornerable at all. Its route can only
  change direction at a planning slot, which on volcano's 178-unit camera is **133 ms** — and its
  three remaining hits on that level are all of that shape: decisions the plan could not revise
  inside its own grid.

The hybrid is: **the route says where to be over the whole level, the lookahead says how to get there
without being hit this frame.** It bakes like Warm and costs frame time like Reflex, and it should be
honest about paying both.

**The corpus result that motivates it** (seed 1234, Burst OFF, at the time of writing):

| case | Warm | Reflex |
|---|---|---|
| smoke | 0 hits | 0 hits |
| weathergirl | 0 hits | 0 hits |
| volcano | **3 hits** | 3 hits |

Volcano is the only unsolved case, and it is unsolved by both — for opposite reasons. That is the
whole argument for a third bot rather than more tuning of either.

---

## 2. The design, in one paragraph

`PickReflexTargetJob` already scores each candidate cell as

```
score = min(clearance, Comfort) + hold + wander + framing
```

where `wander` and `framing` are applied **only** to cells that are already at full comfort and
inside the honest walk radius — i.e. they decide between cells that tie and can never decide between
a safe cell and a dangerous one. **The anchor is one more term in exactly that tier.** The hybrid
hands the decision a world point its bake wants; cells near it score a little higher; nothing else
changes.

That placement is the entire safety argument, and it should be stated wherever the term is written:

- a cell below comfort gets **no** anchor bonus at all, so no weight, however large, can move the bot
  off a genuinely clearer cell onto a tighter one the plan preferred;
- the lethal-cell veto is upstream of every tie-break, so a plan that wants the bot inside something
  does not get it;
- with no anchor the arithmetic is byte-for-byte the reflex bot's, so the shipped bot is unchanged.

---

## 3. What to build

### 3.1 `BotKind.Hybrid = 3` (SDK)

`Assets/Plugins/BulletHeroSDK/Models/Enums/Settings/BotKind.cs`. Additive, `byte`, and the version
stays out of the member name for the reason that file already gives.

**Two things break on adding it**, both trivial and both worth knowing in advance:

- `BotDispatchTests.CreateDriver_UnknownKind_IsNobodyRatherThanAThrow` has `[TestCase((BotKind)3)]`.
  Move it to `4`.
- `enum_bot-kind_hybrid` must exist in the string table or the enum dropdown shows a raw name.

### 3.2 `ReflexAnchor` (GamePlayer, `Bots/Reflex/Models/`)

```csharp
public readonly struct ReflexAnchor
{
    public readonly bool HasValue;
    public readonly float2 Position;   // world space
    public readonly float Weight;      // world units of clearance
    public static ReflexAnchor None => default;
}
```

One value rather than an interface, deliberately: the lookahead must not learn that there is such a
thing as a warm bake, and the anchor must not be able to say anything except *"of the places you are
already happy to stand, prefer this one"*.

### 3.3 `PickReflexTargetJob` — three fields and one term

Fields: `float2 Anchor`, `bool HasAnchor`, `float AnchorWeight`.

Before the candidate loop:

```csharp
// Wide enough that every candidate gets a distinct share even when the plan is far away.
var anchorSpan = HasAnchor
    ? math.max(dashReach, math.distance(AvatarPosition, Anchor))
    : 1f;
```

Inside the existing `if (roomy >= Comfort && straight <= WalkRadius)` branch:

```csharp
// The drift is what you do with NO plan, so a bot that has one does not drift.
if (!HasAnchor && distance > math.EPSILON)
    wander = WanderWeight * math.dot((point - AvatarPosition) / distance, WanderDirection);

if (HasAnchor)
    anchored = AnchorWeight * (1f - math.saturate(math.distance(point, Anchor) / anchorSpan));
```

then `score = min(roomy, Comfort) + hold + wander + framing + anchored;`

**Two details that were got wrong on the way and are easy to get wrong again:**

1. **Normalise by `anchorSpan`, not by a fixed radius.** A fixed fade radius says nothing at all once
   the bot has drifted further than it from the plan — which is precisely the moment the plan is
   worth listening to. Normalising by the wider of the reach and the anchor's own distance keeps a
   gradient under every candidate, always.
2. **Suppress the wander when an anchor is present.** Leaving both in has the seeded drift pulling
   against the route for the whole of every open stretch: two answers to one question, resolved by
   whichever weight happens to be larger.

### 3.4 `ReflexLookahead.TryDecide` — an overload

Keep the existing signature delegating to a new one that takes `in ReflexAnchor anchor`, and pass the
three fields through. Defaulting to `ReflexAnchor.None` is what keeps the reflex bot exactly the bot
it was measured as.

### 3.5 `ReflexBotDriver` — unseal, one virtual hook

```csharp
protected virtual ReflexAnchor GetAnchor() => ReflexAnchor.None;
```

called immediately before `TryDecide` and passed to it. `TryGetInput`, `Invalidate` and `Dispose`
become `virtual`. **Derive rather than copy**: every tuning change, measured fix and future
sharpening of that decision then reaches the hybrid on the day it lands, and a second copy of that
tick loop is how a derived bot ends up quietly worse than the one it came from.

### 3.6 `HybridBotDriver : ReflexBotDriver, IBotPrebake` (Services.Root)

It owns a `WarmBotDriver` outright and **never asks it for input** — what it takes is the bake and
the route, not the way that bot would fly them. The bake is already sliced against a loading screen,
keyed, logged, cancellable and staleness-checked there; reimplementing any of that is waste.

```csharp
public UniTask PrepareAsync(IBotPrebakeHost host, CancellationToken token)
    => _plan.PrepareAsync(host, token);

protected override ReflexAnchor GetAnchor()
{
    var weight = _warmSettings != null ? _warmSettings.AnchorWeight : 0f;
    if (weight <= 0f) return ReflexAnchor.None;

    return _plan.TryGetRoutePosition(_playData.frameLevel, out var position)
        ? new ReflexAnchor(position, weight)
        : ReflexAnchor.None;
}
```

`Invalidate`/`Dispose` forward to both halves.

**`WarmBotDriver` needs one extraction for this**: the route read and its key check, currently inline
in `TryGetInput`, become

```csharp
public bool TryGetRoutePosition(int frame, out float2 position)
```

used by both. A second reader that skipped the key check would be the one place a route baked for
another run could still reach an avatar, and a stale route is exactly as dangerous whichever bot
holds it.

**A cancelled bake degrades it to Reflex rather than to nothing.** `GetAnchor` answers `None`, the
pick scores exactly as the plain reflex bot's does, and the player who pressed Cancel gets a bot
instead of their own controls back — a strictly better answer than either parent gives.

### 3.7 The tunable

`WarmBotSettings._anchorWeight`, `[Range(0f, 2f)]`, **default 0.4**, exposed as `float AnchorWeight`.
On `WarmBotSettings` rather than `ReflexBotSettings` because it is a property of the **plan**, not of
the lookahead — the reflex bot reads nothing of it.

**The ratio is the argument, not the number.** It applies only to cells already at full comfort —
about **1.8 world units** on the shipped avatar (`ComfortRadii` 9 × radius 0.2) — so at 0.4 it is a
fifth of a tie it is allowed to break, and five times the wander (0.05) and camera bias (0.08) it is
allowed to outvote. Zero turns the hybrid into the reflex bot exactly.

It is read on the main thread and never reaches a bake job, so it must **not** go into
`WarmRuntimeSettings` — putting it in the blittable set would only imply that it did.

### 3.8 Wiring

- `BotService.CreateDriver` — one arm; `BotDependencies` already carries every dependency it needs.
- `BotService.Hybrid` — typed accessor beside `Reflex` and `Warm`.
- `BotWarningLabel` — `BotKind.Hybrid => "root_bot_hybrid-warning"`. It bakes, so it costs the player
  the same wait and has to say so in the same place; a separate key rather than sharing Warm's,
  because what the wait buys is a different promise.
- Localization: `enum_bot-kind_hybrid` and `root_bot_hybrid-warning`, both locales. **Append rows
  with a BLANK Id** and let the import mint one — an id copied from a neighbouring row by hand
  collides silently and the entry is simply not created (this happened; the collision was with
  `hint_menu_level-bot_header`).

---

## 4. Tests that were written and are worth writing again

In `ReflexSteeringTests` (thread `anchor`/`hasAnchor`/`anchorWeight` through its `Decide` helper):

1. **Between equally comfortable cells, it follows the anchor** — the whole of what the hybrid adds.
   Same grid, two anchors on opposite sides, two different answers.
2. **With no anchor it is the reflex bot exactly** — the same grid resolves to standing still.
3. **The anchor cannot outbid real clearance** — anchor on an uncomfortable cell at weight 100 still
   loses to a comfortable one.
4. **An anchor on a lethal cell is refused** — the veto is upstream of every tie-break.

Cases 3 and 4 are the safety argument stated as an experiment rather than as a promise. They are the
ones to write first.

---

## 5. What was never measured

**The hybrid was reverted before a single corpus run.** It compiled, the EditMode suite was green
apart from the one `BotDispatchTests` case above, and then it was pulled. So there is **no evidence
whatever** that it beats either parent on volcano — the entire case for it is the argument in §1, and
the first thing any rebuild should do is run `volcano@1234/Hybrid` and compare against Warm's 3.

Two things to watch for when that run happens:

- **The anchor may be too weak at 0.4 to actually hold the route** across a long open stretch, since
  it only ever applies above comfort and in an open field every cell is above comfort. If the bot
  wanders off the plan, that is the number to move first.
- **The bake cost is Warm's, in full** — 50 s on volcano with Burst off — *plus* Reflex's per-frame
  ring. The hybrid is the most expensive bot in the project by construction, and whether that is
  worth one level's three hits is a judgement no benchmark makes.

---

## 6. What the revert touched

For reference if any trace is ever found: the whole of it was `BotKind`, `ReflexAnchor` (new file),
`PickReflexTargetJob`, `ReflexLookahead`, `ReflexBotDriver`, `HybridBotDriver` (new file),
`WarmBotDriver`'s route extraction, `WarmBotSettings._anchorWeight` + its asset line, `BotService`,
`BotWarningLabel`, `BotDispatchTests`, `ReflexSteeringTests`, and two localization rows in
`Strings.csv` and the string table. Every one of those is back to its pre-hybrid state; the five
files that contained *nothing but* hybrid changes diff clean against HEAD.
