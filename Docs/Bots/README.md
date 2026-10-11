# Bots

A bot plays a level in the player's place, through the player's own controls. This file is what is
true of **every** bot; each one has a file of its own beside it.

What a player and a level author are told about bots is public - `DocsPublic/en/docs/1_game/9_bots.md`
and `DocsPublic/en/docs/2_editor/5_workflow/5_bot-playtest.md`. This file is how the code keeps it true.

| Bot | File | State |
|---|---|---|
| Reflex Bot v1 | [REFLEX_BOT.md](REFLEX_BOT.md) | plays |
| Warm Bot v1 | [WARM_BOT.md](WARM_BOT.md) | plays a route baked before the run |

---

## 1. The five things a player is told, and what backs each one

The game says these in two places - a hint window beside the bot picker
(`hint_menu_level-bot_*`) and the public docs page for level authors
(`DocsPublic/<lang>/docs/2_editor/5_workflow/5_bot-playtest.md`). They are
repeated here because each is a claim the code has to keep true.

**A bot plays with your controls.** It emits an `AvatarInput` and nothing else, into the same
`AvatarController` a device drives. Backed by the substitution point in §3.

**A bot is not a guarantee that the level is cleared.** Neither bot solves a level; each answers a
question about the next fraction of it. `BotCorpusTests` is the standing measurement of how often
that is not enough, and its current numbers are in each bot's own file.

**A bot costs performance while it runs.** Whatever a bot works out, it works out on top of the
level the device is already simulating. The cost model is per bot; Reflex's is §2 of its file.

**A bot cannot cheat, by construction rather than by promise.** There is no code path from a bot to
the avatar's position, to its health, to the collision system or to the level state - the only thing
it may produce is one `AvatarInput` per frame, and `AvatarInput` is the same struct a keyboard
produces. Same speed, same dash, same hitbox, same damage. **Anything that would let a bot act
outside that struct is a bug in this design, not a feature to add.**

Those four numbers are frozen rather than configured. They are `public const` in the SDK's
`AvatarRules` and the avatar is stepped by `AvatarMovement`, which both the game and the warm bot's
route verifier hold a copy of - so "same speed" is a fact about the call graph, not about what an
inspector currently holds. They used to be serialized fields with an asset overriding them, and the
two had drifted far enough that `knockoutSpeed` read 50 in one and 2 in the other; a corpus run that
moved because someone dragged a slider is indistinguishable from one that moved because a bot got
worse. Changing any of them re-baselines the corpus.

"Same dash" includes the DASH GATE, which is three questions rather than one: `AvatarMovement.CanDash`
asks the cooldown (`AvatarRules.DashCooldown`, from the launch) and it asks whether a frame has been sampled while
touchable since the last dash, and `AvatarController` adds the arrival ramp on top
(`AvatarRules.SpawnTime`, which every run and every respawn opens inside). The second exists because
the collision pass is a per-frame point sample, so a window that is open in seconds is worth nothing
if no frame lands inside it - see `Docs/Issues/MOVEMENT_HISTORY.md` §10. A bot goes through the same
`CanDash` a player does, so a bot cannot dash its way out of being hittable any more than a player
can; what it does get is less dash to spend across its three reasons for spending one.

**A bot READS that gate before spending a press, so it has to ask everything `Dash` asks.**
`AvatarController.CanDash` left the ramp out while `Dash` refused on it silently, and the warm bot -
which marks a route slot's dash spent the moment it believes it was taken - threw away the first dash
of every run and of every respawn. `MOVEMENT_HISTORY.md` §17 is the record.

**Bots improve on levels the developers have never seen.** A level that beats a bot is the only
input that teaches it anything, which is why the player-facing text asks for one: an issue on
[bullet-hero/releases](https://github.com/bullet-hero/releases/issues) naming the bot, where it lost, and
carrying the level folder. §5 is what happens to it after that.

---

## 2. `BotKind` - who is playing

`BH.SDK.Models.Enums.Settings.BotKind` (`byte`): `None = 0`, `Reflex = 1`, `Warm = 2`.

**The version is not in the enum.** A bot's version lives in its display name ("Reflex Bot v1"),
because a member here is what the player *chose* and a version is what the implementation currently
*is* - shipping Reflex v2 must not invalidate every settings file that already says `Reflex`.

**`None = 0` is what makes every consumer additive**, and what a default reads as. Nothing in
`UserSettings` stores a `BotKind` (see below), so the zero is carried by the launch instead: a
`LevelPlayerInfo` nobody filled in, and a Game screen entered with no launch behind it, both have to
read as "the player steers".

**A RUN is where the choice lives, and it is the only place.** A run is the unit a player compares
in - a different bot for the next attempt is the same kind of decision as a different speed or a
different seed, and all three sit together on the launch screen.

| Surface | Stored in | Picked in |
|---|---|---|
| One run of a level | `LevelPlayerInfo.Bot` (not serialized) | the `bot-kind` dropdown on the menu's level screen and on the editor's Play tab |
| The editor's preview player | `EditorPlayerSettings.BotControl` (`bool`, `UserSettings`, key `bot`) | a **toggle** in Settings → Game Editor → Preview Player |
| The menu's arena background | nothing - a constant | not picked at all; `MenuAvatarService.ActiveBot` is `Reflex` |

**The menu's arena is the third place a bot plays, and it offers no choice for the editor's own
reason.** It is a background rather than a run, its content is emitted a frame at a time, and only a
bot that needs nothing prepared fits that - so the kind is a constant in code rather than a setting,
and what the player picks is whether the arena is the background at all
(`UserSettings.Interface.MenuBackground`). It is also the one place a bot runs against **inframe**
content, which costs it its lookahead entirely: see `Docs/Issues/MENU_BACKGROUND_HISTORY.md` and
`ReflexProfile.MenuArena`.

**The editor's row is a bool on purpose, and that is a statement about that screen.** A bot there is
a way of watching the level you are editing play itself, so the only one that fits is the one that
needs nothing prepared and survives a scrub - the reflex bot. A baked bot has nothing to replay while
the level is being changed under it. Offering a choice there would be offering an option with one
correct answer, so `EditorAvatarService` maps the bool to `BotKind.Reflex` and the author answers only
whether there is a bot at all.

Both launch dropdowns are a `LocalizedEnumDropdown<BotKind>`, so the choices come from
`enum_bot-kind_none` / `_reflex` / `_warm` and the value is read back **by index** - never by
parsing the visible string, which stops being an enum name the moment the language changes.

---

## 3. The substitution point, and the two gates

`Services.Root`'s `BaseAvatarService.GetInput(AvatarController)` is the **only** place an input
source is swapped:

```csharp
if (AllowSimulation && Bot.TryGetInput(ActiveBot, controller, out var botInput))
    return botInput;
```

**Two gates, not one.** `AllowInput` is narrowed by subclasses with questions about the HUMAN's
hands - is a gizmo being dragged, is a text field focused - none of which say anything about whether
the level should go on being played. A bot answers to `AllowSimulation`.

**`false` is a legal answer.** A bot that declines is not an error; the player keeps their own
device for that frame and nothing else is told. That is what lets a kind exist before its
implementation does, and it is why the return is a `bool` rather than an `AvatarInput`.

**Rejected: a fifth `IControlDriver`.** It would need a new `ControlDevice` member in the SDK enum
plus six UI surfaces for something no player configures; `ControlDeviceResolver` picks the most
recently USED device, and a bot must override unconditionally rather than win a recency race;
`ControlSample` is a shape built for devices and would re-resolve a bot's direction through cursor
modes it must not be subject to; and it puts the feature below `Services.Root`, where `PlayData` is
unreachable.

---

## 4. `IBotDriver` and `BotService`

`Services.Root/Services/Bots/`:

```csharp
public interface IBotDriver : IDisposable
{
    void Invalidate();
    bool TryGetInput(AvatarController controller, out AvatarInput input);
}
```

That is the whole contract (`Invalidate` + `bool TryGetInput`). `ReflexBotDriver` is Reflex Bot v1's
host half; `WarmBotDriver` is a kind that declines. What is deliberately **not** on it:

- **No "am I on".** The screen decides and `BotService` is handed the answer.
- **No diagnostics surface.** The editor's overlays draw a clearance field, which is Reflex's own
  vocabulary; hoisting it here would make every future bot pretend to have a grid. A host that wants
  Reflex's numbers asks `BotService.Reflex` by name.
- **No per-frame caching.** `BotService` owns it, so a driver is ticked exactly once per frame and
  may keep state that assumes it.

**`BotService` is the dispatcher and the only thing that knows there is more than one bot.** It
holds one driver per kind, built the first frame that kind is asked for and kept afterwards, and it
owns three things on their behalf:

- **The per-frame cache**, keyed on `(Time.frameCount, kind)`. This is a root singleton and on an
  Editor → Game round trip both avatar services can legitimately ask within one frame.
- **The invalidation subscriptions** - `LevelInitialized`, `LevelStarted`, `LevelStopped`,
  `ForceUpdated`, plus `LevelPlayer.CapacityChanged`. Each means "the frame a bot planned for is not
  the frame that will play". `ForceUpdated` is the editor's whole surface here without
  `Services.Root` learning that the editor exists: an edit, an undo, a history-jump step and a
  reseed all route through it. They are attached at construction, so a driver built halfway through
  a session cannot miss the discontinuity that built it.
- **Laziness.** A session that never autoplays allocates nothing, which is why `RootScope` registers
  `BotService` `AsSelf()` only - an interface sweep would construct it eagerly.

**An unknown kind yields to the player rather than throwing.** A settings file is a file a player
can edit, and every failure here degrades towards the hands holding the controller, never away from
them. Null is cached along with the real drivers, so a kind nothing recognises warns once rather than
once a frame.

**`BotService.CreateDriver` is static and takes its dependencies as one `BotDependencies` value**, so
which kind becomes which driver depends on nothing but its arguments - which is what makes the
mapping checkable in `Services.Root.Tests` rather than only through a loaded level with a camera and
a volume behind it. `BotDispatchTests` pins every arm of it, including that a member added to the enum
without an arm fails here rather than reaching a player as "the bot I picked does nothing";
`BotDriverContractTests` pins that declining really does leave the player in control; and
`BotDefaultsTests` pins the three separate defaults that all have to say "no bot".

### `IBotPrebake` and the loading screen

A bot with work to do before the run implements `IBotPrebake` **beside** `IBotDriver`, not as a
second half of it, and `BotService.PrepareAsync` type-checks for it. Only the warm bot does.
`Services.Game`'s `GameEntryPoint` is the one place it is called - between the level being built and
the game screen being shown - which is what makes "the warm bot bakes in normal play only" a fact
about the call graph rather than a flag: `PlayerService` is shared with the editor and must not pay
for it. Playback is paused across the bake and the level restarted after it, since both load paths
end in `Restart` and `PlayerService` ticks whether or not a screen is drawn.

**The loading screen learned a percentage and a Cancel for that stage alone.** `LoadingStage.Baking`
is the first stage with an honest fraction behind it (slots swept out of slots to sweep), so
`ILoadingProgress.ReportProgress` lets a stage OFFER a number and every other stage declines by
never calling - an ordinary load looks exactly as it did. Cancel rides on the session
(`LoadingScreenService.Begin(stage, Action)`), so the button cannot outlive what it cancels, and it
abandons the BAKE rather than the load: the player then steers.

---

## 5. The corpus - how a bot is measured

`Assets/Code/Services/Game/Tests/` (`Services.Game.Tests`, the project's **only** PlayMode
assembly). One question: **does the bot get through this level without being touched once?**

- **The levels are not in git.** A case is a whole level - a song, images, a document - and a suite
  that grows by one every time a bot loses would put tens of megabytes of binary content into a
  repository that holds none. They live in `<project>/TestLevels/BotCorpus/<name>/`, git-ignored,
  overridable with `BH_BOT_CORPUS`. With no corpus the fixture yields one sentinel case and passes:
  absent is never red. `Assets/Code/Services/Game/Tests/README.md` is the operating manual.
- **It runs the real composition** - the Game scene, the root scope, `ScopeManager`, the Game scope,
  `PlayerService`, the same avatar service a player drives - because a regression from the wild
  arrives through that graph and a hand-built double would not have it.
- **Determinism is bought with `Time.captureDeltaTime` and a pinned seed**, and it is not a nicety:
  a bot's own budget shrinks when frames get long, so a suite running at whatever framerate the
  editor felt like would test a different, weaker bot on every machine.
- **Category `5_extreme`**, deliberately outside the default cheap run: a level takes as many ticks
  to play as it takes frames to hold.
- **Every bot runs every case, and there are THREE of them against two kinds.** `BotCorpus.Bots` is
  the third axis beside the level and the seed, so a case is a level, a seed AND a bot, and all of
  them are judged against the same bar even though only one promises to clear it. The third entry is
  **`ReflexNoPredict`** - the ordinary reflex bot under `LaunchSource.MenuBackground`, i.e. the
  `MenuArena` profile: `RingSlots` forced to 1, the live frame and no future at all. It is not a
  third `BotKind` and must not become one; what varies is the PROFILE, and a profile is read off the
  launch. It earns a case because it is what the menu's background plays on every session by default
  and nothing measured it, and because the pair with `Reflex` is the only honest answer to "how much
  of this bot's play is the lookahead". The cost is not a doubling: a warm case also BAKES first,
  which is two more passes over the whole level before a frame of it is played.
- **A failure report is written for the bot that produced it.** A warm run's reflex columns are zeros
  and say nothing, so the report adds the pair that does: **plan hits against verified hits against
  actual**. Verified below actual means the FOLLOWER drifted off a route the bake had already flown
  clean; verified at or above it means the PLAN never had a clean line and knew it. The two have
  opposite fixes and nothing else separates them.

- **The harness asserts which PROFILE a reflex case actually played under**, because for a while
  the answer was "whichever screen asked for a bot first". `BotService` keeps one driver per kind for
  the session and `ReflexBotDriver` resolved its profile once, on the tick it built its ring - so
  with the menu's arena background on by default, the ordinary path (menu, then a level) handed every
  RUN the arena's tunables: a 24x14 grid with one ring slot, a bot with no lookahead, measured on a
  bar that assumes one. Nothing reported it, because a one-slot ring fills on the tick it is asked
  for and the horizon therefore read WARM on 100% of ticks. The driver re-resolves every tick now and
  rebuilds only when the answer moved; `Services.Root.Tests`' `ReflexProfileResolutionTests` pins the
  mapping, and the corpus pins the end-to-end fact.

**Two facts about running it, both learned the hard way:**

- **A corpus run cannot be interrupted.** Exiting Play mode by hand does not release the case;
  `tests.is_running` stays true and every later run answers `busy` until the 30-minute `[Timeout]`.
  The only fast release is the Test Runner window's own stop button.
- **Run it in a ParrelSync clone**, not in the editor being worked in. Both instances resolve the
  same `levels/__bot_*` staging folder, so never run the corpus in both at once.

**Harness facts (`BotCorpusTests`, `CorpusLoadTimeTests`, `BotRunTrace`, `MemoryProbe`).**

- **More lives than the level can spend.** The pass criterion is unchanged (one hit fails the case), but a
  run that STOPS at the first hit reports one number, the frame it died on, which is a chaotic function
  of the run's first few ticks: three builds cleared 12.0%, 48.0% and 56.9% of volcano while differing by
  changes that were neutral by construction, all diverged by tick 60. Playing on and counting every hit
  averages over the level ("eleven hits" against "three" survives the chaos). The damage timeout is
  restated in the test on purpose: a corpus run only compares with runs made under the same rule, so a
  retuned `AvatarRules.DamageTimeout` must fail the test and force a re-baseline.
- **`UnityEngine.Random` is pinned too.** `LevelPlayerInfo.Seed` pins what the engine draws, but the
  avatar still uses `UnityEngine.Random` on the simulation path (the blink timer, a knockback bearing on
  a degenerate collision). Unpinned, two behaviourally identical builds cleared 54% and 13% of
  weathergirl. `Time.captureDeltaTime` is set BEFORE the level loads: playback starts the instant
  `InitLevel` returns, so any frame before it advances the level by a real delta (45.5% against 38.8% on
  identical code, from parse time alone).
- **Waits are bounded in real seconds, never frames**: with `captureDeltaTime` a frame costs whatever the
  machine takes (volcano burned 1200 frames in six seconds and was declared hung while still reading its
  file). The harness `[Timeout]` must outlast the waits: Unity's default 180 000 ms equals
  `SetupSeconds`, so the first stalled wait is killed by the harness and the result names no wait.
- **The scope exists before its container.** `RootScope.Awake` builds the `PanelRenderer` from `Root.uxml`
  and WAITS for its tree before `Build()`, so for a frame or two after a scene load `LifetimeScope.Find`
  returns a scope whose `Container` is null and `Resolve` throws a `NullReferenceException` from inside
  VContainer. Wait on `root.Container`, not on `RootEnabled` (set by `RootEntryPoint`, itself resolved
  out of the container).
- **Wait for WHICH level, not whether any.** The menu runs its own level for the arena, so
  `IsInitialized && IsStarted` is already true on the menu's level and the wait returns instantly on it;
  and on the way out, `!IsInitialized` is false again within a frame or two because `Load("Menu")`
  initializes the arena's. Compare the `GameData.Level` INSTANCE against the outgoing one. A null Level is
  also legal (the arena is a setting).
- **Teardown unloads the screen on every path**, in a field-held `ScopeManager` rather than at the end of
  the test body (`Assert.Fail` skips the body): a screen live at scene destruction disposes in the wrong
  order (`LifetimeScope.OnDestroy` -> root -> `ScopeManager` -> screen, after the panel's resources are
  released) and the exception lands in the NEXT case.
- **`Application.runInBackground` is on for the run** (restored in TearDown). The simulation does not care
  (the clock is `captureDeltaTime`) but the per-tick MAXIMUM of every cost does: measured throttled, a
  job's maximum tripled under a change that can only skip work while its mean stayed put. See
  `REFLEX_BOT.md`.
- **A failure report is built for diagnosis.** The last `BotRunTrace.Tail` ticks before the FIRST hit print
  as a strip, because every failure was a decision a beat earlier (a cold horizon, a target across a band
  that had not closed, a dash spent on reach owed to time). The trace is a RING of blittable structs,
  filled every tick and never grown; the aggregates print whether or not the case passes, since a green
  case where the bot was never warm tested nothing. Three verdicts: `Clearance` is the CHOSEN cell's, not
  the avatar's, and `SecondsToImpact` is the avatar's OWN cell, where zero means the bot knew and its
  escape was too slow. The longest lethal run separates "steering badly" (a hit every few seconds) from
  STUCK (hundreds of consecutive ticks inside something: every reachable cell ties and the escape is a
  blind drift). Position and distance come from whichever bot plays; stride and builds are captured in the
  loop because `BotService` invalidates the ring by report time (it prints "stride 0, builds 0", the
  FROZEN signature, on an ordinary run). Numbers are formatted under the invariant culture, scoped to the
  formatters (a Russian editor writes decimal commas and spells infinity as a word).
- **Compare builds on work counters, not milliseconds**, and not on independent maxima: the busiest tick
  and the slowest tick are different ticks, and one warm-up spike (a managed job pays its first execution)
  owns the maximum, so `WarmMax` excludes the first second. The fingerprint is positions at fixed ticks
  (60 ... 2400), printed always: identical prefixes with a different ending mean a late divergence.
- **`MemoryProbe` reads four counters**, each a different question, because the editor's single "Memory
  consumption went from X GB to Y GB" line is emitted whenever the asset pipeline likes (a corpus session
  sat at 26 GB against a 4 GB baseline on it). NATIVE is what Unity's allocators handed out (meshes,
  textures, entity chunks, every NativeArray; only a Dispose returns it). RESERVED is what they took from
  the OS, the number an out-of-memory is about, and it never comes back within a session. MANAGED is the
  mono heap in use; HEAP is what mono reserved (managed rising while heap does not is churn; heap rising
  is the session's floor moving up for good, since Boehm is non-moving). `CorpusLoadTimeTests` samples on
  every frame of every wait and reports start / peak / end, collecting only before the last reading
  (collecting in the loop would change the timing). It is the load-time iteration loop
  `Docs/Issues/LOADING_VOLCANO_HANDOFF.md` needed.

**The noise floor is the limit on tuning.** At the THREE seeds every number in this folder older than
2026-09-17 was measured on, a level's hit count moves by 1-3 under changes that are provably neutral,
and the total over five levels by up to about 7. **A count that moved is not a defect that was
seen**: a conclusion stands when the trace shows a MECHANISM, not when a number improved once.
**The eight-to-ten figure treated the seed as the corpus' one source of variation, and it is not.**
A seed feeds the LEVEL's own randomness (`RandomMinMax` and friends, hashed per keyframe) and the
bot's wander phase - and the corpus levels author almost no random values, so what a seed moves here
is very nearly the drift alone. More phases of one input is a shallower question than more LEVELS
and it is the expensive one, since every seed multiplies the whole run. `BotCorpus.Seeds` therefore
carries **two**, which still answers the only thing one seed cannot - whether a level was cleared at
one drift phase by luck - and still does not buy a hit count precise enough to tune on. Add seeds
back for a specific question rather than as a standing tax.

**AN AVATAR CONSTANT MOVING RE-BASELINES EVERYTHING HERE, and four of them moved on 2026-09-17.**
`AvatarRules.CollisionScale` 0.4 -> 0.3 (the hitbox loses 44% of its AREA), `DashInvulnerabilityTime`
0.2 -> 0.3 (now exactly `DashCooldown`), `KnockoutSpeed` 30 -> 50, and `MinDashFraction` arrived. §1
says changing any of them re-baselines the corpus and this is what that looks like: at seed 1234 the
same build went Reflex 30 -> 18, ReflexNoPredict 110 -> 76 and Warm 13+ -> 8, consistently across all
three seeds, i.e. far outside the floor above. **None of that is the bots getting better.** It is the
avatar getting harder to touch, and it means a tuning number carried over from before that date is
answering a question about a different game.

### A repeat IS reproducible - measured, at last - but four races are still in the code

**The experiment this section used to ask for has been run.** `quaternions@1234/Reflex`, twice in a
row on one build: the trace fingerprint matched on all six checkpoints to the last digit
(`@2400(-33,250,-0,113)`), distance travelled matched to 1239.5 world units, the dash split matched
per reason (14 = 3 reach / 4 escape / 7 time), and so did the hit count, the minimum clearance and
the longest lethal run. Over 13 365 ticks that cannot be luck: **on this case the races below do not
fire.**

So the old claim - "deterministic by construction, so repeats are worthless" - lands in the right
place for the wrong reason, and the four races are real defects rather than measurement hazards.
They are listed because each is still worth fixing and because a case with more simultaneous
overlaps may well trip the first of them.

**What this does NOT license.** A repeat being identical says nothing about how far a run moves
under a CHANGE. The run is chaotic: two builds that differ in one comparison diverge within
seconds, so a difference of 1-3 hits on one level between two DIFFERENT configurations is still
uninterpretable, and the seed-to-seed spread is unchanged. What was bought is that a repeat is not
a source of noise - the difference between two configurations is the configurations.

- **The avatar's clock is a free-running accumulator that is never rebased on a level.**
  `PlayerService.ProcessTime` does `timeInframe += deltaTime` and nothing resets it, so its value
  when a level starts carries however many frames the menu and the LOAD took - and a 16 MB level
  does not take the same number of frames on two runs. Every window in `AvatarRules` is an exact
  multiple of 1/60 (dash 9 frames, i-frames 18, cooldown 18, damage timeout 60) and `1/60f` is not
  representable, so `elapsed < DashTime` after the ninth frame is decided by accumulated rounding -
  whose size is the ULP of the absolute clock. A dash lasts 9 or 10 frames depending on how long the
  level took to load. This is the same defect already found and fixed for a DIFFERENT consumer:
  `ReflexLookahead` reads the wander's phase off the level's own frame clock for exactly this reason
  (REFLEX_BOT.md section 2).
- **`CollisionCircleShapeJob` reports whichever collider a worker reached first.**
  `if (Interlocked.Increment(ref HitCounter) == 1)` inside an `IJobParallelFor`: when the avatar
  overlaps two or more colliders on one frame, both the `ObjectId` and the `CollisionPoint` are the
  thread scheduler's answer - and the collision point is what aims the knockback, so the trajectory
  after a hit differs between runs of one build.
- **The rasterizer's `SkipSettledCells` read is deliberately racy** and its comparison is not
  bit-exact (`EncodeClearance` is a float32 round trip; REFLEX_BOT.md section 5). Whether a cell is skipped depends on whether another worker
  had already lowered it.
- **The warm bake spends a WALL-CLOCK budget.** `RepairWindowMs` (2000) bounds a repair window in
  real milliseconds, so how many hypotheses a window gets is a function of machine speed and load.
  **A warm route is therefore not a function of (build, seed)**, and comparisons of warm
  configurations are not measurements until that is a work counter instead.

**Read these two statistics carefully.** `LongestNegativeRun` is largely a property of the LEVEL -
the length of the section in which every reachable cell is lethal - so two configurations agreeing
on it is weak evidence that they made the same decisions. And `FormatSummary` prints the rasterizer
counters as "DETERMINISTIC, compare builds on these"; `RasterCells`, `RasterSolves` and
`RasterRetries` are all counted downstream of the racy skip, so that line overstates them.

**The fingerprint covers the first 2400 ticks of a 13 000-tick level**, i.e. under a fifth of it, so
"the fingerprints matched" is weaker evidence than it looks. A rolling hash of the avatar's position
over the whole run would be a few lines in `BotRunTrace` and would localise a divergence to sixty
ticks anywhere in the level rather than only near its start.

---

## 6. Adding a bot

1. A member on `BotKind`, and its three localization strings (`enum_bot-kind_<name>` - a member
   without an entry fails `LocalizationTableTests`, so they ship together).
2. A driver implementing `IBotDriver`, in `Services.Root/Services/Bots/`.
3. One arm in `BotService.CreateDriver`.

**Optionally, a fourth thing: `IBotPrebake`.** A bot with work to do BEFORE the run - the warm bot's
route bake - implements it too, and `BotService.PrepareAsync` type-checks for it. It is deliberately
NOT on `IBotDriver`: putting `PrepareAsync` there would make the reflex bot implement an empty method
to say it has nothing to prepare, and would invite the next bot to do work in a hook that exists
rather than in one it needs. A kind that does not implement it costs one `is`.

The one thing above that layer which knows about it is `Services.Game`'s `GameEntryPoint`, which gives
the chosen kind its chance between the level being built and the game screen being shown - see
[WARM_BOT.md](WARM_BOT.md) §6 for why there and nowhere else.

Nothing above that changes. Both launch pickers, every avatar service and the corpus harness already
speak `BotKind`. **The editor's toggle is not a fourth place to touch** - it answers whether, not
which, and a new bot has to earn a reason to appear there before it does.

**Keep the bot's own machinery out of the simulation core.** `LevelPlayer.Simulate` has not gained a
line for either bot, and that is a requirement rather than a preference: the editor simulates while
paused, so anything folded into `Simulate` is paid for on the one screen where bots are off by
default.
