using System;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // THE FIVE TABS ON Q W E R T, WIRED LIKE THE FOUR TOOLS BESIDE THEM - see
    // TimelineToolShortcutService, whose shape this follows line for line and for the same reasons:
    // the bindings are bare letters, so they are polled rather than routed through UI Toolkit focus
    // and therefore have to be refused outright while a text field has one
    // (EditorInputRoles.ResolveShortcut is where that rule lives, once, for every polled shortcut).
    //
    // A PRESS OPENS THE PANEL IT NAMES, which is the one place this differs from the tools. The tool
    // keys decline while the bottom panel is shut, because a tool is a choice ABOUT a timeline and
    // there is none on screen to make it about; a tab key is the request to look at that timeline, so
    // refusing it while the panel is closed would make the shortcut useless exactly when it is most
    // wanted. SetBottomPanelTab already opens a shut panel, so this is not a second code path - it is
    // the absence of the tool's own guard.
    //
    // Nothing here knows that Prefab Mode is a thing. Switching to the Prefab tab outside it shows
    // that tab's own placeholder, which is the honest answer and the same one clicking the header
    // gives; a key that silently did nothing on four of five tabs would be worse.

    /// <summary> Binds the five timeline-tab shortcuts to the bottom panel's tab strip. </summary>
    public class TimelineTabShortcutService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly EditorPanelsService _panels;
        private readonly ScreenPanel _panel;

        private readonly CompositeDisposable _disposables = new(5);

        public TimelineTabShortcutService(KeybindingsService keybindings, EditorPanelsService panels,
            ScreenPanel panel)
        {
            _keybindings = keybindings;
            _panels = panels;
            _panel = panel;
        }

        public void Initialize()
        {
            Bind(ShortcutId.EditorTabTimelineLevel, BottomPanelTab.Level);
            Bind(ShortcutId.EditorTabTimelineLocal, BottomPanelTab.Local);
            Bind(ShortcutId.EditorTabTimelineAudio, BottomPanelTab.Audio);
            Bind(ShortcutId.EditorTabTimelineEvents, BottomPanelTab.Events);
            Bind(ShortcutId.EditorTabTimelinePrefab, BottomPanelTab.Prefab);
        }

        public void Dispose() => _disposables.Dispose();

        private void Bind(string shortcutId, BottomPanelTab tab)
            => _keybindings.On(shortcutId).Subscribe(_ => Apply(tab)).AddTo(_disposables);

        private void Apply(BottomPanelTab tab)
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.TimelineTab,
                    UIFocusUtils.IsEditingText(_panel.Root))) return;

            _panels.SetBottomPanelTab(tab);
        }
    }
}
