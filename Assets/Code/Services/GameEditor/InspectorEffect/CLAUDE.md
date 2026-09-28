# CLAUDE.md - Assets/Code/Services/GameEditor/InspectorEffect

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## InspectorEffect/

a third right-panel tab-root, alongside `Inspector/`/`InspectorKey/`, not
  mentioned by the older two-tab framing below. `InspectorEffectView` (registered
  `RegisterViewUnmanaged<InspectorEffectView>(root, "inspector-effect-tab")`) binds directly off
  `SelectionService` (not routed through `InspectorView`), only when the selection resolves to an
  `EffectObject`. Unlike `InspectorKeyView`'s exactly-one-active-track routing, every group here is
  simultaneously visible as its own `Foldout`: `InspectorEffect/Groups/InspectorEffectConfigView`/
  `CoreView`/`ForcesView`/`ShapeView`/`AngleView`/`ScaleView`/`ColorView` (one per `EffectData` field
  group). `InspectorEffectColorView` swaps visible fields by `EffectColorType` dropdown, opens the
  shared modal `GradientEditorView` for gradient types, and is reused by `EffectEditorView`
  (`ViewsUnmanaged/Resources/`) in a "draft" mode via an extra `EffectData draft` param to `Bind`.
  **Every field carries a `?` and a reset, and every group carries the same pair in its header**
  (`Utils/InspectorRowActions`, shared with the audio inspector). Three things about it are decisions:
  - **A reset goes through the group's OWN commit path**, never through `LevelEditor` directly - so
    draft mode, the per-`EffectId` fan-out and the undo entry are whatever a typed edit already had.
    The two bespoke operations are the exceptions and say so where they are: `StopLocalFrame` needs
    `Level.Settings.Framerate` and `TextureResourceId` carries the UV, so neither has an `ApplyTo`
    and each repeats its own two branches.
  - **What a group reset costs in undo steps is ONE**, whichever half of the tab it is in. The four
    polymorphic groups get it free (`OpLevelObjectEffectShape`/`Angle`/`Scale`/`Color` carry the
    whole value), and `Config`/`Core`/`Forces` buy it with `Utils/GroupBuilder` over their per-field
    operations. It puts the **type** back too, which is what makes it the group's reset rather than
    "all of its fields" - and that discards the sub-object, a curve's keys and a random pair with it.
  - **A reused slot's default and hint follow `_currentType`, decided in `UpdateLabels`** - Shape's
    first row is a circle's radius, a cone's top radius or a torus' minor radius, and Scale's A row
    is a size or a speed window. Label, hint key and default are written in that one place so they
    cannot describe three different fields; `InspectorRowActions.AttachTo` hands the `?` back for
    exactly this.
  **The whole tab's markup exists TWICE** - `EditorScreen.uxml`'s `inspector-effect-tab` and
  `LevelSettingsScreen.uxml`'s `effect-editor-view` - with identical element names, because
  `EffectEditorView` hands the same seven classes its own root. Anything authored for one is
  authored for both, the seven `effect-<group>-actions` rows included, and the window hint key is
  deliberately the same string in both files: one group, one article.

- **The Effect tab fans out over distinct `EffectId`s, not over objects.**
  `OpLevelObjectEffectXxx` is keyed by `EffectId` and already reaches every `EffectObject` pointing
  at it, so five selected objects sharing one preset is ONE operation. Only
  `OpLevelObjectEffectId` (which preset an object points at) is per-object. Two different presets
  disagree about all of their fields at once, so the marker there is one class on the tab's own
  root rather than a per-field dash.
