using System;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Wires KeybindingsService.Digit1..7 to GizmosModeService.SetMode - matches the 7 gizmos-*
    /// toolbar buttons in EditorView 1:1 (1 = gizmos-selection/None, 2..7 = Position/Rotation/
    /// Scale/Size/Anchors/Pivot). Raw InputSystem actions fire regardless of UI Toolkit focus, so
    /// every handler asks EditorInputRoles.ResolveShortcut the same way DeleteSelectionService does
    /// for Delete - without that guard, typing "1".."7" into any text/number field would also switch
    /// the active gizmo.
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
            _keybindings.SubscribeDigit1(_ => TrySetMode(GizmosMode.None)).AddTo(_disposables);
            _keybindings.SubscribeDigit2(_ => TrySetMode(GizmosMode.Position)).AddTo(_disposables);
            _keybindings.SubscribeDigit3(_ => TrySetMode(GizmosMode.Rotation)).AddTo(_disposables);
            _keybindings.SubscribeDigit4(_ => TrySetMode(GizmosMode.Scale)).AddTo(_disposables);
            _keybindings.SubscribeDigit5(_ => TrySetMode(GizmosMode.Size)).AddTo(_disposables);
            _keybindings.SubscribeDigit6(_ => TrySetMode(GizmosMode.Anchors)).AddTo(_disposables);
            _keybindings.SubscribeDigit7(_ => TrySetMode(GizmosMode.Pivot)).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        private void TrySetMode(GizmosMode mode)
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.GizmoDigit,
                    UIFocusUtils.IsEditingText(_panel.Root))) return;
            _gizmosMode.SetMode(mode);
        }
    }
}
