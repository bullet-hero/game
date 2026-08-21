using BH.Services.Root.Services;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The Editor Settings "Guidelines" tab: every window hint in the project, in one list, each row
    // opening the same hint the `?` beside that panel opens.
    //
    // THE LIST IS DERIVED FROM THE STRING TABLE, not from a registry kept beside it. A window hint
    // is exactly an entry whose key ends in the header suffix, so the table already knows the whole
    // set - which means a hint added later appears here by existing, and one deleted disappears the
    // same way. A hand-maintained index would drift the first time someone added a `?` without
    // remembering this screen, and the drift would be invisible.
    //
    // It does NOT own its own visibility: EditorSettingsView's button group shows and hides
    // `guidelines-view` by name, the same way it does every other tab on that screen. So this view
    // never calls Show/Hide - it only fills the element.
    //
    // Rebuilt on a settings change because a language switch has to restyle every header in it, and
    // that is the one event the shared settings screen raises for exactly this.

    /// <summary> Lists every window hint and opens it. </summary>
    public class GuidelinesView : View, IInitializable
    {
        private readonly HintService _hints;
        private readonly HintWindowView _window;
        private readonly GameData _gameData;

        private readonly ScrollView _list;
        private readonly Label _placeholder;

        private readonly CompositeDisposable _rowDisposables = new(32);

        public GuidelinesView(VisualElement root, HintService hints, HintWindowView window,
            GameData gameData) : base(root)
        {
            _hints = hints;
            _window = window;
            _gameData = gameData;

            _list = Root.Q<ScrollView>("guidelines-list");
            _placeholder = Root.Q<Label>("guidelines-placeholder");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _gameData.OnSettingsChanged += OnSettingsChanged;
            Rebuild();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _gameData.OnSettingsChanged -= OnSettingsChanged;
            _rowDisposables.Dispose();
        }

        private void OnSettingsChanged(BH.SDK.Models.UserSettings settings) => Rebuild();

        private void Rebuild()
        {
            _rowDisposables.Clear();
            _list.Clear();

            var entries = _hints.GetWindowHints();

            // An empty list means the string table has not resolved, which on this screen is worth
            // saying out loud rather than showing an empty panel that looks finished.
            _placeholder.style.display = entries.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var area = string.Empty;
            foreach (var entry in entries)
            {
                if (entry.Area != area)
                {
                    area = entry.Area;
                    var heading = new Label(area) { pickingMode = PickingMode.Ignore };
                    heading.AddToClassList("text1");
                    heading.AddToClassList("guidelines-area");
                    _list.Add(heading);
                }

                var key = entry.Key;
                var row = new Button { text = entry.Header };
                row.AddToClassList("btn1");
                row.AddToClassList("guidelines-row");
                row.SubscribeCallback<ClickEvent>(_ => _window.Open(key)).AddTo(_rowDisposables);
                _list.Add(row);
            }
        }
    }
}
