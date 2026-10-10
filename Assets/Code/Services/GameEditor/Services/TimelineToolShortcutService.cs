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
    // The four tool keys, polled like Delete (EditorInputRoles.ResolveShortcut refuses bare letters in a text
    // field). A service because the press belongs to no timeline: the active tab picks the SLOT
    // (TimelineToolShortcuts.ScopeOf), and a press that tab cannot honour does NOTHING.

    /// <summary> Binds the Z X C V B N block - the magnet, the fold cycle and the four tools - to
    /// the active timeline. </summary>
    public class TimelineToolShortcutService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly TimelineToolModeService _toolMode;
        private readonly EditorPanelsService _panels;
        private readonly ExpansionService _expansions;
        private readonly ScreenPanel _panel;

        private readonly CompositeDisposable _disposables = new(4);

        public TimelineToolShortcutService(KeybindingsService keybindings, TimelineToolModeService toolMode,
            EditorPanelsService panels, ExpansionService expansions, ScreenPanel panel)
        {
            _keybindings = keybindings;
            _toolMode = toolMode;
            _panels = panels;
            _expansions = expansions;
            _panel = panel;
        }

        public void Initialize()
        {
            Bind(ShortcutId.EditorToolSelection, TimelineToolMode.Selection);
            Bind(ShortcutId.EditorToolEdges, TimelineToolMode.Edges);
            Bind(ShortcutId.EditorToolScissors, TimelineToolMode.Scissors);
            Bind(ShortcutId.EditorToolMarquee, TimelineToolMode.Marquee);

            // The same refusal the four tools take, asked of the two questions these answer -
            // both go through Allowed first, so a bare letter typed into a name field still
            // cannot reach the toolbar.
            _keybindings.On(ShortcutId.EditorToolSnap).Subscribe(_ => ApplySnap()).AddTo(_disposables);
            _keybindings.On(ShortcutId.EditorExpansionCycle).Subscribe(_ => ApplyExpansionCycle())
                .AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        private void Bind(string shortcutId, TimelineToolMode mode)
            => _keybindings.On(shortcutId).Subscribe(_ => Apply(mode)).AddTo(_disposables);

        private void Apply(TimelineToolMode mode)
        {
            if (!Allowed()) return;

            var tab = _panels.BottomTab.Value;
            if (!TimelineToolShortcuts.CanApply(tab, _panels.BottomPanelOpen.Value, mode)) return;

            _toolMode.SetMode(TimelineToolShortcuts.ScopeOf(tab), mode);
        }

        // The magnet is one global toggle rather than a per-timeline slot, so there is no scope to
        // resolve - only whether a timeline is up to be snapped on.
        private void ApplySnap()
        {
            if (!Allowed()) return;
            if (!TimelineToolShortcuts.CanSnap(_panels.BottomPanelOpen.Value)) return;

            _toolMode.ToggleSnap();
        }

        // Which instance is folded follows the tab: the level timeline folds by the LEVEL's own state
        // whatever scope is active.
        private void ApplyExpansionCycle()
        {
            if (!Allowed()) return;

            var tab = _panels.BottomTab.Value;
            if (!TimelineToolShortcuts.CanCycleFolding(tab, _panels.BottomPanelOpen.Value)) return;

            var expansion = tab == BottomPanelTab.Prefab ? _expansions.Timeline : _expansions.LevelTimeline;
            expansion.Cycle();
            _expansions.Notify();
        }

        private bool Allowed()
            => EditorInputRoles.ResolveShortcut(EditorShortcut.TimelineTool,
                UIFocusUtils.IsEditingText(_panel.Root));
    }
}
