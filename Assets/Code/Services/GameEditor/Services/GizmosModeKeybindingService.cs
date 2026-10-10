using System;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Wires the seven gizmo shortcuts (1 = None, 2..7 = Position..Pivot) to GizmosModeService.SetMode.
    /// Polled, so each asks EditorInputRoles.ResolveShortcut (digits typed into a field must not switch it).
    /// </summary>
    public class GizmosModeKeybindingService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly GizmosModeService _gizmosMode;
        private readonly ScreenPanel _panel;

        private readonly CompositeDisposable _disposables = new(7);

        public GizmosModeKeybindingService(KeybindingsService keybindings, GizmosModeService gizmosMode,
            ScreenPanel panel)
        {
            _keybindings = keybindings;
            _gizmosMode = gizmosMode;
            _panel = panel;
        }

        public void Initialize()
        {
            Bind(ShortcutId.GizmoNone, GizmosMode.None);
            Bind(ShortcutId.GizmoPosition, GizmosMode.Position);
            Bind(ShortcutId.GizmoRotation, GizmosMode.Rotation);
            Bind(ShortcutId.GizmoScale, GizmosMode.Scale);
            Bind(ShortcutId.GizmoSize, GizmosMode.Size);
            Bind(ShortcutId.GizmoAnchors, GizmosMode.Anchors);
            Bind(ShortcutId.GizmoPivot, GizmosMode.Pivot);
            Bind(ShortcutId.GizmoHidden, GizmosMode.Hidden);
        }

        public void Dispose() => _disposables.Dispose();

        private void Bind(string shortcutId, GizmosMode mode)
            => _keybindings.On(shortcutId).Subscribe(_ => TrySetMode(mode)).AddTo(_disposables);

        private void TrySetMode(GizmosMode mode)
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.GizmoDigit,
                    UIFocusUtils.IsEditingText(_panel.Root))) return;
            _gizmosMode.SetMode(mode);
        }
    }
}
