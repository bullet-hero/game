---
name: roslyn-rebuild
description: Use immediately after any .cs edit under Assets/Plugins/BH.SDK/Roslyn/, or when ModelGenerator or ValidationGenerator output is stale or a compile did not move after a generator change.
---

# Rebuilding `BH.SDK.Roslyn`

Analyzers and source generators are a **precompiled `.dll`**. Editing a `.cs` under
`Assets/Plugins/BH.SDK/Roslyn/` changes **NOTHING** until that assembly is rebuilt, and Unity
will go on running the previous one silently.

The asmdef beside the sources (`BH.SDK.Roslyn.Src`) exists so the IDE resolves them and is used by
nothing else. Analyzer scope follows asmdef REFERENCES, not folders, which is why the built artifact
lives in the SDK root rather than next to its sources.

## Run it, without asking

```
EditorApplication.ExecuteMenuItem("Tools/BH.SDK.Roslyn/Build Analyzer")
```

through the connected Unity MCP `execute_code` operation. Discover its exposed tool name and
confirm the connected project before use; this is an operation name, not a client-specific invocation.
If unavailable, report this exact menu action for the author to run.

It shells out to the `dotnet` Unity ships, copies the result to
`Assets/Plugins/BH.SDK/BH.SDK.Roslyn.dll`, applies the import settings, and triggers a full
recompile. The equivalent by hand is `dotnet build BH.SDK.Roslyn.csproj -c Release` plus the copy out
of `bin~/`, which Unity cannot see.

## Verify it landed

**The console line naming the imported path is the proof.** A compile that did not move is the
symptom of a stale analyzer, not of a correct no-op. Report the run like any other change.

## Scope

This permission covers this menu item and nothing else - not any other menu item, not entering Play
mode, not arbitrary editor mutation.

`Assets/Plugins/BH.SDK/Roslyn/README.md` is the full record: why the artifact lives where it
does, why `Refs/` is installed rather than committed, and which Roslyn version the Editor binds
against.
