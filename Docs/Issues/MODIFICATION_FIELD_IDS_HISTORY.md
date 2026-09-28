# Modification field ids

> **Status:** built and shipped; recorded 2026-09-11. Closes `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`
> section 2, and it fixed two live defects rather than a latent risk.

**BUILT.** This is `PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §2, carried out. It replaced
`ModificationKey.Path` - a dotted JSON-key spelling stored in level files - with a numeric field id,
and deleted the reflective path machinery that existed to resolve one.

It was not format hygiene ahead of a rename. Two defects were measured while it was being designed,
and both were live: **three of the twenty-eight recorded paths did not resolve at all**, and **an int
override never applied under any circumstances**. Per-instance prefab overrides were substantially
broken, silently, in every level.

---

## The two defects, as measured

### Three spellings named a key no model declared

`ModificationUtils` keyed its table on the `[JsonProperty]` name. Three operations recorded a path
that was not the one their model declared:

| Recorded path | Declared key | Sites |
|---|---|---|
| `Names.Active` = `"active"` | `Names.ActiveShort` = `"a"` | `OpLevelObjectActive`, `InspectorRectView` |
| `Names.Layer` = `"layer"` | `Names.LayerShort` = `"l"` | `OpLevelObjectLayer`, `OpLevelObjectMove`, `OpLevelObjectParent`, `InspectorRectView` |
| `Names.Pivot` = `"pivot"` | `Names.PivotShort` = `"pv"` | `OpKeyPivot`, `OpKeyPivotValue`, `InspectorKeyPivotView`, `KeyTrackModificationPaths` |

`ModificationUtils.Apply` returned on the failed lookup with only a commented-out `LogWarning`. An
author overriding Active, Layer or Pivot on a materialized prefab child got an override that was
recorded, saved, listed by `OverrideToggle` as present - and never applied.

`KeyTrackModificationPathsTests` could not catch it: it compared two tables against **each other**,
not against the model. Both said `Names.Pivot`; both were wrong.

**Measured.** A sweep read `ModificationPath` off every operation declaring one, plus the seven paths
passed straight to `ModificationRecorder.Record`, and asked each against the `[JsonProperty]` names
of the object type that operation edits. **Five sites failed, across exactly three spellings:**

```
OpLevelObjectActive            -> "active"   (RectObject declares a)
OpLevelObjectLayer             -> "layer"    (RectObject declares l)
ModificationRecorder.Record    -> "layer"    on RectObject   (OpLevelObjectMove, OpLevelObjectParent)
OpKeyPivot                     -> "pivot"    (RectObject declares pv)
OpKeyPivotValue                -> "pivot"
```

Every other spelling the sweep reached was correct - three mistakes, not a systemic drift. **Nine
sites in total carried the three wrong constants**; four of them (`InspectorRectView` twice,
`InspectorKeyPivotView`, `KeyTrackModificationPaths`) were outside the sweep's reach because they
feed `OverrideToggle` and the timeline's marker rather than the recorder, and were found by reading
rather than by test. They were consistently wrong TOGETHER with the recording sites, which is why the
editor's own override indicator agreed with the broken write and nothing looked amiss.

### Four kinds of value did not survive `Apply`

`Modification.Value`'s setter normalizes every integral to `long` and every float to `double` -
deliberately, so an override still `Equals` itself after serialization. `ModificationUtils.Apply`
then guarded the write with `CheckTypeMatch(value.GetType(), property.PropertyType)`, i.e.
`typeof(int).IsAssignableFrom(typeof(long))`, which is **false**. The same held for every enum, every
id struct read back as a number, and `AppearingMask`.

Nothing tested it: `BlobCodecTests` and `ModelUtilsTests` built a `Modification` and asserted it
round-trips, never that it applies.

**Measured, one field per kind, with the key spelled as the model declares it so that path
resolution was not the variable:**

| Kind | Field | In memory | After a serializer round trip |
|---|---|---|---|
| string | `RectObject.Name` | applies | applies |
| bool | `RectObject.Active` | applies | applies |
| int | `RectObject.Layer` | **DID NOT APPLY** | **DID NOT APPLY** |
| struct | `RectObject.Span` (`FrameSpan`) | applies | applies |
| id | `ShapeObject.ShapeId` | applies | **DID NOT APPLY** |
| enum | `TextObject.HorizontalAlignment` | applies | **DID NOT APPLY** |
| whole list | `RectObject.Positions` | applies | applies |

**The int case needed no file at all:** `Modification.Value`'s setter widens the 7 to a `long` at
construction, so the override was unusable before anything was written anywhere. The enum and the id
held their type in memory and arrived as a number on the far side of the serializer, which is the
only state an override is ever in when a level is loaded.

All seven kinds apply now, in both columns. `ModificationValues.TryConvert<T>` is the fix, and it
exists only because the field id forced the apply path to be rewritten.

---

## The decisions

### A2 - the address is a struct of three numbers, not a path

```csharp
public struct ModificationKey : IModel<ModificationKey>, IComparable<ModificationKey>
{
    public ObjectId ObjectId { get; set; }   // template-inner object, unchanged
    public int Field { get; set; }           // ModificationFields.*, one flat append-only space
    public int Index { get; set; }           // element of a collection field, or WholeField (-1)
}
```

Rejected, and why:

- **One int, no index.** Would close the only nesting with a concrete use - overriding element *k*
  of a keyframe track instead of replacing the whole track. One int now costs nothing; after release
  it costs a generation bump and a migrator.
- **A packed `long` path (4 × 8-bit id + index).** The index ceiling of 255 is below the number of
  keyframes a colour track holds. Fails on arithmetic.
- **`PathSegment[]`.** `ModificationKey` is a dictionary key, rebuilt by `ModificationRecorder
  .TryFind` once per field per selected object per inspector refresh. An array has reference
  equality, needs a custom comparer with sequence hashing, allocates on every construction, and
  stays mutable after insertion into the dictionary it keys. Full generality bought with a
  correctness hazard.

**The members stayed settable auto-properties rather than becoming a `readonly struct`**, and that is
load-bearing: Newtonsoft binds a constructor by matching parameter names against the resolved
PROPERTY names, which here are `id`, `f` and `i`. A readonly struct would bind nothing and read back
three defaults, silently - and `JsonParityTests` compares exactly that reflective writer against the
generated one.

**What A2 gives up, stated plainly:** an override can no longer address a field *inside* a
polymorphic value - `fsize[0].f` in the old spelling. It addresses the keyframe itself (`FontSizes`,
index 0) and carries the whole `FontSizeKey` as its value. `Modification.Value` is untyped and
`CopyValue`/`Equals` already handle a model-typed value, so the capability survives at coarser
granularity. This is the point at which `ModificationImplementations` stopped being needed.

### C2 - one flat, append-only, banded number space

The number belongs to the **declaration**, not to the runtime type, so inheritance falls out:
`RectObject.Layer` is one number and every derived object uses it. Banded by declaring type exactly
as `RandomTracks` is banded, for the same reason - a number stays readable in a log, and the
append-only rule is one rule rather than five.

```
0x01  RectObject      0x02  ShapeObject     0x03  TextObject
0x04  EffectObject    0x05  PrefabObject (reserved, nothing overridable)
```

| Id | Field | Id | Field |
|---|---|---|---|
| `0x0101` | `RectObject.Name` | `0x0205` | `ShapeObject.Colors` |
| `0x0102` | `RectObject.Active` | `0x0206` | `ShapeObject.UVs` |
| `0x0103` | `RectObject.Span` | `0x0301` | `TextObject.Text` |
| `0x0104` | `RectObject.Layer` | `0x0302` | `TextObject.FontResourceId` |
| `0x0105` | `RectObject.ParentObjectId` | `0x0303` | `TextObject.Colors` |
| `0x0106` | `RectObject.Positions` | `0x0304` | `TextObject.FontSizes` |
| `0x0107` | `RectObject.Rotations` | `0x0305` | `TextObject.Fillments` |
| `0x0108` | `RectObject.Scales` | `0x0306` | `TextObject.Appearings` |
| `0x0109` | `RectObject.Sizes` | `0x0307` | `TextObject.AppearingMask` |
| `0x010A` | `RectObject.AnchorsMin` | `0x0308` | `TextObject.WordWrap` |
| `0x010B` | `RectObject.AnchorsMax` | `0x0309` | `TextObject.HorizontalAlignment` |
| `0x010C` | `RectObject.Pivots` | `0x030A` | `TextObject.VerticalAlignment` |
| `0x0201` | `ShapeObject.ShapeId` | `0x0401` | `EffectObject.EffectId` |
| `0x0202` | `ShapeObject.ColliderId` | | |
| `0x0203` | `ShapeObject.ShaderType` | | |
| `0x0204` | `ShapeObject.TextureResourceId` | | |

`0` is `ModificationFields.None` - what an operation that participates in no override says, replacing
the old `null`.

**Twenty-nine numbers where there were twenty-eight strings**, and the extra one is the point:
`ShapeObject.Colors` and `TextObject.Colors` share the wire key `"c"` but are two separate
declarations, so they take two numbers. The key alone now says which field it means. The arithmetic
checks out against the models: 33 serialized members across the five types, minus `RectObject
.ObjectId` (the identity the address is built FROM) and `PrefabObject`'s own `PrefabId`/`ObjectIds`/
`Modifications` (what an override is expressed IN).

This inverted one existing assertion on purpose. `KeyTrackModificationPathsTests` stated that the
table "answers the same for either object - a path is a field NAME". It answers *per object type*
now, and the table takes the object; the fixture was rewritten rather than renamed away.

### B1 - the author writes the number, the generator refuses anything else

Constants live in **one file of their own**, `Models/ModificationFields.cs`, in the shape of
`RandomTracks.cs`: a band map in the header, one `public const int` per field, append-only, a number
never reused after its field is removed. The attribute references the constant and sits above the
`[JsonProperty]`:

```csharp
/// <summary> Draw order relative to the parent. </summary>
[RuleInRange(ValueRules.MinLayer, ValueRules.MaxLayer)]
[ModificationField(ModificationFields.Layer)]
[JsonProperty(Names.LayerShort)]
public int Layer { get; set; }
```

Rejected:

- **Declaration order (1..N).** A member reorder - which ReSharper, a cleanup pass or a human will
  do - silently renumbers everything. That is the fragility being removed, moved from the spelling
  of a key to the order of lines.
- **Hash of the JSON key.** Re-couples the id to the spelling. Solves nothing.
- **Hash of the C# member name.** Makes a C# rename the breaking change instead - and refactoring
  tools do that without asking. Strictly worse than the above.
- **An `AdditionalFiles` manifest the generator reads.** This is B1 with the numbers moved out of
  sight, plus a second artifact and an Editor tool to maintain it. Worth it at hundreds of members;
  not at twenty-nine.

**The generator is what makes the hand-written number safe:**

| | Refuses |
|---|---|
| `BHS1201` | a `[ModificationField]` whose id collides with another member's, naming both |
| `BHS1202` | a `[ModificationField]` on a member with no `[JsonProperty]`, or with no setter |
| `BHS1203` | an id of `0`, or a band already claimed by a different declaring type |

Errors, never silent skips - the same stance `BHS1003` takes.

**`BHS1203` checks the band without holding a band map.** Rather than hardcoding
`0x01 = RectObject`, it asserts that all ids sharing a high byte are declared on ONE type. The
guarantee is the same and the generator carries no second copy of `ModificationFields`' header to
keep in lockstep with the first. Inheritance does not confuse it: the attribute sits on the
declaration, never on a type inheriting it.

**`BHS1202` is not a second encodability check.** `ModelGenerator` already refuses a member it cannot
encode (`BHS1003`) and owns every type these attributes sit on, so restating that would duplicate a
rule. What it checks instead is what THIS table needs: an override has to survive a save and has to
be writable, so the member needs both a `[JsonProperty]` and a setter.

---

## What the generator emits

A fourth substantive generator beside `ModelGenerator`, `ValidationGenerator` and the sandbox probe,
in `Roslyn/Generators/Modification/`. It keys on `[ModificationField]` via
`ForAttributeWithMetadataName` over property declarations, collects, and writes
`ModificationTable.g.cs`:

```csharp
public static class ModificationTable
{
    /// <summary> Writes one override onto a materialized object. False = it did not land, and why is not the caller's business. </summary>
    public static bool Apply(RectObject obj, int field, int index, object value);

    /// <summary> Whether this id is a field of anything at all - what validation asks. </summary>
    public static bool Exists(int field);

    /// <summary> Whether it is a collection, i.e. whether an index is legal on it. </summary>
    public static bool IsCollection(int field);

    /// <summary> The property behind an id, for the rule-checked write only. Never on the apply path. </summary>
    public static PropertyInfo PropertyOf(int field);
}
```

`Apply` is a flat `switch`, fully reflection-free, one case per id. A member declared on the root
type is one case with no type test; a subclass's own is one case with exactly one:

```csharp
case 0x0205:
{
    if (index < 0)
    {
        if (!ModificationValues.TryConvert<List<IColor4X4Key>>(value, out var whole)) return false;
        target.Colors = whole;
        return true;
    }

    var list = target.Colors;
    if (list is null || index >= list.Count) return false;
    if (!ModificationValues.TryConvert<IColor4X4Key>(value, out var element)) return false;

    list[index] = element;
    return true;
}
```

An index past the end is refused rather than grown into: the override was written against a template
that HAD that element, so applying it anyway would invent content.

`PropertyOf` is a lazily-built dictionary, each entry emitted **literally** as
`typeof(ShapeObject).GetProperty(nameof(ShapeObject.ShapeId))` - no assembly scan, so nothing an
IL2CPP strip can take away. It exists only so the rule-checked write survives.

### `ModificationValues.TryConvert<T>` - hand-written, not generated

One small helper in the SDK, and the answer to the normalization problem: fast path `value is T`,
otherwise back through the very serializer that gave the value its shape - a `long` that was an
`int`, a number that was an enum or an id, a `JToken` that was a model or a list. Chosen over
twenty-nine hand-rolled conversions because the value reached `object` through that serializer, so
converting it back through the same one is a definition that already applies rather than a second
one written by hand. It never throws: a failed conversion is an override that does not land, which
is the caller's whole answer.

It allocates. The apply path runs per override per materialize - not per frame - and the fast path
already covers every override applied in the session that recorded it.

---

## What was deleted

This was the larger half of the change, and it is why the item was worth doing rather than papering
over.

| Went | Lines | Why it could |
|---|---|---|
| `Services/ModificationService.cs` | 327 | **Used by nothing but its own two test files.** Its hand-written `Enumerator`/`PathPart` path parser, with its own `ArgumentException`s, was dead production code |
| `ModificationUtils`' reflective half | ~310 of 377 | `Data`/`ListIndexers`/`ProcessedTypes`, `AddProperties*` (sixteen generic overloads), `AddPropertiesRecursive`, `RegisterProperty`, `GetCategory`, `ParsePath`, `PathSegment`. The static constructor walked ~200 types at startup; the generated table has 29 entries |
| `ModificationImplementations` + its generator | 218 + 167 generated | Its only consumer was the recursive walk above |
| `ValueRules.MaxModificationPath` | 1 | There is no path to bound |

**`ModificationImplementations` was a recent, deliberate fix, so deleting it needs the reasoning
recorded rather than just the diff.** It was added because the reflective walk stopped at an
interface, so an override addressed at `fsize[0].f` resolved to nothing and was dropped in silence.
A2 does not re-open that hole; it makes the address unrepresentable. The failure it prevented cannot
occur because the thing that failed no longer exists. **If A2 is ever reversed, that generator comes
back.**

**What was NOT deleted:** `IsValueAllowed` / `SetValueChecked`'s *capability*. An override writes
straight into a model and bypasses every rule the target property carries - the one hole the
validation standard cannot close from the model side. Both moved onto `ModificationTable.PropertyOf`
plus the existing `BasePropertyRuleAttribute` walk, and `ModificationCheckedWriteTests` still pins
them. That is the only remaining caller of `PropertyOf`, and the only reflection left anywhere in
this system.

---

## Wire format

Rule 11 applied: the stored form changed **in place** - no snapshot, no migrator, no
`[ModelGeneration]` bump.

**JSON.** `ModificationKey` is three numbers. `Names.PathShort` (`"p"`) is retired: a key may be
shorter than its member but may not mean something else, and `"p"` no longer means anything.
`Names.FieldShort = "f"` and `Names.IndexShort = "i"` replaced it - both spellings are in use on
other models (`FrameShort`, `InShort`), which the reuse rule permits because those models can never
co-occur with a `ModificationKey`, and neither collides with the other two keys on this one.

```json
{"id": 12, "f": 260, "i": -1}
```

**The index is written unconditionally.** Omitting it at `-1` would save eight bytes per override,
and it is refused because `ModificationKey` has **two** writers that must agree byte for byte - the
reflective one (Newtonsoft over the struct's own `[JsonProperty]`s, reached through
`DictionaryModificationsConverter`) and `JsonPrimitives.Write`. Conditional omission means
`DefaultValueHandling` on one side and an `if` on the other, i.e. exactly the divergence
`JsonParityTests` exists to catch. The string that was removed already paid for those eight bytes.
Revisit only with a measurement.

**Blob.** `BlobPrimitives.Write(ref BlobWriter, ModificationKey)` is three `WriteInt`s;
`ReadModificationKey` three `ReadInt`s. `NAMING.md`'s positional constraint applies: **the index is
written LAST and never moves**, and `Field` took `Path`'s place rather than being appended - legal
only because nothing on disk predates it.

**The cost, per Rule 11:** a level saved before this change reads back with its overrides gone, and
nothing is reported - a reader that finds no key uses the constructor's value. `TestLevels/BotCorpus`
and any local content wants re-saving.

---

## What this deliberately does not do

- **It does not make an override address anything inside a polymorphic value.** Stated under A2 and
  deliberate. If that is ever wanted, it is a new nesting design, not an extension of this one.
- **It does not spend the index in the editor.** `ModificationKey.Index` is carried, validated and
  applied, but every operation still records a track whole: a structural edit changes which elements
  exist, so the track is the only thing it can honestly capture. The index is what the address was
  widened for, and the editor is where it would be spent.
- **It does not touch `ObjectId`.** The "which object" half of the key was not in question -
  `IDENTIFIERS.md`'s verdict is that the id types are fine.
- **It does not add a graph-pass check that an id exists on the template object it addresses.**
  `RuleModificationKeyValidAttribute`'s header says why that needs the placement, its `PrefabId` and
  the template. It became *possible* for the first time here, since the generated table can answer
  "does this field exist on that type" - worth its own item, not this one.
- **It does not report a failed apply.** `Apply` answers `false` silently, which is correct at that
  layer. With a registered id and a checked index, the remaining ways to fail are a stale `ObjectId`
  and a type mismatch, and the first is already swept by `PrefabMaterializer`.

## The rule that changed shape with the address

`RuleModificationKeyValidAttribute` used to ask whether a dotted path was non-empty and under a
length ceiling - the most a string could be asked without the model in hand. It asks the real
question now: is the field registered, and is an index present only on a collection field.

It **declines to fix** (`HasFix => false`), which `RuleReferenceExistsAttribute` already does for the
same reason: an unregistered id cannot be turned into a registered one without inventing which field
the author meant, and repointing a broken `ObjectId` would apply the override to the wrong object,
silently and plausibly. Dropping the whole entry is the right repair and it belongs to whoever owns
the dictionary. A fix that sometimes does nothing is worse than an absent one.

## Manual checks

Automated tests cannot answer these.

1. Place a prefab, override **Layer** on a materialized child, save, reopen. The child keeps the
   overridden layer. This is the case that was broken and the single clearest proof the change
   landed.
2. The same for **Active** and for a **Pivot** keyframe edit.
3. Override a field, then untick its `OverrideToggle`. One undo step returns it to the template's
   value; redo puts the override back.
4. Override a field on a child of a **nested** placement while inside Prefab Mode for the outer
   template. It records against the inner placement, not the outer one.
5. Open a level saved before this change. Every override it held is gone and no error is shown - the
   expected Rule 11 outcome, and the reason `TestLevels/BotCorpus` wants re-saving.
