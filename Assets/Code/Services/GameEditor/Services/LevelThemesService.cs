using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/update a Theme on the open level (LevelShapesService's shape). Import goes through
    /// CollectionImportService; ExportToLibrary bridges to ThemeLibraryService.
    /// </summary>
    public class LevelThemesService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly ThemeLibraryService _themeLibrary;

        public LevelThemesService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            ThemeLibraryService themeLibrary)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _themeLibrary = themeLibrary;
        }

        /// <summary> Creates a brand new theme from the given name/matrix, returning its freshly allocated id. </summary>
        public ThemeId AddTheme(string name, Color4Value[] matrix, List<string> colorNames = null)
        {
            var themeId = ThemeId.NewGuid();
            var theme = new ThemeData(themeId, name, matrix, colorNames);

            var operation = _operationPool.Get<OpLevelAddThemeResource>();
            operation.Init(theme);
            _levelEditor.Execute(operation, _gameData);
            return themeId;
        }
        /// <summary> Replaces an existing theme's name/matrix in place (same id). </summary>
        public void UpdateTheme(ThemeId themeId, string name, Color4Value[] matrix, List<string> colorNames = null)
        {
            var operation = _operationPool.Get<OpLevelUpdateThemeResource>();
            operation.Init(themeId, name, matrix, colorNames);
            _levelEditor.Execute(operation, _gameData);
        }
        public void RemoveTheme(ThemeId themeId)
        {
            var operation = _operationPool.Get<OpLevelRemoveThemeResource>();
            operation.Init(themeId);
            _levelEditor.Execute(operation, _gameData);
        }
        /// <summary>
        /// Replaces a theme's id in two undo steps (Remove + Add). Objects still naming the old id fall back
        /// to ThemeMatrix.Default at render time (FrameMath.GetTheme).
        /// </summary>
        public void ReplaceThemeId(ThemeId oldThemeId, ThemeId newThemeId, string name, Color4Value[] matrix,
            List<string> colorNames = null)
        {
            var removeOperation = _operationPool.Get<OpLevelRemoveThemeResource>();
            removeOperation.Init(oldThemeId);
            _levelEditor.Execute(removeOperation, _gameData);

            var theme = new ThemeData(newThemeId, name, matrix, colorNames);
            var addOperation = _operationPool.Get<OpLevelAddThemeResource>();
            addOperation.Init(theme);
            _levelEditor.Execute(addOperation, _gameData);
        }

        /// <summary> Exports a theme from the current level into the device library. Throws if a library file for its ThemeId already exists. </summary>
        public UniTask ExportToLibrary(ThemeId themeId, CancellationToken token = default)
        {
            var theme = _gameData.Level.Resources.Themes[themeId];
            var format = _gameData.Settings.GameEditor.Serialization.ResourcesMode;
            return _themeLibrary.SaveTheme(theme.Copy(), format, token);
        }
    }
}
