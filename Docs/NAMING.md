# Naming the level format

How a JSON key is named in this project. One rule decides almost everything, and the rest is how to
apply it. `Docs/Issues/NAMING_HISTORY.md` is the record of the audit that produced this; this file is
the standing policy.

## The one rule: how many of them are there?

**A key's length is a function of how many times a real level contains it, and of nothing else** —
not of how important the field is, not of how hard it was to implement, not of taste.

Keys are **52% of the bytes of a level file**, measured on the real corpus. That is the whole reason
this policy exists: a key on a keyframe is paid for two hundred thousand times, a key on a settings
group is paid for once, and treating them the same is either a waste or an unreadable file.

So every model falls in exactly one of two classes, and the class is decided by asking **"can a level
contain more than a handful of these?"**

### SINGLE — full words, `snake_case`, no abbreviations

One instance per file, or a fixed small number. Written once, read by a person.

`Level`, `LevelSettings`, `GameLevel`, `GameEvents`, `CameraEvents`, `PlayerEvents`,
`PostProcessingEvents` (the container), `AudioLevel`, `LevelResources`, `LevelHints`, `LimitHints`,
`LevelMeta`, `ResourceMeta`, `Author`, `PermissionGrant`, every `UserSettings` group, `PublishProfile`,
`TrustedSource`, every `*Statistics`.

```
"resource_parallel_load_count", "long_press_move_threshold", "unknown_source_trust",
"most_played_level_id", "cursor_hide_abs"
```

Spell it out. A reader opening `settings.json` should never need this document.

### MULTIPLE — abbreviate to the shortest thing that stays distinguishable

Anything a level can hold hundreds or thousands of. Written by a tool, read by a tool.

`RectObject` and every subclass, every `*Key`/keyframe, every polymorphic `*Value`, `LevelTrack` and
its effects, `EffectData` and every `Effect*` sub-shape, every post-processing key, `CompositeShape`,
`Marker`, `Checkpoint`, `BeatSegment`, `ThemeData`, `Prefab`, `Modification`.

```
"f", "e", "v", "a", "l", "sp", "pos", "rot", "sca", "sz", "pv", "clr",
"intns", "sctr", "spd", "cntr", "hvsh", "slj", "minanc", "shid", "txid",
"crvmstr", "clrbl", "shwlim", "wmix1", "hslf", "maxavel"
```

Aim at **the Linux-command register**: `ls`, `mv`, `chmod` — short enough to type a thousand times,
long enough that someone who works with them daily reads them without thinking. Nobody reads either
without having learnt them once.

## How to shorten, in order of preference

1. **The word is already short** (≤4 chars): leave it. `arc`, `text`, `wrap`, `room`, `rate`, `gain`.
2. **Drop the vowels**, keep the silhouette: `intensity` → `intns`, `scatter` → `sctr`,
   `multiplier` → `mult`, `center` → `cntr`, `curve` → `crv`, `radius` → `rad`.
3. **Initials, when the full name is a phrase**: `hue_vs_hue` → `hvsh`, `scan_line_jitter` → `slj`,
   `has_stop_local_frame` → `hslf`, `particle_count` → `pc`.
4. **One or two letters, for the handful of keys on the very hottest models** — a keyframe's
   `f`/`e`/`v`, an object's `a`/`l`. Reserved for keys measured above ~10 000 per level.

**A MULTIPLE key carries no underscore at all.** The separator is a reading aid and nobody reads
these by eye — every one of them is one token: `crvmstr`, `clrdft`, `clrbl`, `anga`, `scaa`,
`minanc`, `minasp`, `shwlim`, `liftclr`, `wmix1`, `fontchrs`, `idctr`. A SINGLE key keeps its
underscores, because a person is the one reading it: `resource_parallel_load_count`.

That is what makes the two classes visually distinguishable in a file, which is worth more than the
byte it saves: **an underscore in a key means "a human is meant to read this one".**

## Rules that hold regardless of class

- **`snake_case`, lowercase, always.** A capital in a key is a bug — `Logo`, `K`, `V`, `clr_TL` and
  `Type` were all found that way and all fixed. `Type` is the reminder that a member with **no**
  `[JsonProperty]` is still serialized, under its C# name: every serialized member declares its key.
- **Every key comes from `Models/Names.cs`.** A string literal in a `[JsonProperty]` is a bug outside
  a frozen `Versions/VX_Y/` snapshot, which must spell keys the way its own generation did.
- **A key is reused across models only when they can never co-occur.** `a` is Active, Alpha and the
  A channel; `t` is time and a tangent. That is deliberate and is what keeps single letters
  available at all — but two keys on ONE model must never collide.
- **A word that is a term of art keeps its spelling** even when it looks compressible:
  `lowpass`, `fft`, `bpm`, `hdr`, `msaa`, `uv`. Inventing a project-local variant of a term the
  author will look up elsewhere is worse than the bytes it saves.
- **min/max is always a prefix**, never a suffix: `minanc`, `minasp`, `minor_radius`.
- **The member is right when the key says something different.** A key may be shorter than its C#
  member; it may not mean something else. `pos` ← `Positions` is fine, `deaths_bucket` ←
  `DeathsByCheckpoint` is not.
- **One concept, one spelling, across the whole format.** `src` everywhere, `fps` everywhere,
  `clr` everywhere, `eff` everywhere.
- **`.blob` does not care.** The binary codec is positional and writes no names, so all of this is a
  `.json` trade. Two constraints come with it, and the second is what lets a `.blob` from a newer
  build open at all: **never reorder a member while renaming it**, and **a new member is written
  LAST** - inserting one in the middle makes every trailing byte mean something else.
  `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md` carries that rule and its sibling in full.

## Null: when a key is not written at all

**A null SUB-MODEL is omitted whole, name included.** Both writers do it — the generated codec and
the reflective one, which have to agree byte for byte — and the rule is exactly "the member's type is
an `IModel<T>`", which is every concrete model and every polymorphic value interface.

That is what makes null affordable as a **third state**. Two states — the field has a natural "off"
inside its own domain (`ShapeId.Null` draws nothing, `ColliderId.Null` is decoration) — take a
sentinel, which costs nothing and is already the convention. Three states — "the author never touched
this" is distinct from every legal value and the consumer must supply its own default — take null,
because no value can encode it. `ColorCurvesKey`'s eight curves are the worked example.

**The validation system had to learn it too.** Every property rule reports a null as a violation —
that is the safety net for a forgotten `RuleNotNull`, and a fixture per rule pins it — so the moment
a member stopped being constructed, every bound on it started reporting an ABSENT value as out of
range. `[RuleOptional]` is how a model says null is legal here; it suppresses nothing but the null
case, and the moment the property holds a value every rule applies as before. **A nullable member
carries it**, or validation calls the whole format broken.

Two consequences to design against:

- **A member that may be null must be CONSTRUCTED null.** Absent reads back as whatever the
  constructor left, so a nullable member with a non-null default cannot round-trip its null.
- **Collections are deliberately NOT skipped.** An empty list and a missing one are different states
  the blob codec keeps apart, and dropping a null list would make JSON the one format that cannot say
  which it had.

**A sentinel that has to be invented is the smell.** `LevelRules.NullSeed = 0` works because 0 was
never a legal seed. `LevelTrackEffects` was the opposite case and is the worked example of the fix:
every audio track wrote all eleven DSP effects with all their parameters whether or not one was in
use — **806 bytes per track of pure default** — because "is this effect here" had no way to be said
except as a value. The eleven slots are born null now; `MixLevel` kept its own sentinel, because
−80 dB is the bottom of a real range and answers a different question ("how loud", not "is it
here").

## When a key changes

Pre-release: change it in place. No snapshot, no migrator, no `[ModelGeneration]` bump — root
`CLAUDE.md` Rule 11. The cost is that older files read back with defaults where a key moved, silently,
so re-save whatever local content matters (`TestLevels/BotCorpus` included).

After release that inverts completely: a rename then needs the full snapshot and migrator that
`Assets/Plugins/BulletHeroSDK/Versions/README.md` describes, and a rename that only saves bytes stops
being worth it at all.

**The permission above is unqualified, and it was not always.** A prefab override used to be
addressed by the dotted spelling of its target's keys, so renaming a key on anything a
`PrefabObject` could override silently voided every override already written against the old one -
a cost that would have outlived the release and contradicted this very rule. An override is
addressed by a stable number now (`ModificationFields`), so a key rename costs it nothing. See
`Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md`.
