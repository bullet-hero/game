using System;
using BH.Core;
using BH.Core.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    /// <summary>
    /// Modal Theme picker - mirrors TextureSelectorView/ColliderSelectorView's Game-defined/
    /// User-defined grid split, but sourced from GameData.LevelState.Themes.Matrices (the runtime
    /// NativeHashMap&lt;ThemeId, ThemeMatrix&gt; both AddGameDefined and AddUserDefined feed into -
    /// see ThemesGroup) rather than cross-referencing GameResources/Level.Resources.Themes
    /// separately, so a listed entry always matches what would actually render. Bucketed by
    /// ThemeId.IsGameDefined()/IsUserDefined() (ids &gt;= 1 vs &lt;= -1); ThemeId.Null (0) is never in
    /// Matrices (it's a "no theme" sentinel, not a registered one) so it's injected manually into
    /// the Game-defined bucket - a fixed, always-available id, not level data, so it belongs there
    /// rather than floating on its own or living under User-defined. Names come from
    /// GameResources.ThemeMatrixPresets (matched by ThemeId) for game-defined entries and
    /// Level.Resources.Themes for user-defined ones - Matrices itself carries no names (unmanaged).
    /// Each cell stacks a square preview above a "name (ThemeId)" label, instead of the
    /// corner-overlay id label every other selector uses - the author asked for the label to sit
    /// below the preview here, not on top of it. A real theme's preview is an NxN grid of its
    /// ThemeMatrix (same per-cell VisualElement.style.backgroundColor technique ThemeEditorView's
    /// own editing grid uses, just smaller and non-interactive); the Null entry's preview is a
    /// plain white square, matching ThemeMatrix.Default (what picking Null actually renders as).
    /// </summary>
    public class ThemeSelectorView : View
    {
        // ValueRules.ThemeCount is always a perfect square (8x8) - derived instead of a hardcoded
        // 8 so this keeps matching if ThemeCount itself ever changes.
        private static readonly int GridSide = Mathf.RoundToInt(Mathf.Sqrt(ValueRules.ThemeCount));

        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _gameDefinedGrid;
        private readonly VisualElement _userDefinedGrid;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly CompositeDisposable _disposables = new(8);
        private Action<ThemeId> _onPicked;
        private ThemeId _currentThemeId = ThemeId.Null;

        public ThemeSelectorView(GameData gameData, GameResources gameResources, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _editorSettings = editorSettings;

            _gameDefinedGrid = Root.Q<VisualElement>("theme-selector-gamedefined-grid");
            _userDefinedGrid = Root.Q<VisualElement>("theme-selector-userdefined-grid");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _onPicked = null;
            _currentThemeId = ThemeId.Null;
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();
        }

        /// <summary> Opens the picker, highlighting currentThemeId's cell if it's in the grid (no highlight otherwise), invoking onPicked with the chosen ThemeId once, or never if cancelled/closed. </summary>
        public void Open(ThemeId currentThemeId, Action<ThemeId> onPicked)
        {
            _currentThemeId = currentThemeId;
            _onPicked = onPicked;
            Rebuild();
            Show();
        }

        private void Rebuild()
        {
            _gameDefinedGrid.Clear();
            _userDefinedGrid.Clear();

            _gameDefinedGrid.Add(CreateCell(ThemeId.Null, "Null", BuildNullPreview()));

            foreach (var kv in _gameData.LevelState.Themes.Matrices)
            {
                var themeId = kv.Key;
                var matrix = kv.Value;

                var gameDefinedName = FindGameDefinedName(themeId);
                if (gameDefinedName != null)
                {
                    _gameDefinedGrid.Add(CreateCell(themeId, gameDefinedName, BuildMatrixPreview(matrix)));
                }
                else if (_gameData.ValidLevel && _gameData.Level.Resources.Themes.TryGetValue(themeId, out var theme))
                {
                    _userDefinedGrid.Add(CreateCell(themeId, theme.Name, BuildMatrixPreview(matrix)));
                }
            }
        }

        private string FindGameDefinedName(ThemeId themeId)
        {
            foreach (var preset in _gameResources.ThemeMatrixPresets)
                if (preset.ThemeId == themeId) return preset.name;
            return null;
        }

        private VisualElement CreateCell(ThemeId themeId, string name, VisualElement preview)
        {
            var cell = new VisualElement();
            cell.style.width = 84;
            cell.style.marginTop = 2;
            cell.style.marginRight = 2;
            cell.style.marginBottom = 2;
            cell.style.marginLeft = 2;
            cell.style.alignItems = Align.Center;

            preview.AddToClassList("img1");
            preview.style.width = 64;
            preview.style.height = 64;
            if (themeId == _currentThemeId)
                preview.SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);
            cell.Add(preview);

            var label = string.IsNullOrEmpty(name) ? "(unnamed)" : name;
            var nameLabel = new Label($"{label} ({themeId.value})") { pickingMode = PickingMode.Ignore };
            nameLabel.AddToClassList("text1");
            nameLabel.style.fontSize = 12;
            nameLabel.style.marginTop = 2;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.unityTextAlign = TextAnchor.UpperCenter;
            cell.Add(nameLabel);

            cell.RegisterCallback<ClickEvent>(_ => Pick(themeId));
            return cell;
        }

        private static VisualElement BuildMatrixPreview(ThemeMatrix matrix)
        {
            var preview = new VisualElement { pickingMode = PickingMode.Ignore };
            preview.style.flexDirection = FlexDirection.Row;
            preview.style.flexWrap = Wrap.Wrap;

            var swatchSize = Length.Percent(100f / GridSide);
            for (var i = 0; i < ThemeMatrix.Length; i++)
            {
                var value = matrix[i];
                var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                swatch.style.width = swatchSize;
                swatch.style.height = swatchSize;
                swatch.style.backgroundColor = new Color(value.x, value.y, value.z, value.w);
                preview.Add(swatch);
            }
            return preview;
        }

        // Plain white square - matches ThemeMatrix.Default (the fallback FrameMath.GetTheme uses
        // for a Null/unregistered ThemeId), so the preview honestly reflects what picking Null
        // actually renders as, instead of an arbitrary placeholder glyph.
        private static VisualElement BuildNullPreview()
        {
            var preview = new VisualElement { pickingMode = PickingMode.Ignore };
            preview.style.backgroundColor = Color.white;
            return preview;
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Pick(ThemeId themeId)
        {
            var callback = _onPicked;
            Hide();
            callback?.Invoke(themeId);
        }
    }
}
