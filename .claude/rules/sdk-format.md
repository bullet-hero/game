---
paths:
  - "Assets/Plugins/BulletHeroSDK/**"
---

# Working inside the SDK

`Assets/Plugins/BulletHeroSDK` is a separate library, deliberately designed for open source, but it
is **a full part of this project** — treat it as such, just living in a different place (its own git
submodule/repo, `vertoker/bullet-hero-sdk`).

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

## No migrations before release — the format may simply break

The game has no players, so there is no file on anyone's disk worth preserving. A change to the
on-disk format is made **in place**: change the model, change the key, done.

Do **not** write a `VX_Y/` snapshot, a migrator, a compatibility shim or a key-rewrite pass for it,
and do not bump a `[ModelGeneration]` to mark it. Every domain stays at the generation it is on until
the game ships — all 20 read generation 1 (`ModelGenerations.Release`).

The versioning MACHINERY stays: `[ModelGeneration]`, `VersionedTypeRegistry`, `IMigration` and the
`Versions/V0` scaffold that exercises them end to end.

**The cost, stated so it is not a surprise:** a level, `settings.json` or a statistics file written
before such a change reads back with defaults where the change landed, **silently** — nothing throws,
because a reader that finds no key uses the constructor's value. So a format change is followed by
re-saving whatever local content matters, `TestLevels/BotCorpus` included. That corpus predates at
least one key rename already, and a round trip cannot detect it.

## Two rules `.blob` takes on, and they are frozen at release

Both are the price of degrading a binary format at domain granularity, and both are cheap only while
nothing is on anyone's disk.

1. **Member order in the blob is append-only.** A new member is written LAST. The generator writes
   members in declaration order, so inserting one in the middle makes every trailing byte mean
   something else and a short payload stops being recoverable. `Docs/NAMING.md` carries the
   neighbouring half - never reorder a member while renaming it.
2. **A domain's generation rises for a new polymorphic VARIANT too**, not only for a shape change -
   a new `ObjectType`, a new `FloatType`, a new licence form. In JSON an unknown tag is survivable
   because the payload is skippable; in the blob it is not, so the reader skips the whole ROOT that
   carried it, and this rule is what makes that sufficient.

Both are stated in full in `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md`, beside what the format
promises: **a file opens, with no unhandled exception, and every loss is reported.**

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
