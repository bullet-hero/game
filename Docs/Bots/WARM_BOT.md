# Warm Bot v1

Plays a route worked out **before** the run rather than reacting to what it sees.

**v1 does not play.** The kind exists, it is stored, it survives a settings round trip, it appears in
both launch pickers — and `WarmBotDriver.TryGetInput` returns `false`, so the player keeps their own
controls. Read [README.md](README.md) §3 for why declining is an ordinary answer rather than an error
state.

---

## 1. Why it is a different bot rather than a setting on the reflex one

The two invert each other on both axes, which is exactly why one cannot be a mode of the other.

| | Reflex Bot | Warm Bot |
|---|---|---|
| What it knows | the next 1.5 seconds, recomputed every frame | the whole level, worked out once |
| When it pays | every frame, for as long as it runs | once, before the run |
| What it can do | avoid what it can see coming | commit to a plan no lookahead would have found |
| What breaks it | a pattern that had to be entered correctly a second early | the level changing under it |

Neither replaces the other. A baked route is only as good as the level being deterministic and
unchanged, which is precisely what an editor scrubbing through an edit is not — so the reflex bot
stays the one that works everywhere, and this one is the one that can be good.

**The seed is what makes a bake possible at all.** Randomness in this engine is *addressed, not
drawn*: a random value resolves to `Hash(seed, keyframe frame, effective layer, span start frame,
track, channel)`, with no generator state, so the same level plays the same on any device in any job
order. A route baked against a seed therefore replays exactly — and a route baked against a
different seed is a different route, which is a constraint this bot has to carry rather than a
detail it can ignore.

---

## 2. What v1 is

`Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs`. `Invalidate` does nothing,
`TryGetInput` returns `false`, `Dispose` does nothing.

What that already buys, and why it is worth shipping before the bot works:

- **The choice is real everywhere.** `BotKind.Warm` is carried by a launch, survives every copy the
  launch info makes, and is offered by both launch pickers. It is deliberately NOT
  offered by the editor's preview-player toggle: see [README.md](README.md) §2 for why that screen
  has one correct answer, and §1 above for why this bot is the wrong one for it.
- **Nothing special-cases it.** No screen, no avatar service and no setting knows that one of the
  kinds is unimplemented; the `bool` on `IBotDriver` carries it.
- **Selecting it is harmless.** The player steers, keyboard and gamepad alike, exactly as with
  `No Bot`, and nothing is logged as an error.

---

## 3. What has to exist before it plays

Not designed yet — this is the list of questions v1.1 has to answer, in the order they block each
other.

1. **What a route IS.** A sequence of inputs is the honest form (it is what the contract emits and
   it replays exactly), but it is also the form that cannot be repaired locally: change one frame
   and everything after it drifts. A sequence of waypoints in level time survives editing and needs
   a follower to turn it back into input.
2. **What bakes it.** The reflex bot's machinery already answers "where is there room at frame N"
   without needing to run at frame rate, so the search can be offline over the whole level rather
   than a horizon. What it costs, and whether it fits inside a level load, is the first thing to
   measure.
3. **Where a bake is stored, and what invalidates it.** A route is a function of the level, the
   seed, and the avatar's own tuning — so all three have to be in whatever key decides that a stored
   route is still the right one. A stale route is worse than no route: it plays confidently into a
   hazard.
4. **What it does when the bake does not apply** — no route, a route for a different seed, a level
   edited since. `false` is already the correct answer and costs nothing to give.
5. **Whether it may fall back to the reflex bot.** Tempting and not free: two drivers ticking would
   pay both costs, and a handover mid-level has to not read as the avatar changing its mind. Decide
   it deliberately rather than by adding a call.

---

## 4. What it already fits

Nothing in the shared layer needs to change for any of the above:

- `IBotDriver.Invalidate` is where a bake is dropped when the level moves under it.
- `BotService` already builds this driver lazily, caches it per frame, and forwards every
  discontinuity — a load, a start, a stop, an editor edit, a reseed.
- The corpus (`BotCorpusTests`) is the measurement, and it is not reflex-specific: a case is a level
  and a seed, and the pass criterion is one hit.
- The three localization strings exist, so the pickers need nothing when the bot starts playing.

What it does **not** fit: `ReflexDebugOverlayService`, which draws a clearance field. That is the
reflex bot's own vocabulary and is asked for by name — see [README.md](README.md) §4. A warm bot
wanting an overlay gets its own.
