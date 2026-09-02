# Bots

A bot plays a level in the player's place, through the player's own controls. This file is what is
true of **every** bot; each one has a file of its own beside it.

| Bot | File | State |
|---|---|---|
| Reflex Bot v1 | [REFLEX_BOT.md](REFLEX_BOT.md) | plays |
| Warm Bot v1 | [WARM_BOT.md](WARM_BOT.md) | plays a route baked before the run |

---

## 1. The five things a player is told, and what backs each one

The game says these in two places — a hint window beside the bot picker
(`hint_menu_level-bot_*`) and a guide article for level authors (`guide_workflow_bot_*`). They are
repeated here because each is a claim the code has to keep true.

**A bot plays with your controls.** It emits an `AvatarInput` and nothing else, into the same
`AvatarController` a device drives. Backed by the substitution point in §3.

**A bot is not a guarantee that the level is cleared.** Neither bot solves a level; each answers a
question about the next fraction of it. `BotCorpusTests` is the standing measurement of how often
that is not enough, and its current numbers are in each bot's own file.

**A bot costs performance while it runs.** Whatever a bot works out, it works out on top of the
level the device is already simulating. The cost model is per bot; Reflex's is §2 of its file.

**A bot cannot cheat, by construction rather than by promise.** There is no code path from a bot to
the avatar's position, to its health, to the collision system or to the level state — the only thing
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

"Same dash" includes the DASH GATE, which is two questions rather than one: `AvatarMovement.CanDash`
asks the cooldown (0.35 s from the launch) and it asks whether a frame has been sampled while
touchable since the last dash. The second exists because the collision pass is a per-frame point
sample, so a window that is open in seconds is worth nothing if no frame lands inside it - see
`docs/issues/MOVEMENT_HISTORY.md` §10. A bot goes through the same `CanDash` a player does, so a bot
cannot dash its way out of being hittable any more than a player can; what it does get is less dash
to spend across its three reasons for spending one.

**Bots improve on levels the developers have never seen.** A level that beats a bot is the only
input that teaches it anything, which is why the player-facing text asks for one: an issue on
[bullet-hero-sdk](https://github.com/vertoker/bullet-hero-sdk) naming the bot, where it lost, and
carrying the level folder. §5 is what happens to it after that.

---

## 2. `BotKind` — who is playing

`BH.SDK.Models.Enums.Settings.BotKind` (`byte`): `None = 0`, `Reflex = 1`, `Warm = 2`.

**The version is not in the enum.** A bot's version lives in its display name ("Reflex Bot v1"),
because a member here is what the player *chose* and a version is what the implementation currently
*is* — shipping Reflex v2 must not invalidate every settings file that already says `Reflex`.

**`None = 0` is what makes every consumer additive**, and what a default reads as. Nothing in
`UserSettings` stores a `BotKind` (see below), so the zero is carried by the launch instead: a
`LevelPlayerInfo` nobody filled in, and a Game screen entered with no launch behind it, both have to
read as "the player steers".

**A RUN is where the choice lives, and it is the only place.** A run is the unit a player compares
in — a different bot for the next attempt is the same kind of decision as a different speed or a
different seed, and all three sit together on the launch screen.

| Surface | Stored in | Picked in |
|---|---|---|
| One run of a level | `LevelPlayerInfo.Bot` (not serialized) | the `bot-kind` dropdown on the menu's level screen and on the editor's Play tab |
| The editor's preview player | `EditorPlayerSettings.BotControl` (`bool`, `UserSettings`, key `bot`) | a **toggle** in Settings → Game Editor → Player |
| The menu's arena background | nothing — a constant | not picked at all; `MenuAvatarService.ActiveBot` is `Reflex` |

**The menu's arena is the third place a bot plays, and it offers no choice for the editor's own
reason.** It is a background rather than a run, its content is emitted a frame at a time, and only a
bot that needs nothing prepared fits that — so the kind is a constant in code rather than a setting,
and what the player picks is whether the arena is the background at all
(`UserSettings.Interface.MenuBackground`). It is also the one place a bot runs against **inframe**
content, which costs it its lookahead entirely: see `Docs/issues/MENU_BACKGROUND_HISTORY.md` and
`ReflexProfile.MenuArena`.

**The editor's row is a bool on purpose, and that is a statement about that screen.** A bot there is
a way of watching the level you are editing play itself, so the only one that fits is the one that
needs nothing prepared and survives a scrub — the reflex bot. A baked bot has nothing to replay while
the level is being changed under it. Offering a choice there would be offering an option with one
correct answer, so `EditorAvatarService` maps the bool to `BotKind.Reflex` and the author answers only
whether there is a bot at all.

Both launch dropdowns are a `LocalizedEnumDropdown<BotKind>`, so the choices come from
`enum_bot-kind_none` / `_reflex` / `_warm` and the value is read back **by index** — never by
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
hands — is a gizmo being dragged, is a text field focused — none of which say anything about whether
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

That is the whole contract. What is deliberately **not** on it:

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
- **The invalidation subscriptions** — `LevelInitialized`, `LevelStarted`, `LevelStopped`,
  `ForceUpdated`, plus `LevelPlayer.CapacityChanged`. Each means "the frame a bot planned for is not
  the frame that will play". `ForceUpdated` is the editor's whole surface here without
  `Services.Root` learning that the editor exists: an edit, an undo, a history-jump step and a
  reseed all route through it. They are attached at construction, so a driver built halfway through
  a session cannot miss the discontinuity that built it.
- **Laziness.** A session that never autoplays allocates nothing, which is why `RootScope` registers
  `BotService` `AsSelf()` only — an interface sweep would construct it eagerly.

**An unknown kind yields to the player rather than throwing.** A settings file is a file a player
can edit, and every failure here degrades towards the hands holding the controller, never away from
them. Null is cached along with the real drivers, so a kind nothing recognises warns once rather than
once a frame.

**`BotService.CreateDriver` is static and takes its dependencies as one `BotDependencies` value**, so
which kind becomes which driver depends on nothing but its arguments — which is what makes the
mapping checkable in `Services.Root.Tests` rather than only through a loaded level with a camera and
a volume behind it. `BotDispatchTests` pins every arm of it, including that a member added to the enum
without an arm fails here rather than reaching a player as "the bot I picked does nothing";
`BotDriverContractTests` pins that declining really does leave the player in control; and
`BotDefaultsTests` pins the three separate defaults that all have to say "no bot".

---

## 5. The corpus — how a bot is measured

`Assets/Code/Services/Game/Tests/` (`Services.Game.Tests`, the project's **only** PlayMode
assembly). One question: **does the bot get through this level without being touched once?**

- **The levels are not in git.** A case is a whole level — a song, images, a document — and a suite
  that grows by one every time a bot loses would put tens of megabytes of binary content into a
  repository that holds none. They live in `<project>/TestLevels/BotCorpus/<name>/`, git-ignored,
  overridable with `BH_BOT_CORPUS`. With no corpus the fixture yields one sentinel case and passes:
  absent is never red. `Assets/Code/Services/Game/Tests/README.md` is the operating manual.
- **It runs the real composition** — the Game scene, the root scope, `ScopeManager`, the Game scope,
  `PlayerService`, the same avatar service a player drives — because a regression from the wild
  arrives through that graph and a hand-built double would not have it.
- **Determinism is bought with `Time.captureDeltaTime` and a pinned seed**, and it is not a nicety:
  a bot's own budget shrinks when frames get long, so a suite running at whatever framerate the
  editor felt like would test a different, weaker bot on every machine.
- **Category `5_extreme`**, deliberately outside the default cheap run: a level takes as many ticks
  to play as it takes frames to hold.
- **Every bot runs every case.** `BotCorpus.Bots` is the third axis beside the level and the seed, so
  a case is a level, a seed AND a bot, and both are judged against the same bar even though only one
  of them promises to clear it. The cost is not a doubling: a warm case also BAKES first, which is two
  more passes over the whole level before a frame of it is played.
- **A failure report is written for the bot that produced it.** A warm run's reflex columns are zeros
  and say nothing, so the report adds the pair that does: **plan hits against verified hits against
  actual**. Verified below actual means the FOLLOWER drifted off a route the bake had already flown
  clean; verified at or above it means the PLAN never had a clean line and knew it. The two have
  opposite fixes and nothing else separates them.

**Two facts about running it, both learned the hard way:**

- **A corpus run cannot be interrupted.** Exiting Play mode by hand does not release the case;
  `tests.is_running` stays true and every later run answers `busy` until the 30-minute `[Timeout]`.
  The only fast release is the Test Runner window's own stop button.
- **Run it in a ParrelSync clone**, not in the editor being worked in. Both instances resolve the
  same `levels/__bot_*` staging folder, so never run the corpus in both at once.

**The noise floor is the limit on tuning, and it is measured.** A corpus run is deterministic by
construction — same build plus same seed gives the same number — so repeats are worthless and the
only axis is SEEDS. With the three currently in `BotCorpus.Seeds`, a level's hit count moves by 1–3
under changes that are provably neutral. **A count that moved is not a defect that was seen**: a
conclusion stands when the trace shows a MECHANISM, not when a number improved once. Eight to ten
seeds is the prerequisite for the next tuning pass.

---

## 6. Adding a bot

1. A member on `BotKind`, and its three localization strings (`enum_bot-kind_<name>` — a member
   without an entry fails `LocalizationTableTests`, so they ship together).
2. A driver implementing `IBotDriver`, in `Services.Root/Services/Bots/`.
3. One arm in `BotService.CreateDriver`.

**Optionally, a fourth thing: `IBotPrebake`.** A bot with work to do BEFORE the run — the warm bot's
route bake — implements it too, and `BotService.PrepareAsync` type-checks for it. It is deliberately
NOT on `IBotDriver`: putting `PrepareAsync` there would make the reflex bot implement an empty method
to say it has nothing to prepare, and would invite the next bot to do work in a hook that exists
rather than in one it needs. A kind that does not implement it costs one `is`.

The one thing above that layer which knows about it is `Services.Game`'s `GameEntryPoint`, which gives
the chosen kind its chance between the level being built and the game screen being shown — see
[WARM_BOT.md](WARM_BOT.md) §6 for why there and nowhere else.

Nothing above that changes. Both launch pickers, every avatar service and the corpus harness already
speak `BotKind`. **The editor's toggle is not a fourth place to touch** — it answers whether, not
which, and a new bot has to earn a reason to appear there before it does.

**Keep the bot's own machinery out of the simulation core.** `LevelPlayer.Simulate` has not gained a
line for either bot, and that is a requirement rather than a preference: the editor simulates while
paused, so anything folded into `Simulate` is paid for on the one screen where bots are off by
default.
