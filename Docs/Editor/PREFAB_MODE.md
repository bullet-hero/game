# Prefab Mode and flattening, from the editor's side

The editor half of the prefab system. The data model is in
`Assets/Plugins/BulletHeroSDK/Models/Resources/CLAUDE.md`; the operation layer is in
`Assets/Code/GameEditor/Base/CLAUDE.md`.

## `PrefabModeService`

enters/exits **Prefab Mode**: editing a `Prefab` template's content. Doesn't
  build a synthetic `Level` or an isolated undo
  stack — it just repoints `GameData.ActiveObjectScope`/`ActivePrefabId` at the `Prefab`
  (see `Services.Shared`'s `GameData` "Prefab Mode surface" and `GameEditor`'s "Prefab Mode /
  `TargetScope`" section), so every existing operation/view keeps working unmodified. Selection is
  cleared on both `EnterPrefabMode`/`ExitPrefabMode` rather than saved/restored. Nested Prefab Mode
  (editing a nested placement's own template while already inside another Prefab Mode session) isn't
  supported — `CanEnter` refuses to re-enter while already active rather than silently losing the
  outer context.
  **A `PrefabId` is the whole entry condition; a placement is not part of it.** There are two ways
  in — through a placed `PrefabObject` (`InspectorPrefabView`'s "Edit Prefab", `InspectorRectView`'s
  "Open Parent Prefab"), which remembers it as `ActivePlacement` **for labelling only**, and
  `EnterPrefabMode(PrefabId)` straight off the resource list (`LevelPrefabsView`'s per-row "Edit"),
  which leaves `ActivePlacement` null. The second exists because a template referenced by ZERO
  placements is ordinary editable content — Prefab Mode derives its range from
  `Prefab.FrameDuration` and never reads a placement's `Span` — and because a template placed only
  INSIDE another template was otherwise unreachable: its one placement lives in a scope that can be
  opened only by entering Prefab Mode first, which `CanEnter` refuses.
  **Anything reading `ActivePlacement` must therefore null-check it while `IsActive` is true.** Two
  places do: `InspectorPrefabView`'s "am I the one being edited" comparison, and
  `Utils/EditorFrameUtils`, which answers the template's **first frame** rather than the level's
  playhead when there is no placement to convert through — the level's clock means nothing in a
  template's own time, and handing it over dropped created/pasted objects past the template's own
  `FrameDuration`.

## `PrefabFlattenService`

**the only place a placement is flattened from**, and the reason is that
  three surfaces offer it: the inspector's "Flatten Prefab" button, the hierarchy row's context menu
  and the command palette's `cmd_editor_flatten-prefab`. Each asks the same three questions — is this
  a placement the author may flatten, how many objects lose the link, did they confirm — and three
  copies of that answer is three chances for one to offer a flatten `OpLevelObjectPrefabFlatten` then
  refuses. `CanFlatten` excludes a placement that is itself another placement's materialized copy
  (`PrefabMaterializer.TryFindOwningPlacement`), matching the operation's own refusal.
  **The confirmation is not because flattening is destructive** — it deletes nothing, keeps the
  template and is one undo step — **but because it is invisible**: the level looks pixel-identical
  afterwards, so an accidental press is discovered much later, when a template edit stops reaching a
  placement that no longer exists. It goes through the app-wide `DangerousActionView`, which must
  never be `AddChild`ed (see `EditorView`'s own header). A multi-selection is ONE confirmation and
  one `ExecuteForEach` group, which is why the inspector button does not use `ExecuteForAll` like
  every other button on that view.

## `PrefabPackService`

**the only place a selection becomes a template**, and the mirror image of the service above — four
  surfaces offer it: the inspector's "Create Prefab" button (on the base fields, since every object
  type is packable and only what it becomes is a prefab), the hierarchy row's "Create Prefab From
  This", the viewport menu's selection block, and the command palette's `cmd_editor_pack-prefab`,
  bound to Ctrl+G. `CanPack` refuses an object some other placement owns, exactly as `CanFlatten`
  does and for the same reason: the owner's next resync writes it straight back, so packing it
  would leave the level holding both it and the pack.
  **It refuses a selection that would nest too deep BEFORE anything is written**: the placement adds
  one level above every root it swallows, and past `LevelRules.MaxObjectDepth` the materializer
  refuses to materialize at all — by which point the originals are already gone, so the author would
  watch the selection vanish into an empty placement.
  **There is no confirmation**, which is the one place the two services differ in shape. A flatten
  needs one because it is invisible; a pack announces itself in the hierarchy, the inspector and the
  timeline, and is one undo step either way.
  The template is named after the packed object when there is exactly one, and `Prefab` otherwise —
  never through a modal, since renaming already lives in Level Settings' Prefabs tab, which also
  carries a "From Selection" button beside its own Create. The new placement is selected as part of
  the same undo step (`ExecuteAndSelect`), because the objects the author had selected no longer
  exist.
