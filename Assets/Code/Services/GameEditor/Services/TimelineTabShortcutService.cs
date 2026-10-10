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
    // The five tab keys (Q W E R T), wired like TimelineToolShortcutService (polled bare letters). A press
    // OPENS the panel it names, unlike the tool keys: it is a request to look. Nothing knows Prefab Mode;
    // outside it the Prefab tab shows its placeholder, as clicking the header does.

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
