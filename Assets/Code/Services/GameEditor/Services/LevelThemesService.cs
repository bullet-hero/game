using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/update a Theme on the currently open level. Same shape as LevelCollidersService —
    /// themes are pure in-editor-authored data (see ThemeEditorView), no file/URI/async load step,
    /// just operation dispatch + id allocation.
    /// </summary>
    public class LevelThemesService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;

        public LevelThemesService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
        }

        /// <summary> Creates a brand new theme from the given name/matrix, returning its freshly allocated id. </summary>
        public ThemeId AddTheme(string name, Color4Value[] matrix)
        {
            var themeId = NextUserThemeId();
            var theme = new Theme(themeId, name, matrix);

            var operation = _operationPool.Get<OpLevelAddThemeResource>();
            operation.Init(theme);
            _levelEditor.Execute(operation, _gameData);
            return themeId;
        }
        /// <summary> Replaces an existing theme's name/matrix in place (same id). </summary>
        public void UpdateTheme(ThemeId themeId, string name, Color4Value[] matrix)
        {
            var operation = _operationPool.Get<OpLevelUpdateThemeResource>();
            operation.Init(themeId, name, matrix);
            _levelEditor.Execute(operation, _gameData);
        }
        public void RemoveTheme(ThemeId themeId)
        {
            var operation = _operationPool.Get<OpLevelRemoveThemeResource>();
            operation.Init(themeId);
            _levelEditor.Execute(operation, _gameData);
        }

        // User theme ids must be negative (ThemeId.MaxUserDefinedValue = -1 is the least-negative
        // legal value) - allocate the next free one below whatever's already used, same scheme as
        // LevelCollidersService.NextUserColliderId.
        private ThemeId NextUserThemeId()
        {
            var min = ThemeId.MaxUserDefinedValue + 1; // one above -1, i.e. 0
            foreach (var themeId in _gameData.Level.Resources.Themes.Keys)
                if (themeId.value < min) min = themeId.value;
            return new ThemeId(min - 1);
        }
    }
}
