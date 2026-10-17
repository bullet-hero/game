# Boot: build the bindings' property bags on a worker

## Goal

The reflected property bags that UI Toolkit's `LocalizedString` bindings need are built on a worker
thread while the first scene loads, so the first frame no longer builds them on the main thread.

## Context

### What the first frame pays for

Measured 2026-10-17 on a Xiaomi 2209116AG (Adreno 618, Android 13), `ANDROID_FREE_Debug`, repeat
launches, one traced with `atrace` (numbers and method: `Docs/Issues/BOOT_TIME_HISTORY.md`, "Inside
the first frame"; tool: `Helpers/Profiling/boot_trace.py`). Untraced, the scene is loaded at 3.21 s
and the first frame renders at 5.25 s. Inside that frame, traced:

- `UIElements.UpdateRuntimeBindings` 1366 ms, of which `Update Binding` 823 ms over 361 calls.
- **The median `Update Binding` call is 0.06 ms. Nine calls of 61-110 ms, each with 9-15k
  allocations, are 800 ms of the 823.**

Those nine are `Unity.Properties` building a `ReflectedPropertyBag<T>` the first time a binding
writes into an element of type `T`: Localization's binding writes through
`ConverterGroups.TrySetValueGlobal`, which visits the element's property bag, and every UI Toolkit
element type's bag is a reflected one (checked in the Editor: `PropertyBag.GetPropertyBag(typeof(Button))`
is a `ReflectedPropertyBag`1`, and so are `Label`, `DropdownField`, `Toggle`, `IntegerField`,
`FloatField`, `Slider`, `Foldout`, `TextField` and the rest). A bag is built once per type per
session; the bindings under `Root.uxml` write into 10 types, the menu adds `TextField`.

### Why a worker, and why exactly one

- Measured in the Editor: `PropertyBag.GetPropertyBag(Type)` builds a bag on a `Task.Run` thread
  (17-22 ms per type under Mono) and the main thread then gets the same bag.
- `Unity.Properties.Internal.PropertyBagStore` keeps the bags in a `ConcurrentDictionary`, but its
  `s_RegisteredTypes` is a plain `List<Type>` that every new bag is added to. **Two threads creating
  bags at once can corrupt it.** So: one worker, building the types one after another, and the main
  thread waits for it before it can create a bag itself - before the panel's tree is cloned.
- The window the worker overlaps: it starts at `RuntimeInitializeLoadType.AfterAssembliesLoaded`
  and must be done by `RootScope.BuildWhenPanelReady`. On the repeat launches that is at least the
  scene load (2.57 → 3.21 s untraced) and, if `AfterAssembliesLoaded` runs before graphics init,
  also that (1.85 → 2.57 s). Which of the two it is has not been measured; step 6's log line says.
- In the Editor the bags are built inline instead: the Editor's own UI creates bags on the main
  thread at any time, so a worker there would be a second writer. The Editor has most of these bags
  already, so the inline build costs next to nothing.

### What must not break

- **The boot never dies on this.** A type whose bag fails to build is logged once and skipped; the
  binding then builds it on the main thread exactly as today.
- **Nothing else changes order.** The join is the first statement of
  `RootScope.BuildWhenPanelReady`, before `OverlayUIPanelService` and the panel, so the
  `Docs/Architecture/COMPOSITION.md` order after it is untouched.
- `Rule 11`: no format change. `Rule 5`: no new asmdef (`Services.Root` already sees
  `UnityEngine.UIElements`, `Unity.Properties` (an engine module) and `BH.Services.Shared`).

## Files

Created:
- `Assets/Code/Services/Root/Utils/BindingPropertyBags.cs`
- `Assets/Code/Services/Root/Tests/BindingPropertyBagsTests.cs`

Modified:
- `Assets/Code/Services/Root/RootScope.cs` (one line in `BuildWhenPanelReady`)
- `Docs/Issues/BOOT_TIME_HISTORY.md`, `Docs/Architecture/COMPOSITION.md`,
  `Assets/Code/Services/Root/Utils/CLAUDE.md`

## Steps

### 1. Baseline on the phone

With the phone connected (`adb devices` lists it) and the CURRENT Debug build installed:

```
python Helpers/Profiling/boot_trace.py capture Temp/boot-before --runs 3
python Helpers/Profiling/boot_trace.py capture Temp/boot-before-trace --runs 1 --trace
python Helpers/Profiling/boot_trace.py milestones Temp/boot-before/run1.logcat.txt Temp/boot-before/run2.logcat.txt Temp/boot-before/run3.logcat.txt
python Helpers/Profiling/boot_trace.py calls Temp/boot-before-trace/run1.atrace.txt "Update Binding"
```

Record the three `first render` and `menu` values and the `calls` line. Expected shape: menu near
7.0-7.3 s; `Update Binding` with a median under 0.1 ms and about nine calls over 50 ms. If no phone
is connected, this step is the author's; do not skip it, ask.

### 2. `BindingPropertyBags`

`Assets/Code/Services/Root/Utils/BindingPropertyBags.cs`, namespace `BH.Services.Root.Utils`:

```csharp
using System;
using System.Diagnostics;
using System.Threading;
using BH.Services.Shared.Elements;
using BH.Shared.Logging;
using Unity.Properties;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Utils
{
    // A binding's first write into an element TYPE builds that type's reflected property bag - ~90 ms each
    // on a phone, inside the first frame. One worker, because PropertyBagStore.s_RegisteredTypes is a
    // plain List. Docs/Issues/BOOT_TIME_HISTORY.md

    /// <summary> Builds the property bags of the boot's bound element types off the main thread. </summary>
    public static class BindingPropertyBags
    {
        /// <summary> Every element type a UXML <c>LocalizedString</c> binding writes into on the way to the
        /// first menu screen. <c>BindingPropertyBagsTests</c> keeps the list complete. </summary>
        public static readonly Type[] BootTypes =
        {
            typeof(Button), typeof(Label), typeof(DropdownField), typeof(Toggle), typeof(IntegerField),
            typeof(FloatField), typeof(Slider), typeof(Foldout), typeof(Tab), typeof(TextField),
            typeof(HintTooltipButton)
        };

        private static Thread _worker;
        private static long _startedAt;
        private static long _finishedAt;
        private static int _built;
        private static string _failure;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Begin()
        {
            _startedAt = Stopwatch.GetTimestamp();

#if UNITY_EDITOR
            // The Editor's own UI writes bags on the main thread at any moment: no second writer there.
            Build();
#else
            _worker = new Thread(Build) { IsBackground = true, Name = "BH property bags" };
            _worker.Start();
#endif
        }

        internal static void Build()
        {
            _built = 0;
            _failure = null;

            foreach (var type in BootTypes)
            {
                try
                {
                    PropertyBag.GetPropertyBag(type);
                    _built++;
                }
                catch (Exception exception)
                {
                    _failure ??= $"{type.Name}: {exception.Message}";
                }
            }

            _finishedAt = Stopwatch.GetTimestamp();
        }

        /// <summary> Waits for the worker. Call before anything on the main thread can create a property
        /// bag - before the panel's tree is cloned. Logs the timings once per run. </summary>
        public static void Complete()
        {
            if (_startedAt == 0) return;

            var joinAt = Stopwatch.GetTimestamp();
            _worker?.Join();
            _worker = null;
            var joinedAt = Stopwatch.GetTimestamp();

            BHLogger.Log($"Property bags: {_built}/{BootTypes.Length} types in {Ms(_startedAt, _finishedAt)} ms, " +
                         $"started {Ms(_startedAt, joinAt)} ms before the panel, main thread waited " +
                         $"{Ms(joinAt, joinedAt)} ms", null, nameof(BindingPropertyBags));
            if (_failure != null)
                BHLogger.LogWarning($"A property bag did not build ahead of the panel ({_failure}); its first " +
                                    "binding builds it instead.", null, nameof(BindingPropertyBags));

            _startedAt = 0;
        }

        private static long Ms(long from, long to) => (to - from) * 1000 / Stopwatch.Frequency;
    }
}
```

Adjust only what does not compile (check the exact `BHLogger.Log`/`LogWarning` non-generic
overloads in `Assets/Code/Shared/Logging/BHLogger.cs`, line ~122, and that `UnityEngine.UIElements.Tab`
resolves). Do not add a `ProfilerMarker`: a plain managed thread is not registered with the
profiler, and the log line is the measurement.

### 3. Join it

In `Assets/Code/Services/Root/RootScope.cs`, `BuildWhenPanelReady`, as its first statement (before
`_overlayPanel = new OverlayUIPanelService(...)`):

```csharp
            // Before the tree is cloned: the panel is the first main-thread writer of property bags.
            BindingPropertyBags.Complete();
```

### 4. Tests

`Assets/Code/Services/Root/Tests/BindingPropertyBagsTests.cs`, namespace `BH.Services.Root.Tests`,
each test with the three attributes (`.claude/rules/tests.md`):

- `BootTypes_CoverEveryElementABootBindingWritesInto` - **`Hard`** (reads files). Read, as text,
  `Assets/UI Toolkit/UXML/Root.uxml`, `Assets/UI Toolkit/UXML/MenuRoot.uxml` and every `.uxml` under
  `Assets/UI Toolkit/UXML/Root/` and `Assets/UI Toolkit/UXML/Menu/`, and follow every
  `<ui:Template ... src="project://database/<path>?...">` (URL-decode the path, `%20` → space) to the
  template file, recursively, each file once. In each file, walk the tags in order: remember the last
  opened element tag that is not `Bindings`, `Style`, `ui:Template`, `ui:UXML`, `engine:UXML` or
  `ui:Instance`; every `<UnityEngine.Localization.LocalizedString` belongs to that element. Map the
  tag to a type: `ui:X` / `engine:X` → `typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements." + X)`,
  anything else → the type of that full name in `AppDomain.CurrentDomain.GetAssemblies()`. Assert
  the set is not empty (a parse that finds nothing must fail), every type resolved, and every type
  is in `BindingPropertyBags.BootTypes`; the failure message names each missing type and one file
  it is bound in. `SettingsTabLayoutTests` is the pattern for reading UXML as text through
  `Application.dataPath`.
- `BootTypes_AreDistinctVisualElements` - `VeryEasy`: no duplicate, every entry assignable to
  `VisualElement`.
- `Build_GivesEveryBootTypeAPropertyBag` - `Easy`: call `BindingPropertyBags.Build()` (internal;
  `Services.Root` has `InternalsVisibleTo("Services.Root.Tests")`), then
  `Assert.IsNotNull(PropertyBag.GetPropertyBag(type))` for each.

Expected today: the first test finds exactly the 11 types already in the list (10 under `Root.uxml`,
`TextField` from a template `MenuRoot.uxml` instances). If it finds a type the list lacks, add it
to `BootTypes` - that is the test doing its job, not a plan error.

### 5. Compile and run

`refresh_unity`, wait for the domain reload, check `Library/Bee/tundra.log.json` on an empty console
with `total: 0`; grep the two edited `.cs` files for the new lines (a Rider hook can revert an edit).
Then, per `Docs/TESTING.md`: **Pinpoint** `BH.Services.Root.Tests.BindingPropertyBagsTests`, then
**Pinpoint assemblies** `Services.Root.Tests`. Report the numbers as returned.

Editor Play mode (the author's unless granted): the console shows one
`[BindingPropertyBags]: Property bags: 11/11 types in ... ms, ... waited 0 ms` line before
`[RootEntryPoint]: gv ...`, and the menu comes up as before.

### 6. After, on the phone (a new Debug build: the author's)

The author builds `ANDROID_FREE_Debug` from the new tree and installs it. Then the step 1 commands
again, into `Temp/boot-after` and `Temp/boot-after-trace`, plus:

```
python Helpers/Profiling/boot_trace.py under Temp/boot-after-trace/run1.atrace.txt "UIElements.UpdateRuntimeBindings"
```

and the `Property bags:` line from `Temp/boot-after/run1.logcat.txt`.

Expected:
- `calls "Update Binding"`: no call over 10 ms in the first frame.
- `under`: `Update Binding` in the first frame under 60 ms (was 823).
- milestones: `first render` minus `scene` smaller than step 1's by at least 0.4 s untraced.
- the log line: `11/11 types`, `main thread waited` under 100 ms.

**Stop conditions** (report, do not work around):
- `main thread waited` over 300 ms: the worker starts too late or runs too slow for the window. Report
  the line's three numbers; moving the hook earlier is a design change.
- Heavy `Update Binding` calls are still there: the cost is not the bags of these types. Report the
  `calls` line; do not add types blindly.
- Any crash or `ExecutionEngineException` on the device that involves `Unity.Properties` or the
  `BH property bags` thread.

### 7. Record and document

- `Docs/Issues/BOOT_TIME_HISTORY.md`: a "Warm-up" row set in "Measurements" with step 1 and step 6
  side by side (the same three milestones and the `calls` line), and the `Property bags:` line. Move
  "The reflected property bags" out of "Open", as done, with the measured gain.
- `Docs/Architecture/COMPOSITION.md`, the paragraph "`RootScope.Awake` builds the panel...": one
  sentence - the first thing `BuildWhenPanelReady` does is wait for `BindingPropertyBags`, the worker
  that built the bound element types' property bags during the scene load, and why it must come
  before the tree is cloned (one writer).
- `Assets/Code/Services/Root/Utils/CLAUDE.md`: one invariant line - `BindingPropertyBags.BootTypes`
  is every element type a boot UXML binding writes into (pinned by `BindingPropertyBagsTests`), and
  nothing on the main thread may create a property bag before `Complete()`.

## Verification

| Check | Expected |
|---|---|
| Step 4-5 tests | Pinpoint and Pinpoint assemblies pass, numbers reported as returned |
| Step 5 Editor | one `Property bags: 11/11` line, menu unchanged |
| Step 6 `calls "Update Binding"` | no first-frame call over 10 ms |
| Step 6 milestones | `first render - scene` down at least 0.4 s against step 1 |
| Step 6 log | `main thread waited` under 100 ms |

## Out of scope

- **`SettingsScreen` attached in the first frame** (request processing and styles of 694 elements):
  `Docs/Plans/BOOT_SETTINGS_DETACH_PLAN.md`, which waits for this plan's numbers.
- Types bound only in screens the boot does not open (`EditorRoot.uxml`'s
  `BH.Services.GameEditor.UI.DragScaledIntegerField`, which `Services.Root` cannot reference): those
  screens open behind the loading screen.
- The two localization bundles loaded synchronously by the first binding (254 ms traced).
- The OS fallback font list (195 `FontAsset`s, 230 ms traced), UniText's first-use init in
  `RootScope.Build`, IL2CPP init. All listed under "Open" in `BOOT_TIME_HISTORY.md`.
- Any code-generated property bag (`[GeneratePropertyBag]`): UI Toolkit's own element types cannot
  be annotated from here.
