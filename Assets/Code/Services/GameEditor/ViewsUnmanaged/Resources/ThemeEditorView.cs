using System;
using System.Linq;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Shared.Extensions;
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
    /// value field below the grid) - nothing becomes a LevelEditorOperation until Save, which is
    /// the one and only point this talks to LevelThemesService, same "local working copy, one
    /// atomic op on Save" philosophy as CompositeColliderEditorView.
    ///
    /// RGBA is edited as a Vector4Field (x=R,y=G,z=B,w=A), not a ColorField - see the comment on
    /// Color4ValueView for why (ColorField is Editor-only, unusable in this in-game runtime UI).
    /// </summary>
    public class ThemeEditorView : View
    {
        private readonly LevelThemesService _themesService;
        private readonly EditorSettings _editorSettings;

        private readonly VisualElement _grid;
        private readonly TextField _nameField;
        private readonly Label _themeIdLabel;
        private readonly Label _selectedIndexLabel;
        private readonly Vector4Field _colorField;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly VisualElement[] _cells = new VisualElement[ValueRules.ThemeCount];
        private readonly CompositeDisposable _disposables = new(8);

        private ThemeId _themeId;
        private Color4Value[] _matrix;
        private int _selectedIndex;
        private Action _onSaved;

        public ThemeEditorView(LevelThemesService themesService, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _themesService = themesService;
            _editorSettings = editorSettings;

            _grid = Root.Q<VisualElement>("theme-editor-grid");
            _nameField = Root.Q<TextField>("theme-editor-name");
            _themeIdLabel = Root.Q<Label>("theme-editor-theme-id");
            _selectedIndexLabel = Root.Q<Label>("theme-editor-color-index");
            _colorField = Root.Q<Vector4Field>("theme-editor-color");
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
            _colorField.SubscribeCallbackValue(OnColorFieldChanged).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _themeId = ThemeId.Null;
            _matrix = null;
            _selectedIndex = -1;
            _onSaved = null;
            _nameField.SetValueWithoutNotify(string.Empty);
        }

        /// <summary> Opens the editor empty (all 64 cells white, matching Theme()'s own default), for authoring a brand new theme. </summary>
        public void OpenNew(Action onSaved = null)
        {
            _themeId = ThemeId.Null;
            _matrix = new Color4Value[ValueRules.ThemeCount];
            for (var i = 0; i < _matrix.Length; i++) _matrix[i] = Color4Value.white;
            _onSaved = onSaved;
            _selectedIndex = -1;

            _nameField.SetValueWithoutNotify(string.Empty);
            RebuildGrid();
            RefreshSelection();
            Show();
        }
        /// <summary> Opens the editor pre-loaded with an existing theme's name/matrix (deep-copied - nothing here touches the level until Save). </summary>
        public void OpenExisting(ThemeId themeId, string name, Color4Value[] matrix, Action onSaved = null)
        {
            _themeId = themeId;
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
                    _cells[i].SetBorderColor(_editorSettings.SelectorCurrentColor, _editorSettings.SelectorCurrentBorderWidth);
                else
                    _cells[i].SetBorderColor(Color.clear, 0f);
            }

            var hasSelection = _selectedIndex >= 0;
            _selectedIndexLabel.text = hasSelection ? $"Color: {_selectedIndex}" : "Color: —";
            _themeIdLabel.text = _themeId.IsEnabled() ? $"Theme Id: {_themeId.value}" : "Theme Id: (new)";
            _colorField.SetEnabled(hasSelection);

            if (hasSelection)
                _colorField.SetValueWithoutNotify(ToVector4(_matrix[_selectedIndex]));
        }

        private static Color ToColor(Color4Value value) => new(value.R, value.G, value.B, value.A);
        private static Vector4 ToVector4(Color4Value value) => new(value.R, value.G, value.B, value.A);
        private static Vector4 Clamp01(Vector4 value) => new(
            Mathf.Clamp01(value.x), Mathf.Clamp01(value.y), Mathf.Clamp01(value.z), Mathf.Clamp01(value.w));

        private void OnColorFieldChanged(ChangeEvent<Vector4> evt)
        {
            if (_selectedIndex < 0) return;

            var clamped = Clamp01(_colorField.value);
            _colorField.SetValueWithoutNotify(clamped);

            _matrix[_selectedIndex] = new Color4Value(clamped.x, clamped.y, clamped.z, clamped.w);
            _cells[_selectedIndex].style.backgroundColor = new Color(clamped.x, clamped.y, clamped.z, clamped.w);
        }

        private void OnSaveClicked(ClickEvent evt)
        {
            var name = _nameField.value;
            var matrix = _matrix.Select(c => c.Copy()).ToArray();

            if (_themeId.IsEnabled())
                _themesService.UpdateTheme(_themeId, name, matrix);
            else
                _themesService.AddTheme(name, matrix);

            var callback = _onSaved;
            Hide();
            callback?.Invoke();
        }
        private void OnCancelClicked(ClickEvent evt) => Hide();
    }
}
