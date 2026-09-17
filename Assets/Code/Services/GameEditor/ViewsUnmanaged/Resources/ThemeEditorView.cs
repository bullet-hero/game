using System;
using System.Linq;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Modal editor for a single Theme's 8x8 (ValueRules.ThemeCount) color grid - opened fresh/empty
    /// to author a brand new theme, or pre-loaded (on a deep-copied working array) to edit an
    /// existing one. Clicking a cell only selects it (shows its index, loads its color into the
    /// wheel below the grid) - nothing becomes a LevelEditorOperation until Save, which is
    /// the one and only point this talks to LevelThemesService, same "local working copy, one
    /// atomic op on Save" philosophy as ShapeEditorView.
    /// </summary>
    public class ThemeEditorView : View
    {
        private readonly LevelThemesService _themesService;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _grid;
        private readonly TextField _nameField;
        private readonly Label _themeIdLabel;
        private readonly Label _selectedIndexLabel;
        private readonly ColorWheelView _colorWheel;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;
        private readonly Button _regenerateId;

        private readonly VisualElement[] _cells = new VisualElement[ValueRules.ThemeCount];
        private readonly CompositeDisposable _disposables = new(8);

        private ThemeId _themeId;
        // The id this editor was originally opened with (Null for a brand new theme) - if
        // _themeId no longer matches this on Save, Regenerate Id was used and the save must
        // remove-then-add under the new id instead of a plain in-place update.
        private ThemeId _originalThemeId;
        private Color4Value[] _matrix;
        private int _selectedIndex;
        private Action _onSaved;

        private readonly ILocalizedText _text;

        public ThemeEditorView(LevelThemesService themesService, EditorSettings editorSettings,
            ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _themesService = themesService;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("theme-editor-grid");
            _nameField = Root.Q<TextField>("theme-editor-name");
            _themeIdLabel = Root.Q<Label>("theme-editor-theme-id");
            _selectedIndexLabel = Root.Q<Label>("theme-editor-color-index");
            _save = Root.Q<Button>("save");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");
            _regenerateId = Root.Q<Button>("theme-editor-regenerate-id");

            // theme-editor-wheel-container's content comes from a UXML <ui:Instance
            // template="ColorWheelView"/> (not a runtime CloneTree), so this binds onto the
            // already-cloned markup instead of creating/adding another one - see ColorWheelView's
            // (VisualElement, bool) constructor.
            _colorWheel = new ColorWheelView(Root.Q<VisualElement>("theme-editor-wheel-container"), includeAlpha: true);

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
            _regenerateId.SubscribeCallback<ClickEvent>(OnRegenerateIdClicked).AddTo(_disposables);
            _colorWheel.ColorChanged.Subscribe(OnColorWheelChanged).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _colorWheel.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _themeId = ThemeId.Null;
            _originalThemeId = ThemeId.Null;
            _matrix = null;
            _selectedIndex = -1;
            _onSaved = null;
            _nameField.SetValueWithoutNotify(string.Empty);
        }

        /// <summary> Opens the editor empty (all 64 cells white, matching Theme()'s own default), for authoring a brand new theme. </summary>
        public void OpenNew(Action onSaved = null)
        {
            _themeId = ThemeId.Null;
            _originalThemeId = ThemeId.Null;
            _matrix = new Color4Value[ValueRules.ThemeCount];
            for (var i = 0; i < _matrix.Length; i++) _matrix[i] = Color4Value.white;
            _onSaved = onSaved;
            _selectedIndex = -1;

            // Saved into the level, like ShapeEditorView's own default - see the note there.
            _nameField.SetValueWithoutNotify("New Theme");
            RebuildGrid();
            RefreshSelection();
            Show();
        }
        /// <summary> Opens the editor pre-loaded with an existing theme's name/matrix (deep-copied - nothing here touches the level until Save). </summary>
        public void OpenExisting(ThemeId themeId, string name, Color4Value[] matrix, Action onSaved = null)
        {
            _themeId = themeId;
            _originalThemeId = themeId;
            _matrix = matrix.Select(c => c.Copy()).ToArray();
            _onSaved = onSaved;
            _selectedIndex = -1;

            _nameField.SetValueWithoutNotify(name);
            RebuildGrid();
            RefreshSelection();
            Show();
        }

        private VisualElement CreateCell(int index)
        {
            var cell = new VisualElement();
            cell.style.width = 40;
            cell.style.height = 40;
            // The grid is built here rather than from a template, so it is also the one place the
            // shared `--radius-small` rung has to be spelled out as a number - a swatch left square
            // is the only hard corner in a screen full of rounded ones.
            cell.style.borderTopLeftRadius = 4;
            cell.style.borderTopRightRadius = 4;
            cell.style.borderBottomLeftRadius = 4;
            cell.style.borderBottomRightRadius = 4;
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
                _cells[i].style.backgroundColor = ToColor(_matrix[i]);
        }

        private void SelectCell(int index)
        {
            // Clicking the already-selected cell deselects it instead of re-selecting (toggle).
            _selectedIndex = _selectedIndex == index ? -1 : index;
            RefreshSelection();
        }
        private void RefreshSelection()
        {
            for (var i = 0; i < ValueRules.ThemeCount; i++)
            {
                if (i == _selectedIndex)
                    _cells[i].SetBorderColor(_editorSettings.Selectors.CurrentColor, _editorSettings.Selectors.CurrentBorderWidth);
                else
                    _cells[i].SetBorderColor(Color.clear, 0f);
            }

            var hasSelection = _selectedIndex >= 0;
            _selectedIndexLabel.text = hasSelection
                ? _text.Get("editor_theme-editor_color-index", _selectedIndex)
                : _text.Get("settings_level-settings_theme-editor-color-index");
            _themeIdLabel.text = _themeId.IsEnabled()
                ? _text.Get("editor_theme-editor_theme-id", _themeId.value)
                : _text.Get("settings_level-settings_theme-editor-theme-id");
            _regenerateId.style.display = _originalThemeId.IsEnabled() ? DisplayStyle.Flex : DisplayStyle.None;

            _colorWheel.SetWheelEnabled(hasSelection);
            if (hasSelection)
                _colorWheel.SetColor(ToColor(_matrix[_selectedIndex]));
        }

        private static Color ToColor(Color4Value value) => new(value.R, value.G, value.B, value.A);

        private void OnColorWheelChanged(Color color)
        {
            if (_selectedIndex < 0) return;

            _matrix[_selectedIndex] = new Color4Value(color.r, color.g, color.b, color.a);
            _cells[_selectedIndex].style.backgroundColor = color;
        }

        private void OnSaveClicked(ClickEvent evt)
        {
            var name = _nameField.value;
            var matrix = _matrix.Select(c => c.Copy()).ToArray();

            if (_originalThemeId.IsEnabled() && _originalThemeId != _themeId)
                _themesService.ReplaceThemeId(_originalThemeId, _themeId, name, matrix);
            else if (_themeId.IsEnabled())
                _themesService.UpdateTheme(_themeId, name, matrix);
            else
                _themesService.AddTheme(name, matrix);

            var callback = _onSaved;
            Hide();
            callback?.Invoke();
        }
        private void OnCancelClicked(ClickEvent evt) => Hide();
        // Only changes the local draft id - nothing in Level.Resources.Themes is touched until
        // Save, matching this editor's "local working copy" philosophy (see class doc comment).
        private void OnRegenerateIdClicked(ClickEvent evt)
        {
            if (!_originalThemeId.IsEnabled()) return;
            _themeId = ThemeId.NewGuid();
            RefreshSelection();
        }
    }
}
