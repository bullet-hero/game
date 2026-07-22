using System.Collections.Generic;
using BH.Core;
using BH.GameEditor;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Hand-rolled leaf for GameEvents.Themes - ThemeKeyframe.ThemeId picks a whole Theme entry
    /// (Level.Resources.Themes), NOT an index into one theme's own 64-color matrix (that's
    /// Color4ThemeRef.ThemeColorIndex, a completely different concept edited by Color4ValueView's
    /// ColorThemeRef panel) - so this is a Button + ThemeSelectorView modal picker, same
    /// Button-opens-grid-modal shape InspectorTextureView uses for TextureResourceId/ColliderId,
    /// not a bounded IntegerField.
    /// </summary>
    public class InspectorEventKeyThemeView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly Button _themeButton;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly ThemeSelectorView _themeSelector;
        private readonly CompositeDisposable _disposables = new(1);

        private int _frame;
        private ThemeId _themeId;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyThemeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, GameResources gameResources,
            ThemeSelectorView themeSelector)
        {
            _foldout = root.Q<Foldout>("keyframe-theme-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _themeButton = new Button { text = "(none)" };
            _themeButton.AddToClassList("btn1");
            _themeButton.style.fontSize = 20;
            _foldout.Add(_themeButton);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _gameResources = gameResources;
            _themeSelector = themeSelector;

            _themeButton.SubscribeCallback<ClickEvent>(OnThemeButtonClicked).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.Events.Themes;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _themeId = keyframe.ThemeId;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            RefreshButtonText();
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
        }

        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute();
        }

        private void RefreshButtonText()
        {
            // Existence is decided by LevelState.Themes.Matrices (ThemeDisplayUtils.Exists) - the
            // one universal store of every currently-loaded theme (game- and user-defined alike),
            // not by whether a display name happens to resolve. ThemeId can also be dangling (its
            // Theme resource was removed while still referenced by this keyframe - see
            // OpLevelRemoveThemeResource, which doesn't guard against that) - show the raw id
            // instead of crashing on a missing lookup.
            if (ThemeDisplayUtils.Exists(_gameData, _themeId))
            {
                ThemeDisplayUtils.TryGetName(_gameData, _gameResources, _themeId, out var name);
                var label = string.IsNullOrEmpty(name) ? "(unnamed)" : name;
                _themeButton.text = $"{label} ({_themeId.value})";
            }
            else
            {
                _themeButton.text = _themeId.IsEnabled() ? $"{_themeId.value} (not found)" : "(none)";
            }
        }

        private void OnThemeButtonClicked(ClickEvent evt)
        {
            if (!IsBind) return;
            _themeSelector.Open(_themeId, OnThemePicked);
        }
        private void OnThemePicked(ThemeId themeId)
        {
            if (!IsBind || themeId == _themeId) return;

            _themeId = themeId;
            RefreshButtonText();
            Execute();
        }

        private void Execute()
        {
            var keyframe = new ThemeKeyframe(_themeId, _frame, _ease);
            var operation = _operationPool.Get<OpGameKeyThemeValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<ThemeKeyframe> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
