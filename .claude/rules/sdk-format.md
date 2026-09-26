---
paths:
  - "Assets/Plugins/BulletHeroSDK/**"
---

# Working inside the SDK

`Assets/Plugins/BulletHeroSDK` is a separate library, deliberately designed for open source, but it
is **a full part of this project** — treat it as such, just living in a different place (its own git
submodule/repo, `bullet-hero/sdk`).

Check its own `README`/`TODO` before making structural changes, and prefer editing the submodule's
repo directly over patching it in place here. Its `CLAUDE.md` is the layer-level record.

New SDK code must work on files **and** on in-memory data, use BCL async only, and reference no
`UnityEngine` type — the SDK is meant to run as a server DLL.

## Naming a JSON key

**Read `Docs/NAMING.md` before adding or renaming one.** One rule decides it: **a key's length is a
function of how many of them a level can contain.**

- One instance per file → full `snake_case` words.
- Thousands → abbreviate to the Linux-command register (`f`, `e`, `v`, `intns`, `minanc`, `hvsh`).

Keys are **52%** of the bytes of a level file, which is why this is a rule and not a preference.

Every serialized member declares its key through `Names.cs` — a member with no `[JsonProperty]` is
still serialized, under its C# name.

## Since 1.0.0 the format is not changed in place

**Until 1.0.0 the format was free**: the game had no players, a change was made in place, and every
domain stayed at generation 1 (`ModelGenerations.Release`). That ended with the release - players
have files on disk that every later build must open.

So a change to the on-disk format now follows `Docs/VERSION-BUMP.md`, "After release: the full
procedure": the domain takes `ModelGenerations.Current + 1`, the old shape is frozen as a
`Versions/V<old>/` snapshot, a `ModelMigration<From, To>` walks it up, and builtin levels and
`TestLevels/BotCorpus` are re-saved. **No compatibility shim or key-rewrite pass in place of a
migrator, and no change without a bump.** The versioning machinery - `[ModelGeneration]`,
`VersionedTypeRegistry`, `IMigration`, the `Versions/V0` scaffold - is what carries it.

## From 1.0.0 on: every change bumps, one counter, a newer file is refused

1. **Every model change is a generation bump.** A shape change, an added member (at the end or not)
   and a new enum variant (`ObjectType`, `FloatType`, `VectorType`, a licence form) alike - no case
   is free.
2. **Generations come from ONE global counter.** A bump takes `ModelGenerations.Current + 1` for the
   domain that moves, never "the next free number for that domain" - that is what keeps the single
   `mg` meaningful and `LevelMeta.MinGeneration` against `LevelGenerations.Required()` exact.
3. **A file carrying a generation HIGHER than this build's latest for that domain is not read.** No
   degrading, no skipped root, no defaults: `NewerGenerationException` is thrown and the player is
   told to update. An OLDER generation still migrates.

**A wholly new model that touches no existing one is not a bump** (avatar skins in their own file,
say): a new domain, starting at the named constant `Current` points at that day - no snapshot, no
migrator, since nothing on disk has that shape. The moment an EXISTING model gains a member, a key or
an enum variant because of it, that existing domain bumps. `Docs/VERSION-BUMP.md`, "What does NOT need
a bump".

Declaring a new member last stays as hygiene only - it keeps a snapshot a prefix of the live class.
Both halves are stated in full in `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`, "An older
generation migrates, a newer one is refused".

## The model contract is generated

A model file holds its members, its constructors and whatever is genuinely its own.
`Copy`/`Clone`/`Reset`/`Update`/`Pull`/`Equals`/`GetHashCode`, the `.blob` `Write`/`Read` and the
JSON `WriteJson`/`ReadJson` are all written by `BH.SDK.Roslyn`'s `ModelGenerator` for every type
carrying `[GenerateModel]`.

Adding a model means writing `[GenerateModel] public sealed partial class`; adding a member means
adding the property. Three types opt out on purpose and say why in their own headers (`FrameSpan`,
`ModificationKey`, `Modification`).

**A frozen snapshot under `Versions/V<n>/` is a generated model too** - it has to be, because a
migrating reader reads one with its own codec rather than reflectively. So a snapshot holds only what
the generator can encode and constructs its members like any other model; `Versions/README.md`
carries the conventions in full.

The generator REFUSES rather than degrades: a member it cannot encode, a type that forgot `partial`,
a base it does not also own are all errors naming the thing — because a member quietly missing from
one of seven bodies is the defect it exists to end.

## Rebuilding the Roslyn assembly is mandatory and unprompted

Analyzers and source generators are a **precompiled `.dll`**. Editing a `.cs` under
`Assets/Plugins/BulletHeroSDK/Roslyn/` changes NOTHING until that assembly is rebuilt, and Unity goes
on running the previous one while every source file on disk says otherwise.

Run the `roslyn-rebuild` skill after any change there. `Assets/Plugins/BulletHeroSDK/Roslyn/README.md`
is the record.
