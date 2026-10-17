# Generating the validation walk

**Status:** COMPLETED. Executed 2026-09-03 (see "What shipped"), closed 2026-10-17, when the
acceptance test was re-run: `Core.Tests.ValidationParityTests`, both cases pass against
`Docs/validation-baselines/`. Step 5's second half stays undone on purpose, see below. The two items
under "Not in scope" are still open and belong to no plan.

## Why

`RuleAnalyzer.AnalyzeRecursive` is a reflection walk. Per object it calls
`property.GetValue(target)` - a `PropertyInfo` invoke, boxing every value type it reads - for every
public readable+writable property, then recurses into lists and dictionary values. The type caches
it already keeps (`_typesCache`, `_objectRulesCache`, `_containerCache`) remove the *attribute
lookup*; they do nothing about the invoke, which is the per-object cost.

Measured on the real corpus, not on a microbenchmark:

| | volcano | weathergirl |
|---|---|---|
| `level.json` | 15.7 MB | 3.2 MB |
| JSON nodes | 2 131 579 | 420 754 |
| property reads | **≥1 365 856** | ≥267 554 |

Those counts are a **lower bound**: JSON omits defaulted members, while the walk reads every
property of every `[RuleContainer]` whether or not it was serialized. And `RuleFixer.FixUntilStable`
re-runs the whole analyzer after each repair pass, so `ValidateAndFix` multiplies it again.

The precedent is in this repository and it is the same shape of fix: the generated `.blob` codec
reads volcano in **203 ms against JSON's 9 946 ms**, and the generated JSON path cut reading from
11 249 ms to 1 837 ms - because reflection dominates reading. Validation is the same reflection walk
over the same graph, and nothing has been generated for it yet.

**A compiled-accessor cache is not an option**, which is why generation is the answer rather than a
convenience: `System.Reflection.Emit` is unavailable on IL2CPP and `Expression.Compile` degrades to
interpretation under AOT, so any "cache a `Func<object, object>` per property" scheme is fast in the
Editor and worthless on Android and iOS - the two platforms where a slow validation is actually felt.

## What shipped (2026-09-03)

All six steps below are done, two of them differently from how they are written. Read this section
before the steps: three of their claims turned out to be wrong, and the corrections are here.

| level | rules pass, before | after | |
|---|---:|---:|---:|
| volcano (19 341 objects) | 1614 ms | **850 ms** | 1.9x |
| weathergirl (4151 objects) | 264 ms | **112 ms** | 2.4x |

**1.9x, NOT the order of magnitude the `.blob` codec bought**, and the reason is worth stating
because the analogy in "Why" above invites the wrong expectation: there, reflection was the WHOLE
cost of reading, and removing it left nothing. Here it was part of it. What survives is the virtual
`rule.IsValid(object, RuleContext)` on every rule of every node and the boxing of every value type at
that boundary, and removing those needs typed rule evaluation - a different piece of work.

**Where the speedup actually came from**, in the order the measurements found it:

- Generating the walk at all: 1614 -> 1370 ms. **Barely a sixth of it**, which was the surprise.
- Pushing the trace segment lazily rather than per property: 1370 -> 1334 ms. Almost nothing.
- **Hoisting `IsValidType` off the per-node path: 1334 -> 850 ms.** That one check - a reflective
  type test run per rule per node - was the elephant, and it was step 5 below rather than steps 1-3.

**Step 5 is therefore half done, and the other half is not worth doing the way it is written.** The
check is gone from the hot path (`RuleTable.RulesTypeChecked`, `PropertyEntry.TypeChecked`), but the
`ArgumentException` and the pooled-buffer `finally` STAY, because the reflective path stays. It also
cannot be hoisted out of the rule loop entirely: an earlier failing rule breaks that loop, so a later
misapplied one is never reached and must not throw.

**Two refusals were written and withdrawn.** `BHS1101` ("a `[RuleContainer]` must be partial") and
`BHS1107` ("`IValidatable` is the generator's to implement") both describe LEGAL states - the
reflective fallback exists precisely for them - and both errored on dozens of the private nested
fixtures in `Tests/Rules`, which are the only coverage that fallback has. Making a test fixture
partial to satisfy a generator would delete the path it was written to exercise. What they were
protecting moved to `Tests/Rules/RuleContainerCoverageTests`, scoped to the SDK assembly, where the
claim can actually be made. The numbers are retired, never reissued; `BHS1102`-`BHS1105` and
`BHS1108` remain.

**The acceptance test needed the corpus MUTATED.** All three corpus levels report zero findings, so
a baseline of them pins nothing - not the order, not the traces, not that the walk reached anything.
`Core.Tests.ValidationParityTests` breaks a leaf rule on every object and on the first key of every
track (never a collection rule, which would suppress the descent it is trying to cover), which turns
volcano into 107 426 ordered findings. The baseline is a count plus an FNV-1a-64 digest plus the
first 200 lines, in `Docs/validation-baselines/`.

---

## Measured, before any of this (2026-09-03)

`Core.Tests.CorpusLoadCostTests`, real corpus, minimum of three passes, JSON path:

| level | objects | deserialize | **rules** | graph | findings |
|---|---:|---:|---:|---:|---:|
| smoke | 2 | 0 ms | 0 ms | 0 ms | 0 |
| **volcano** | **19 341** | 2085 ms | **1614 ms** | 20 ms | **0** |
| weathergirl | 4151 | 380 ms | **264 ms** | 4 ms | 0 |

Two things this changes about the plan above:

- **The rules pass is 1.6 s, not the 2.2 s `LevelLoaderService`'s own comment names** - that comment
  predates the generated JSON codec. It is still 44% of what opening volcano in the editor costs,
  and it is charged on the EDITOR path alone: `LoadLevel` has defaulted to `LevelValidation.Skip`
  for a while, so nothing on the playback path pays it. The prize here is editor UX.
- **EVERY CORPUS LEVEL REPORTS ZERO FINDINGS**, which is what an acceptance test has to work around:
  a baseline of "no issues" pins neither the order, nor the traces, nor that the walk reached
  anything at all. `Core.Tests.ValidationParityTests` therefore MUTATES each level first - an
  over-long `Name`, an out-of-range `Layer` and one out-of-timeline key per track, all of them on
  LEAF properties so no collection rule fires and no descent is suppressed - which turns volcano
  into **107 426 ordered findings** covering its whole tree (weathergirl 25 218, smoke 6). The
  baseline stores a count plus an FNV-1a-64 digest plus the first 200 lines, in
  `Docs/validation-baselines/`; the text itself is megabytes.

Also measured from the sources, since several steps below depend on it: 200 `[RuleContainer]` types,
all already `[GenerateModel] partial`, 3 abstract, 0 structs; 61 derived types over 7 bases, max
depth 2; 799 walked properties of which 673 carry a rule and 145 carry two to five; **only 8 types
carry no rule at all**, and all 8 are leaves - which is what refutes step 4 below.

## What already exists to build on

`BH.SDK.Roslyn`'s `ModelGenerator` writes `Copy`/`Clone`/`Reset`/`Update`/`Pull`/`Equals`/
`GetHashCode`, the `.blob` `Write`/`Read` and the JSON `WriteJson`/`ReadJson` for every
`[GenerateModel]` type. It already knows how to walk a model's members, and it already **refuses
rather than degrades** - a member it cannot encode is an error naming the member. That refusal
discipline is what makes a generated validator trustworthy: a rule silently not run is exactly the
failure the rule engine exists to prevent.

Every type the analyzer walks is already marked: `[RuleContainer]` on the class,
`BasePropertyRuleAttribute` subclasses on properties, `BaseObjectRuleAttribute` subclasses on the
class. The generator needs no new authoring surface.

## Shape of the generated code

One method per `[RuleContainer]` type, emitted into the existing `partial`:

```csharp
partial class RectObject
{
    void IValidatable.Validate(ref RuleWalk walk)
    {
        walk.ObjectRules(this);              // the [BaseObjectRule] set, unrolled

        walk.Property(RuleIds.Layer, Layer); // direct field read, no boxing for the common types
        walk.Property(RuleIds.Span, Span);

        walk.Enter(RuleIds.Children);        // trace push, once
        foreach (var child in Children) walk.Descend(child);
        walk.Exit();
    }
}
```

Four properties this must keep, each of which the current walk has and is easy to lose:

1. **The trace.** `RuleIssue` carries `List<RulePath>` and `RuleFixer` navigates back through it to
   write a repair. The generated walk pushes and pops the same `RulePath` values; a generated
   `Enter`/`Exit` pair per walkable member is what preserves it.
2. **Issue order.** `RuleFixer` depends on the reverse order of issues ("what makes the reverse-order
   fix pass repair the pair first"). Object rules run **before** the property walk today; the
   generated method must emit them in that order.
3. **Scope rebasing.** `if (target is Prefab prefab) context = context.WithScope(prefab)` - a prefab
   template rebases frames and parent ids for its whole subtree. The generator knows statically which
   type that is, so this becomes a compile-time branch instead of a runtime type test. It used to be
   spelled against an `IFrameScope` marker interface, deleted when a template's timeline became its
   root's span; `ValidationSpecFactory` names the concrete type instead.
4. **Runtime subtype dispatch.** A declared property type can hold a subclass carrying its own rules -
   `IsWalkable` is deliberately permissive about this. So `Descend` must dispatch on the **runtime**
   type through an interface call, not bind statically to the declared one.

## Steps

1. **`IValidatable` + `RuleWalk` in the SDK, hand-written.** The walk struct owns the trace, the
   settings, the issue list and the context; `RuleWalk.Descend(object)` is the one virtual hop.
   No generator yet - write it, and port `RuleAnalyzer` to call it reflectively, so the new seam is
   proven against the existing tests before any code is generated.
2. **Emit `Validate` for `[RuleContainer]` types**, gated the way `ModelGenerator` gates itself: a
   type that is `[RuleContainer]` but not `partial`, or carries a rule the generator cannot express,
   is a **compile error naming the member** - never a silent skip.
3. **`RuleAnalyzer` prefers the generated path**, falling back to reflection for any type without
   one. That fallback is what makes the migration incremental and is also the thing to delete last.
4. **Transitive pruning, generated.** `entry.Walkable` answers "could a container be under this
   property"; the generator can additionally answer "does this subtree contain any rule at all" as a
   `const bool` per type and omit the descent entirely.
   **THE SIZE CLAIM THAT USED TO BE HERE WAS WRONG, AND MEASURING IT IS WHAT SHOWED THAT**: it said
   "the second order-of-magnitude", and named transforms and keyframe payloads as branches carrying
   no rules. They carry rules - `Keyframe.Frame` is `[RuleLevelFrame]`, `Keyframe.Ease` is
   `[RuleEnumValid]`, and every value model is range-checked. Of 200 `[RuleContainer]` types exactly
   **8** carry no rule anywhere, and all 8 are leaves, so there is no subtree to prune. Keep the
   step - it is correct and nearly free once the generator exists - but expect nothing from it.

5. **Delete the runtime type checks.** `rule.IsValidType(property)` carries
   `// TODO move to Roslyn Analyzer, this must not be in runtime` and throws `ArgumentException`
   mid-walk. Once the generator emits the call sites it validates them at compile time, and both the
   check and the pooled-buffer `finally` that exists to survive its throw can go.
6. **Reorder the cheap guard** - `settings.Reports(rule.Group)` before `rule.IsValidType`, not after.
   Retired by step 5; worth doing first because it is one line.

## Acceptance

The same standard the serialization generators were held to: **the output must not change.**
`ValidationFacade.Validate` over the corpus (volcano, weathergirl, smoke) must produce the same
issues, in the same order, with the same `RulePath` traces, before and after. That comparison is the
test, and it is worth writing before step 1 - it is what makes every later step safe.

Timing is reported from the corpus, never from a microbenchmark: this repository has already been
burned by sizing an optimization from one call timed in isolation.

## Not in scope

- **Parallelising the walk.** Independent per root object, and an obvious 4-6x on top - but it
  changes issue order, which `RuleFixer` depends on, so it needs a deterministic merge sort
  afterwards. Worth doing, separately, after the generated walk lands and the order is pinned by the
  acceptance test above.
- **Incremental validation** (re-analyse only repaired subtrees instead of the whole level after
  every `FixUntilStable` pass). The larger win for the editor, and a different design question.
