---
name: roslyn-rebuild
description: Rebuild the SDK's precompiled Roslyn analyzer/generator assembly after editing any .cs under Assets/Plugins/BulletHeroSDK/Roslyn/. Use immediately after such an edit, without asking, and also when a generator's output looks stale, when ModelGenerator or ValidationGenerator changes are not taking effect, or when a compile did not move after a generator change. Unity keeps running the previous .dll while every source file on disk says otherwise.
---

# Rebuilding `BH.SDK.Roslyn`

Analyzers and source generators are a **precompiled `.dll`**. Editing a `.cs` under
`Assets/Plugins/BulletHeroSDK/Roslyn/` changes **NOTHING** until that assembly is rebuilt, and Unity
will go on running the previous one silently.

The asmdef beside the sources (`BH.SDK.Roslyn.Src`) exists so the IDE resolves them and is used by
nothing else. Analyzer scope follows asmdef REFERENCES, not folders, which is why the built artifact
lives in the SDK root rather than next to its sources.

## Run it, without asking

```
EditorApplication.ExecuteMenuItem("Tools/BH.SDK.Roslyn/Build Analyzer")
```

through `execute_code` on the `unity-mcp` server.

It shells out to the `dotnet` Unity ships, copies the result to
`Assets/Plugins/BulletHeroSDK/BH.SDK.Roslyn.dll`, applies the import settings, and triggers a full
recompile. The equivalent by hand is `dotnet build BH.SDK.Roslyn.csproj -c Release` plus the copy out
of `bin~/`, which Unity cannot see.

## Verify it landed

**The console line naming the imported path is the proof.** A compile that did not move is the
symptom of a stale analyzer, not of a correct no-op. Report the run like any other change.

## Scope

This permission covers this menu item and nothing else — not any other menu item, not entering Play
mode, not arbitrary editor mutation.

`Assets/Plugins/BulletHeroSDK/Roslyn/README.md` is the full record: why the artifact lives where it
does, why `Refs/` is installed rather than committed, and which Roslyn version the Editor binds
against.
