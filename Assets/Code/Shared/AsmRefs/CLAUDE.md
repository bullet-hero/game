# CLAUDE.md — Assets/Code/Shared/AsmRefs

Read `Assets/Code/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `AsmRefs/`

A trick folder, not a normal part of this asmdef: `AsmRefs/Unity.Collections/` holds a
`Unity.Collections.asmref` (pointing at Unity's own `Unity.Collections` assembly GUID) plus
`UnsafeCollectionsExtensions.cs` (namespace `Shared.Unity.Collections`, deliberately **not**
`BH.Shared`). An `.asmref` physically compiles that one file *into* `Unity.Collections` itself rather
than into `Shared` — done specifically so `GetUnsafeRefValue<TKey,TValue>` can reach `internal` fields
(`NativeHashMap.m_Data`/`UnsafeHashMap.m_Data`) that aren't reachable even via
`InternalsVisibleTo`. Don't move this file into a normal `Shared` folder — it would stop compiling.
