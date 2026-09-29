using System;
using System.Collections.Generic;
using System.Linq;
using BH.GameEditor.Composites.Values;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.UI;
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
        private readonly TextField _slotNameField;
        private readonly ColorWheelView _colorWheel;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;
        private readonly Button _regenerateId;

        private readonly ThemeSlotCell[] _cells = new ThemeSlotCell[ValueRules.ThemeCount];
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        private ThemeId _themeId;

        // The id this editor was originally opened with (Null for a brand new theme) - if
        // _themeId no longer matches this on Save, Regenerate Id was used and the save must
        // remove-then-add under the new id instead of a plain in-place update.
        private ThemeId _originalThemeId;

        private Color4Value[] _matrix;

        // Null until a slot is actually named, and collapsed back to null on Save when every
        // entry is empty again - an unnamed palette has to keep costing nothing in the file.
        private List<string> _colorNames;
        private int _selectedIndex;
        private Action _onSaved;

        // THE LIBRARY'S WAY IN. A theme that lives in the personal library or a collection has no level
        // operation to go through, so Save hands the finished model to whoever opened it instead, and
        // the level is never touched. Read only (a Workshop collection) greys Save: the author can
        // look, and edits a copy of their own after "Copy to collection".
        private Action<ThemeData> _detachedSave;
        private ThemeData _detachedSource;
        private bool _readOnly;

        private readonly ILocalizedText _text;

        public ThemeEditorView(LevelThemesService themesService, EditorSettings editorSettings,
            ILocalizedText text, VisualElement root, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _text = text;
            _themesService = themesService;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("theme-editor-grid");
            _nameField = Root.Q<TextField>("theme-editor-name");
            _themeIdLabel = Root.Q<Label>("theme-editor-theme-id");
            _selectedIndexLabel = Root.Q<Label>("theme-editor-color-index");
            _slotNameField = Root.Q<TextField>("theme-editor-color-name");
            _slotNameField.maxLength = ValueRules.MaxEditorName;
            _slotNameField.isDelayed = true;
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
            _regenerateId.SubscribeCallback<ClickEvent>(OnRegenerateIdClicked).AddTo(_disposables);
            _colorWheel.ColorChanged.Subscribe(OnColorWheelChanged).AddTo(_disposables);
            _slotNameField.SubscribeCallbackValue(OnSlotNameChanged).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
            _colorWheel.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _themeId = ThemeId.Null;
            _originalThemeId = ThemeId.Null;
            _matrix = null;
            _colorNames = null;
            _selectedIndex = -1;
            _onSaved = null;
            _detachedSave = null;
            _detachedSource = null;
            _readOnly = false;
            _save.SetEnabled(true);
            _nameField.SetValueWithoutNotify(string.Empty);
            _slotNameField.SetValueWithoutNotify(string.Empty);
        }

        /// <summary> Opens the editor empty (all 64 cells white, matching Theme()'s own default), for authoring a brand new theme. </summary>
        public void OpenNew(Action onSaved = null)
        {
            _themeId = ThemeId.Null;
            _originalThemeId = ThemeId.Null;
            _matrix = new Color4Value[ValueRules.ThemeCount];
            for (var i = 0; i < _matrix.Length; i++) _matrix[i] = Color4Value.white;
            _colorNames = null;
            _onSaved = onSaved;
            _selectedIndex = -1;

            // Saved into the level, like ShapeEditorView's own default - see the note there.
            _nameField.SetValueWithoutNotify("New Theme");
            RebuildGrid();
            RefreshSelection();
            Show();
        }

        /// <summary> Opens the editor pre-loaded with an existing theme's name/matrix (deep-copied - nothing here touches the level until Save). </summary>
        public void OpenExisting(ThemeId themeId, string name, Color4Value[] matrix,
            List<string> colorNames = null, Action onSaved = null)
        {
            _themeId = themeId;
            _originalThemeId = themeId;
            _matrix = matrix.Select(c => c.Copy()).ToArray();
            _colorNames = colorNames == null ? null : new List<string>(colorNames);
            _onSaved = onSaved;
            _selectedIndex = -1;

            _nameField.SetValueWithoutNotify(name);
            RebuildGrid();
            RefreshSelection();
            Show();
        }

        /// <summary> Opens a theme that lives outside the level - null for a new one. Save hands the
        /// result to <paramref name="save"/>; <paramref name="readOnly"/> only shows it. </summary>
        public void OpenDetached(ThemeData theme, bool readOnly, Action<ThemeData> save)
        {
            _detachedSave = save;
            _detachedSource = theme;
            _readOnly = readOnly;
            if (theme == null) OpenNew();
            else OpenExisting(theme.ThemeId, theme.Name, theme.Matrix, theme.ColorNames);
            _save.SetEnabled(!readOnly);
        }

        private void RebuildGrid()
        {
            for (var i = 0; i < ValueRules.ThemeCount; i++)
                _cells[i].SetColor(ToColor(_matrix[i]));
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
                _cells[i].SetSelected(i == _selectedIndex, _editorSettings.Selectors.CurrentColor,
                    _editorSettings.Selectors.CurrentBorderWidth);
            }

            var hasSelection = _selectedIndex >= 0;
            _selectedIndexLabel.text = hasSelection
                ? _text.Get("editor_theme-editor_color-index", _selectedIndex)
                : _text.Get("settings_level-settings_theme-editor-color-index");
            _themeIdLabel.text = _themeId.IsEnabled()
                ? _text.Get("editor_theme-editor_theme-id", _themeId.value)
                : _text.Get("settings_level-settings_theme-editor-theme-id");
            _regenerateId.style.display = _originalThemeId.IsEnabled() && _detachedSave == null
                ? DisplayStyle.Flex
                : DisplayStyle.None;

            _colorWheel.SetWheelEnabled(hasSelection);
            if (hasSelection)
                _colorWheel.SetColor(ToColor(_matrix[_selectedIndex]));

            _slotNameField.SetEnabled(hasSelection);
            _slotNameField.SetValueWithoutNotify(hasSelection ? SlotName(_selectedIndex) : string.Empty);
        }

        private string SlotName(int index) =>
            _colorNames == null ? string.Empty : _colorNames[index] ?? string.Empty;

        // The list is materialized on the first name typed, not on open: a palette nobody names
        // must reach Save still null, so it writes no key at all.
        private void OnSlotNameChanged(ChangeEvent<string> evt)
        {
            if (_selectedIndex < 0) return;

            // Trimmed on the way in, so a slot named with spaces alone stays unnamed - otherwise it
            // materializes the list and ships 64 entries for a palette nobody actually named.
            var name = evt.newValue?.Trim() ?? string.Empty;
            if (_colorNames == null)
            {
                if (name.Length == 0) return;
                _colorNames = new List<string>(ValueRules.ThemeCount);
                for (var i = 0; i < ValueRules.ThemeCount; i++) _colorNames.Add(string.Empty);
            }

            _colorNames[_selectedIndex] = name;
        }

        /// <summary> The list as it should be STORED: null once every slot is unnamed again, so
        /// clearing the last name costs the file nothing rather than leaving 64 empty strings. </summary>
        private List<string> ComposeColorNames()
        {
            if (_colorNames == null) return null;
            foreach (var name in _colorNames)
                if (!string.IsNullOrEmpty(name))
                    return new List<string>(_colorNames);
            return null;
        }

        private static Color ToColor(Color4Value value) => new(value.R, value.G, value.B, value.A);

        private void OnColorWheelChanged(Color color)
        {
            if (_selectedIndex < 0) return;

            _matrix[_selectedIndex] = new Color4Value(color.r, color.g, color.b, color.a);
            _cells[_selectedIndex].SetColor(color);
        }

        private void OnSaveClicked(ClickEvent evt)
        {
            var name = _nameField.value;
            var matrix = _matrix.Select(c => c.Copy()).ToArray();
            var colorNames = ComposeColorNames();

            if (_detachedSave != null)
            {
                if (_readOnly) return;
                var theme = _detachedSource?.Copy() ?? new ThemeData(ThemeId.NewGuid());
                theme.Name = name;
                theme.Matrix = matrix;
                theme.ColorNames = colorNames;

                var sink = _detachedSave;
                Hide();
                sink(theme);
                return;
            }

            if (_originalThemeId.IsEnabled() && _originalThemeId != _themeId)
                _themesService.ReplaceThemeId(_originalThemeId, _themeId, name, matrix, colorNames);
            else if (_themeId.IsEnabled())
                _themesService.UpdateTheme(_themeId, name, matrix, colorNames);
            else
                _themesService.AddTheme(name, matrix, colorNames);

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