# Boot profiling on Android

`boot_trace.py` measures the boot of a Debug build on a phone connected over `adb`. Why `atrace` and
not the Unity Profiler, and how to read the result: `Docs/PROFILING.md`, "The boot on Android". The
numbers it has produced: `Docs/Issues/BOOT_TIME_HISTORY.md`.

```
python Helpers/Profiling/boot_trace.py capture Temp/boot --runs 3            # logcat per launch
python Helpers/Profiling/boot_trace.py capture Temp/boot --runs 1 --trace    # plus an atrace
python Helpers/Profiling/boot_trace.py capture Temp/boot --runs 1 --trace --bh=--settings  # launch args
python Helpers/Profiling/boot_trace.py milestones Temp/boot/run1.logcat.txt Temp/boot/run2.logcat.txt
python Helpers/Profiling/boot_trace.py tree Temp/boot/run1.atrace.txt --min-top 40 --min-child 15
python Helpers/Profiling/boot_trace.py under Temp/boot/run1.atrace.txt "UIElements.UpdateRuntimeBindings"
python Helpers/Profiling/boot_trace.py calls Temp/boot/run1.atrace.txt "Update Binding"
```

- `capture` force-stops the game before every launch, so the page cache stays warm: these are repeat
  launches, faster than the first launch after an install.
- A traced launch runs about 1.3x slower than an untraced one; compare sections, not absolutes.
- `milestones` columns are seconds from the app's Zygote line in logcat.
