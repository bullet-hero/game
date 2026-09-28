# Android graphics API

> **Status:** built and verified on a device, 2026-09-29. The GLES fallback has an announced end -
> see "Entities Graphics is leaving GLES".

The Android player is built with **Vulkan first and OpenGLES3 as the fallback** (Player Settings,
Auto Graphics API off). A device takes Vulkan whenever it has a working driver; GLES is reached only by
a device without one, or one on Unity's own Vulkan device filter. `Assets/Plugins/Android/AndroidManifest.xml`
declares **no** graphics `uses-feature`: Unity declares the GLES floor for that list itself, and a
required `android.hardware.vulkan.version` would hide the build from exactly the devices the fallback
exists for.

**The GLES floor is 3.1, and it is Unity's, not ours.** Since Unity 6.6 the engine requires GLES 3.1
on Android and the `Require ES3.1` setting is gone: `PlayerSettings.openGLRequireES31` reads `true`
while `ProjectSettings.asset` still carries `openGLRequireES31: 0`, a dead field.

## Where the black screen came from

From gv 0.16.0 until 2026-09-29 the player was Vulkan-only, with the Vulkan requirement declared in
the manifest (added 2026-09-23). The black screen that requirement closed was **a Vulkan-only build
reaching a device with no Vulkan driver**: with no feature declared, Google Play listed the build as
"OpenGL ES 0.0+" and offered it everywhere. GLES was never in that build, so the black screen says
nothing about GLES.

The price of the fix was that every device without Vulkan could no longer install the game, which is
what testers ran into and what reopened this.

## Hypotheses ruled out by measurement - do not re-test these

**Scope:** Xiaomi 2209116AG (Adreno, driver `libGLESv2_adreno.so`), Android 13 / API 33, a release
build of gv 1.0.0 with IL2CPP, Unity 6000.6.0f1, URP 17.6 with Render Graph, 2026-09-29.

- **"The game renders a black screen on GLES."** A misreading of the gv 0.16.0 changelog line, which
  describes a Vulkan-only build on a Vulkan-less device. A build with OpenGLES3 as its ONLY graphics
  API played the menu, levels with effects, the editor and the sandbox with no defect. The log shows
  nothing GLES-specific beyond what a Vulkan run also prints.
- **A Vulkan-first build launched with `-e unity "-force-gles"` is a GLES test.** It is not accepted as
  one; the GLES3-only build above is the test that counts.

## Development builds do not run on GLES

**Patch And Run** on a Development build with the GLES backend does not work at all - it breaks the
build. The author tests under Vulkan, so this costs nothing day to day; it matters only if a GLES
defect ever needs a development build to chase, in which case build a full APK instead of patching.

## Entities Graphics is leaving GLES

The Player Settings inspector (Unity 6000.6) warns under the OpenGLES3 entry: "Support for OpenGL ES
for Entities Graphics is deprecated, and will be removed in a future version of Entities Graphics."
That is the 6000.5.0b3 release note (2026-04-09), which adds that the graphics API itself stays a valid
choice. **No removal version is announced** as of 2026-09-29.

Entities Graphics draws every piece of level content here, so the day it drops GLES, a GLES device
has nothing to draw: the fallback has to leave the API list on that Unity upgrade, and the Vulkan
requirement has to return to the manifest with it - or the black screen above comes back exactly as
it was. Check the Entities Graphics changelog on every Unity upgrade.

Unity's own direction points the same way: 6.6 dropped GLES 3.0, and the same announcement
(discussions.unity.com, "Increasing the OpenGLES minimum spec in Unity 6.6", 2026-05-07) says GLES 3.1
is being evaluated for removal next, recommends Vulkan natively, and notes that some newer devices
ship no native GLES driver at all and run GLES through ANGLE over Vulkan.

## Not verified

- A GLES device without compute. Unity 6.6 requires 3.1, which has compute, so VFX Graph should run;
  the code has no VFX capability check, so a driver that exposes compute badly is untested.
