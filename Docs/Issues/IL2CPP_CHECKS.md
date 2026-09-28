# IL2CPP runtime checks

> **Status:** built and shipped; recorded 2026-09-09. Reference for what is exempt and why. Only
> IL2CPP reads any of it, so no test can prove it did anything.

What is exempt from il2cpp's null and array-bounds checks, why those types and not others, and why
the attribute is the project's own. Only IL2CPP reads any of this - a Mono player, the Editor and
every EditMode test run behave exactly as they did, which is also why no test can prove the change
did anything.

## `BH_NO_CHECKS` is the switch, and it is a Release-only symbol

Every `[Il2CppSetOption]` in the project sits inside `#if BH_NO_CHECKS`, written with fully qualified
names and no `using` - the shape every `[BurstCompile]` already has behind `BH_USE_BURST`, down to
the `using` being omitted so it does not read as unused on every build that leaves the symbol out.

The symbol is written by the `*_Release` build profiles and by nothing else:
`BuildProfileGeneratorScriptable.NoChecksDefine` beside `BurstDefine`, added to the profile's defines
by `BuildProfileGenerator.Defines` under the same `variant == Release` test, and pinned by
`Services.Shared.Tests`' `BuildProfileAuditTests.ReleaseDropsRuntimeChecks_AndDebugKeepsThem`. It is
**absent from Player Settings on purpose**, exactly as the Burst symbol is, so the Editor and every
test session keep the checks.

**Why it is reversible by variant rather than permanent.** A crash that only happens with the checks
off is reproduced by building the same platform-channel pair as Debug - the checks come back, the bad
index throws where it happened instead of corrupting something that fails three frames later, and no
source file moved. A permanent attribute would make that a source edit across dozens of files.

The type declaration itself (`Assets/Code/Shared/Utils/Il2CppSetOptionAttribute.cs`) is compiled
unconditionally, so the symbol can be defined by hand for one session without anything else changing.

## The attribute is ours, deliberately

`Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute` exists in `UnityEngine.CoreModule` and is
declared **`internal`** there, so user code cannot see it - the first attempt at this compiled to
four errors per file ("Cannot access internal class"). Unity ships the source instead, at
`<Editor>/Data/il2cpp/Il2CppSetOptionAttribute.cs`, because il2cpp resolves the attribute by its full
metadata name and never by an assembly reference. `Assets/Code/Shared/Utils/Il2CppSetOptionAttribute.cs`
is that copy, `public`, under the exact namespace, reaching Core / GamePlayer / Services through
`Shared`. If a future Unity makes its own copy public the two collide (CS0433) and the fix is to
delete our file.

`BH.SDK` is `noEngineReferences` and does not reference `Shared`, so it is **not covered**. Giving it
its own copy is possible but the copy must be `internal` - two public types under one name are
ambiguous in `Shared` and `Core`, which see both.

## What is marked

`NullChecks` **and** `ArrayBoundsChecks` off, per type:

- `Shared/Collections/` - all thirteen. `NativeSortedList` and `NativeListedHashMap` are the two that
  matter (67 and 52 consuming files, read per object per frame); `CircularBuffer`,
  `PagedBufferManaged` and `PagedSlotView` are the ones holding real `T[]`.
- `Shared/Primitives/` - `BitMask64`, `FixedBitArray8/16/32/64`, `SegmentHandle`.
- `Shared` - `BHMath`, `Extensions/MathExtensions`, and `Utils/`' `HashRandom`, `CurveMath`,
  `TriangleUtils`, `FrameUtils`, `ColorUtils`, `UnsafeUtils`.
- `Core/Utils/` - the thirteen pure resolvers (`Easings`, `LayerMath`, `CameraMath`, `ActiveMath`,
  `FrameSpanFitMath`, `CheckpointMath`, `FrameDurationMath`, `HierarchyMath`, `ObjectSplitMath`,
  `ObjectSubtreeUtils`, `UIMath`, `OrientationMath`, `ShapeMeshUtils`) plus `Models/CheckpointRamp`.
- `GamePlayer/Utils/` - `FrameMath`, `LevelPlayerMath`, `PostProcessingMath`, `CollisionUtils`,
  `AudioMath`, `EffectMath`, `RenderScaleUtils`; `GamePlayer/Models/`' `AABB2D`, `ShapeIndexSpace`,
  `ShapeBatchOrder`, `FrameCapacities`; the bots' `ReflexMath` and `WarmMath`.

`NullChecks` alone, `ArrayBoundsChecks` left on: `GamePlayer/Providers/`' five per-frame providers
(`Effects`, `Audio`, `Texts`, `Shapes`, `PostProcessing`).

**The criterion is coverage plus ownership of the data.** Every type above is exercised by its own
fixture, and none of them reads a byte the game did not produce - which is the second half of the
rule and the one that decides the exclusions below.

## What is deliberately not marked

- **Anything that parses a file a player supplied**: `Core/Utils/ImageHeaderReader`, `TextureDecoder`,
  the SDK's `LevelPackageReader`, the blob reader, `PgpSymmetricService`, all of
  `Interop/AfterBeat/Import`. A bounds check there is the only thing that turns a corrupt level into
  an exception rather than into a wild write. Tests do not license removing it - the input is not
  ours.
- **Every `[BurstCompile]` job.** In a release build Burst compiles them natively and the il2cpp
  bodies are not what runs; Burst has its own safety checks off in a player anyway. Marking them
  would read as a decision and mean nothing.
- **`Shared/Spatial/` and `Primitives/long2,3,4` + `ulong2,3,4`.** Tested, and reachable from nothing
  at runtime - 13k lines whose only non-test reference is a comment in `FixedBitArrayDrawer`.
- **`Shared/FastNoise`.** No tests, and referenced only from `Assets/Code/Test/`.
- **Editor-side UI** (`Services/GameEditor/Timelines`, `Inspector*`): cold, and the risk does not
  buy anything.

## Two facts that bound the payoff

- **`ArrayBoundsChecks` does nothing for `Native*` containers.** il2cpp emits the check on `ldelem`/
  `stelem` over managed arrays only, and Unity's collections resolve through `UnsafeUtility` with
  `ENABLE_UNITY_COLLECTIONS_CHECKS` already off in a player. So the option pays exactly where a real
  `T[]` is indexed in a loop, which in this codebase is a handful of types.
- `DivideByZeroChecks` is off globally by default and nothing here turns it on.
