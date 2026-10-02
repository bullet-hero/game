# CLAUDE.md - Assets/Code/Services/GameEditor/Views

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## The brief line (`Views/Brief/`)

The header line at the top of each of the six inspector tabs. It was four hand-formatted strings in
four views (`id=12, pid=0`, `AudioId=3`, `N objects selected`) - a debug readout, in English
literals, absent from two tabs; it is one formatter now, and the three rules it follows are written
on `BriefInfoFormatter` itself.

- **Keys, never text.** `BriefInfoFormatter` is pure - models in, a `BriefLine` of localization keys
  and literals out, no `ILocalizedText`, no Unity, no registries. `BriefInfoView` is the only half
  that resolves, so a language change re-renders the line already on screen and
  `BriefInfoFormatterTests` asserts which PARTS a selection produces rather than a translation.
- **A part is a KEY or a LITERAL, and the distinction is not cosmetic.** A sentence is translated; an
  identifier the author reads as a token is not. The object TYPE is a literal for a specific reason:
  the same five words the type dropdown two rows below lists as its `choices`, which are authored in
  markup and bound to nothing - translating one half of that pair would be worse than translating
  neither. `KeyTrack` is a literal for the cheaper reason that it has dozens of members.
- **An id slot first, wherever an id is worth reading at a glance.** It is the one thing the fields
  below never show and what a bug report is written in. The `pid=` that used to sit beside it is
  gone - the Parent button one row down is that answer. A beat segment's slot is `start=`, because a
  segment IS its start frame everywhere in this project. **Prefab Mode has no slot at all**: a
  `PrefabId` is a 36-character GUID shown in a read-only, selectable field one row below, and a
  header line is for reading at a glance while a GUID is for copying.
- **The status line is where silent failures surface**, and every one of them is legal authored data
  behaving as designed: an object outside its parent's span (`FrameSpanFitMath.TryResolve` false)
  renders nowhere and reports nothing, an inactive ancestor hides a subtree whose own Active toggle
  is ticked (`Core`'s `ActiveMath.IsAncestryActive` - the object's OWN flag is deliberately not
  reported, since the toggle two rows below already shows it), an `EffectId` or an audio clip that
  does not resolve looks exactly like one that did. Warning for the first two, error for the last
  two.
- **It is a SECOND LABEL (`brief-status`), not rich text inside the first.** Its colour is a
  `--color-*` token and a `<color=…>` tag cannot read one; `.warning1`/`.error1` in the shared sheet
  carry it and the view swaps between them. A second label also lets a sentence wrap.
- **The `?` beside it is `hint-btn--field` and the row carries no `.editor-tool-row*` class.** That
  pair IS the sizing fix: `--fill` takes its height from the row, so the same button was 73px on two
  tabs, 58 on a third and 42 on the fourth, beside a 30px line of text. 54px is the rung every
  Foldout header's `?` in the same panel already sits on.

## Views/

top-level `ViewParent`/`View` screens registered via `RegisterView` (managed -
  visibility lifecycle owned by `ViewManager`/parent `AddChild`). `EditorView` is the main HUD;
  `EditorSettingsView`/`LevelSettingsView` are full-screen overlays (level browser, level
  metadata/resources).
