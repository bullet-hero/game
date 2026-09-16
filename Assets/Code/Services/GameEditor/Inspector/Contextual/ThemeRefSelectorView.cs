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
    /// Modal picker for a Color4ThemeRef/Color3ThemeRef's ThemeColorIndex (0..ValueRules.ThemeCount-1) -
    /// implements IThemeRefPicker (GameEditor asmdef) so Color3ValueView/Color4ValueView can hold a
    /// plain constructor-injected reference to this instance instead of reaching it through a
    /// static bridge. Read-only 8x8 grid of the BLENDED color at the GLOBAL frame the caller passes
    /// in (Open/ResolveColor - always the bound keyframe's own frame, never the level editor's
    /// scrub/playhead position, see IThemeRefAware) - reuses the exact runtime resolver
    /// (FrameMath.GetTheme against GameData.LevelState.Themes) rather than re-deriving the blend
    /// from the SDK model, so this always matches what the game actually renders at that frame.
    /// Prev/Next split shows the two ThemeKeyframes surrounding that same frame ("None prev"/
    /// "None next" when a side has no keyframe; the raw per-theme color at the selected index comes
    /// from LevelState.Themes.Matrices, same as the blend). Clicking a cell only selects/previews
    /// (mirrors ThemeEditorView's own click-to-select-then-Save flow) - Save is what actually
    /// confirms the pick via onPicked, Cancel/Close abandon it.
    /// </summary>
    public class ThemeRefSelectorView : View, IThemeRefPicker
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _grid;
        private readonly Label _prevThemeLabel;
        private readonly VisualElement _prevSwatch;
        private readonly Label _nextThemeLabel;
        private readonly VisualElement _nextSwatch;
        private readonly Label _indexLabel;
        private readonly IntegerField _indexField;
        private readonly VisualElement _currentSwatch;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly VisualElement[] _cells = new VisualElement[ValueRules.ThemeCount];
        private readonly CompositeDisposable _disposables = new(8);

        private int _globalFrame;
        private int _selectedIndex;
        private Action<int> _onPicked;

        private readonly ILocalizedText _text;

        public ThemeRefSelectorView(GameData gameData, GameResources gameResources,
            EditorSettings editorSettings, ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("theme-ref-selector-grid");
            _prevThemeLabel = Root.Q<Label>("theme-ref-prev-theme");
            _prevSwatch = Root.Q<VisualElement>("theme-ref-prev-swatch");
            _nextThemeLabel = Root.Q<Label>("theme-ref-next-theme");
            _nextSwatch = Root.Q<VisualElement>("theme-ref-next-swatch");
            _indexLabel = Root.Q<Label>("theme-ref-index-label");
            _indexField = Root.Q<IntegerField>("theme-ref-index-field");
            _currentSwatch = Root.Q<VisualElement>("theme-ref-current-swatch");
            _save = Root.Q<Button>("save");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            for (var i = 0; i < ValueRules.ThemeCount; i++)
                _cells[i] = CreateCell(i);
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
            _disposables.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _onPicked = null;
        }

        /// <summary> Opens the picker at globalFrame, preselecting currentIndex, invoking onPicked
        /// with the chosen index once on Save, or never if cancelled/closed. </summary>
        public void Open(int globalFrame, int currentIndex, Action<int> onPicked)
        {
            _globalFrame = globalFrame;
            _selectedIndex = Mathf.Clamp(currentIndex, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _onPicked = onPicked;

            RebuildGrid();
            RefreshSelection();
            Show();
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

        private VisualElement CreateCell(int index)
        {
            var cell = new VisualElement();
            cell.AddToClassList("img1");
            cell.style.width = 40;
            cell.style.height = 40;
            cell.style.marginTop = 2;
            cell.style.marginRight = 2;
            cell.style.marginBottom = 2;
            cell.style.marginLeft = 2;
            cell.RegisterCallback<ClickEvent>(_ => SelectCell(index));
            _grid.Add(cell);
            return cell;
        }

        private void RebuildGrid()
        {
            for (var i = 0; i < ValueRules.ThemeCount; i++)
                SetSwatch(_cells[i], ResolveColor(_globalFrame, i));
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

        private void RefreshSelection()
        {
            for (var i = 0; i < ValueRules.ThemeCount; i++)
            {
                if (i == _selectedIndex)
                    _cells[i].SetBorderColor(_editorSettings.Selectors.CurrentColor,
                        _editorSettings.Selectors.CurrentBorderWidth);
                else
                    _cells[i].SetBorderColor(Color.clear, 0f);
            }

            _indexLabel.text = _text.Get("editor_theme-ref-index_label", _selectedIndex);
            _indexField.SetValueWithoutNotify(_selectedIndex);
            SetSwatch(_currentSwatch, ResolveColor(_globalFrame, _selectedIndex));

            if (!_gameData.ValidLevel)
            {
                RefreshSide(null, _prevThemeLabel, _prevSwatch, "editor_theme-ref-prev_theme");
                RefreshSide(null, _nextThemeLabel, _nextSwatch, "editor_theme-ref-next_theme");
                return;
            }

            GetSurroundingThemeIds(_globalFrame, out var prevId, out var nextId);
            RefreshSide(prevId, _prevThemeLabel, _prevSwatch, "editor_theme-ref-prev_theme");
            RefreshSide(nextId, _nextThemeLabel, _nextSwatch, "editor_theme-ref-next_theme");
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

        // Existence is decided by LevelState.Themes.Matrices (the same runtime map ResolveColor
        // reads), not Level.Resources.Themes - a game-defined ThemeId is registered there too but
        // never appears in Level.Resources.Themes (that dict is user-defined-only), so gating on it
        // alone made every game-defined prev/next side read as "not found" even when it resolves
        // and renders fine. The display NAME still needs ThemeDisplayUtils, since Matrices itself
        // carries no names (unmanaged).
        private void RefreshSide(ThemeId? themeId, Label themeLabel, VisualElement swatch, string noneKey)
        {
            if (themeId == null || !_gameData.LevelState.Themes.Matrices.TryGetValue(themeId.Value, out var matrix))
            {
                themeLabel.text = _text.Get(noneKey);
                swatch.style.display = DisplayStyle.None;
                return;
            }

            var hasName = ThemeDisplayUtils.TryGetName(_gameData, _gameResources, themeId.Value, out var name);
            var themeName = hasName && !string.IsNullOrEmpty(name)
                ? name
                : _text.Get("editor_theme-ref_unnamed");
            themeLabel.text = $"{themeName} ({themeId.Value.value})";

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