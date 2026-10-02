# CLAUDE.md - Assets/Code/Services/GameEditor/Settings

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## Settings/

`EditorSettings` (the big one - UI/timeline/keyframe-inspector/world/collider/
  selector/gizmo tuning, almost everything else in this folder reads from it; gizmo-specific entries
  are `GizmosOverlayService.Config` snap steps, `GizmosInputService.HitTestConfig` margins; the
  gizmo's drawn size is the author's `UserSettings.GameEditor.Gizmos.Scale`, not a setting here) and
  `CameraDragViewportSettings` (pan/zoom input tuning for `EditorInputCameraView`).
