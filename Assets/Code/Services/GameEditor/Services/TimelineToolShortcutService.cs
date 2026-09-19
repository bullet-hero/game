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
    // THE FOUR TOOL KEYS, WIRED THE WAY Delete IS: polled against the keyboard rather than routed
    // through UI Toolkit focus, so they answer wherever the author is looking - and therefore
    // refused outright while a text field has focus, since the bindings are bare letters and one of
    // them typed into a name field would otherwise swap the tool under the cursor
    // (EditorInputRoles.ResolveShortcut is the one place that rule is written).
    //
    // A service rather than three lines in a timeline view, for the reason the tool itself is a
    // service: the press belongs to no single timeline. Which timeline it reaches is the tab that
    // is up - and that is now also which SLOT it writes into, the tool being per-timeline
    // (TimelineToolShortcuts.ScopeOf). Whether that timeline can take it is the same file's other
    // answer: a press the active tab cannot honour does NOTHING rather than falling back, or the
    // Local tab (points, so Selection only) would be left holding a blade it cannot use.

    /// <summary> Binds the Selection / Edges / Scissors / Marquee shortcuts to the active
    /// timeline's tool. </summary>
    public class TimelineToolShortcutService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly TimelineToolModeService _toolMode;
        private readonly EditorPanelsService _panels;
        private readonly ScreenPanel _panel;

        private readonly CompositeDisposable _disposables = new(4);

        public TimelineToolShortcutService(KeybindingsService keybindings, TimelineToolModeService toolMode,
            EditorPanelsService panels, ScreenPanel panel)
        {
            _keybindings = keybindings;
            _toolMode = toolMode;
            _panels = panels;
            _panel = panel;
        }

        public void Initialize()
        {
            Bind(ShortcutId.EditorToolSelection, TimelineToolMode.Selection);
            Bind(ShortcutId.EditorToolEdges, TimelineToolMode.Edges);
            Bind(ShortcutId.EditorToolScissors, TimelineToolMode.Scissors);
            Bind(ShortcutId.EditorToolMarquee, TimelineToolMode.Marquee);
        }

        public void Dispose() => _disposables.Dispose();

        private void Bind(string shortcutId, TimelineToolMode mode)
            => _keybindings.On(shortcutId).Subscribe(_ => Apply(mode)).AddTo(_disposables);

        private void Apply(TimelineToolMode mode)
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.TimelineTool,
                    UIFocusUtils.IsEditingText(_panel.Root))) return;

            var tab = _panels.BottomTab.Value;
            if (!TimelineToolShortcuts.CanApply(tab, _panels.BottomPanelOpen.Value, mode)) return;

            _toolMode.SetMode(TimelineToolShortcuts.ScopeOf(tab), mode);
        }
    }
}
