using System;
using BH.Core;
using BH.GameEditor.Composites.Values;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal picker for a ThemeColorIndex, implements IThemeRefPicker. Shows the BLENDED color at the
    /// caller's GLOBAL frame via FrameMath.GetTheme; a cell click previews, Save confirms through onPicked.
    /// </summary>
    public class ThemeRefSelectorView : View, IThemeRefPicker
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _grid;
        private readonly Label _prevThemeLabel;
        private readonly Label _prevIdLabel;
        private readonly Label _prevNameLabel;
        private readonly VisualElement _prevSwatch;
        private readonly Label _nextThemeLabel;
        private readonly Label _nextIdLabel;
        private readonly Label _nextNameLabel;
        private readonly VisualElement _nextSwatch;
        private readonly Label _indexLabel;
        private readonly IntegerField _indexField;
        private readonly VisualElement _currentSwatch;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly ThemeSlotCell[] _cells = new ThemeSlotCell[ValueRules.ThemeCount];
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        // Not localized on purpose: it is punctuation standing in for a name, and every locale
        // spells that the same way.
        private const string UnnamedSlot = "-";

        private int _globalFrame;
        private int _selectedIndex;
        private Action<int> _onPicked;

        private readonly ILocalizedText _text;

        public ThemeRefSelectorView(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, ILocalizedText text, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _text = text;
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("theme-ref-selector-grid");
            _prevThemeLabel = Root.Q<Label>("theme-ref-prev-theme");
            _prevIdLabel = Root.Q<Label>("theme-ref-prev-id");
            _prevNameLabel = Root.Q<Label>("theme-ref-prev-name");
            _prevSwatch = Root.Q<VisualElement>("theme-ref-prev-swatch");
            _nextThemeLabel = Root.Q<Label>("theme-ref-next-theme");
            _nextIdLabel = Root.Q<Label>("theme-ref-next-id");
            _nextNameLabel = Root.Q<Label>("theme-ref-next-name");
            _nextSwatch = Root.Q<VisualElement>("theme-ref-next-swatch");
            _indexLabel = Root.Q<Label>("theme-ref-index-label");
            _indexField = Root.Q<IntegerField>("theme-ref-index-field");
            _currentSwatch = Root.Q<VisualElement>("theme-ref-current-swatch");
            _save = Root.Q<Button>("save");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            for (var i = 0; i < ValueRules.ThemeCount; i++)
            {
                _cells[i] = new ThemeSlotCell(i, SelectCell);
                _grid.Add(_cells[i].Root);
            }
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _indexField.SubscribeCallbackValue(OnIndexFieldChanged).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _onPicked = null;
        }

        /// <summary> Opens the picker at globalFrame, preselecting currentIndex, invoking onPicked
        /// with the chosen index once on Save, or never if cancelled/closed. </summary>
        public void Open(int globalFrame, int currentIndex, Action<int> onPicked)
        {
            _globalFrame = globalFrame;
            _selectedIndex = Mathf.Clamp(currentIndex, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _onPicked = onPicked;

            // Show() BEFORE filling: this view detaches while hidden (DetachWhenHidden), so Show() is an
            // ATTACH and the labels' localized text bindings resolve then, overwriting anything written
            // earlier.
            Show();
            RebuildGrid();
            RefreshSelection();
        }

        // Same resolver the game itself uses every frame (BuildThemeJob -> FrameMath.GetTheme),
        // just called directly against the level editor's own LevelState instead of from a job -
        // guarantees the preview never drifts from what actually renders at globalFrame.
        public Color? ResolveColor(int globalFrame, int index)
        {
            if (!_gameData.ValidLevel) return null;

            var time = FrameUtils.ToTime(globalFrame, _gameData.Level.Settings.Fps);
            var matrix = FrameMath.GetTheme(globalFrame, time, ref _gameData.LevelState.Themes);
            var value = matrix[index];
            return new Color(value.x, value.y, value.z, value.w);
        }

        private void RebuildGrid()
        {
            for (var i = 0; i < ValueRules.ThemeCount; i++)
                _cells[i].SetColor(ResolveColor(_globalFrame, i));
        }

        private void SelectCell(int index)
        {
            _selectedIndex = index;
            RefreshSelection();
        }

        // The IntegerField is a second way to pick the same index the grid cells select - typing a
        // value here must move the grid's own selection/highlight in lockstep, same as clicking a cell.
        private void OnIndexFieldChanged(ChangeEvent<int> evt)
        {
            var clamped = Mathf.Clamp(evt.newValue, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _selectedIndex = clamped;
            RefreshSelection();
        }

        /// <summary> IThemeRefPicker: the slot label of whatever theme is active at that frame. </summary>
        public bool TryGetSlotName(int globalFrame, int index, out string name)
        {
            name = null;
            if (!_gameData.ValidLevel) return false;

            GetSurroundingThemeIds(globalFrame, out var activeId, out _);
            return activeId.HasValue && ThemeDisplayUtils.TryGetSlotName(_gameData, activeId.Value, index, out name);
        }

        private void RefreshSelection()
        {
            for (var i = 0; i < ValueRules.ThemeCount; i++)
            {
                _cells[i].SetSelected(i == _selectedIndex, _editorSettings.Selectors.CurrentColor,
                    _editorSettings.Selectors.CurrentBorderWidth);
            }

            _indexLabel.text = _text.Get("editor_theme-ref-index_label", _selectedIndex);
            _indexField.SetValueWithoutNotify(_selectedIndex);
            SetSwatch(_currentSwatch, ResolveColor(_globalFrame, _selectedIndex));

            if (!_gameData.ValidLevel)
            {
                RefreshSide(null, _prevThemeLabel, _prevIdLabel, _prevNameLabel, _prevSwatch,
                    "editor_theme-ref-prev_theme");
                RefreshSide(null, _nextThemeLabel, _nextIdLabel, _nextNameLabel, _nextSwatch,
                    "editor_theme-ref-next_theme");
                return;
            }

            GetSurroundingThemeIds(_globalFrame, out var prevId, out var nextId);

            RefreshSide(prevId, _prevThemeLabel, _prevIdLabel, _prevNameLabel, _prevSwatch,
                "editor_theme-ref-prev_theme");
            RefreshSide(nextId, _nextThemeLabel, _nextIdLabel, _nextNameLabel, _nextSwatch,
                "editor_theme-ref-next_theme");
        }

        // Prev = latest ThemeState at-or-before `frame`, Next = earliest strictly after - read
        // straight off LevelState.Themes.Keyframes (sorted by frame), not the SDK keyframe list.
        private void GetSurroundingThemeIds(int frame, out ThemeId? prevId, out ThemeId? nextId)
        {
            prevId = null;
            nextId = null;

            ref var keyframes = ref _gameData.LevelState.Themes.Keyframes;
            if (keyframes.Length == 0) return;

            var index = keyframes.LowerBound(frame);
            if (index < keyframes.Length && keyframes.GetKeyAtIndex(index) == frame)
            {
                prevId = keyframes.GetValueAtIndex(index).themeId;
                if (index + 1 < keyframes.Length) nextId = keyframes.GetValueAtIndex(index + 1).themeId;
                return;
            }

            if (index > 0) prevId = keyframes.GetValueAtIndex(index - 1).themeId;
            if (index < keyframes.Length) nextId = keyframes.GetValueAtIndex(index).themeId;
        }

        // Existence is LevelState.Themes.Matrices (what ResolveColor reads), not Level.Resources.Themes,
        // which lacks game-defined themes. The third line is per THEME (a slot can be named differently by
        // two themes). The id has its own line: a guid in brackets wrapped across four.
        private void RefreshSide(ThemeId? themeId, Label themeLabel, Label idLabel, Label nameLabel,
            VisualElement swatch, string noneKey)
        {
            if (themeId == null || !_gameData.LevelState.Themes.Matrices.TryGetValue(themeId.Value, out var matrix))
            {
                themeLabel.text = _text.Get(noneKey);
                idLabel.text = string.Empty;
                nameLabel.text = string.Empty;
                swatch.style.display = DisplayStyle.None;
                return;
            }

            var hasName = ThemeDisplayUtils.TryGetName(_gameData, _gameResources, themeId.Value, out var name);
            var themeName = hasName && !string.IsNullOrEmpty(name)
                ? name
                : _text.Get("editor_theme-ref_unnamed");
            themeLabel.text = themeName;
            idLabel.text = themeId.Value.value.ToString();

            // A theme that EXISTS always says something about the slot, even if that is only a dash:
            // the line is a row of the panel, and a blank one reads as a missing field rather than
            // as an unnamed slot. Blank is still the answer when there is no theme at all above.
            nameLabel.text = ThemeDisplayUtils.TryGetSlotName(_gameData, themeId.Value, _selectedIndex, out var slotName)
                ? slotName
                : UnnamedSlot;

            var value = matrix[_selectedIndex];
            swatch.style.display = DisplayStyle.Flex;
            SetSwatch(swatch, new Color(value.x, value.y, value.z, value.w));
        }

        private static void SetSwatch(VisualElement swatch, Color? color) =>
            swatch.style.backgroundColor =
                color.HasValue ? new StyleColor(color.Value) : new StyleColor(StyleKeyword.Null);

        private void OnSaveClicked(ClickEvent evt)
        {
            var callback = _onPicked;
            var index = _selectedIndex;
            Hide();
            callback?.Invoke(index);
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
    }
}