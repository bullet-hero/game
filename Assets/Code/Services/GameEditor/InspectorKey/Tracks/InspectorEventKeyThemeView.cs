using BH.GameEditor.Composites.Fields;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using BH.Services.Shared.Search.Models;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Hand-rolled leaf for GameEvents.Themes - ThemeKeyframe.ThemeId picks a whole Theme entry
    /// (Level.Resources.Themes), NOT an index into one theme's own 64-color matrix (that's
    /// Color4ThemeRef.ThemeColorIndex, a completely different concept edited by Color4ValueView's
    /// ColorThemeRef panel) - so this is a Button + ThemeSelectorView modal picker, same
    /// Button-opens-grid-modal shape InspectorShapeView uses for TextureResourceId/ShapeId,
    /// not a bounded IntegerField.
    /// </summary>
    public class InspectorEventKeyThemeView : IInspectorEventKeyTrackView
    {
        private readonly ILocalizedText _loc;
        private readonly Foldout _foldout;
        private readonly Button _themeButton;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly SearchPickerView _picker;
        private readonly LibraryPickStaging _libraryPicks;
        private readonly CompositeDisposable _disposables = new(1);

        private ThemeId _themeId;
        private readonly List<int> _frames = new();
        private readonly List<ThemeKeyframe> _keyframes = new();

        private EaseType _ease;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than
        // one of them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyThemeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, GameResources gameResources,
            SearchPickerView picker, ILocalizedText loc, LibraryPickStaging libraryPicks)
        {
            _libraryPicks = libraryPicks;
            _foldout = root.Q<Foldout>("keyframe-theme-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _loc = loc;
            _themeButton = new Button { text = loc.Get("editor_theme_none") };
            _themeButton.AddToClassList("btn1");
            _themeButton.style.fontSize = 20;
            _foldout.Add(_themeButton);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _gameResources = gameResources;
            _picker = picker;

            _themeButton.SubscribeCallback<ClickEvent>(OnThemeButtonClicked).AddTo(_disposables);
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.Events.Themes, frames, _frames, _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase : null;

            _themeId = keyframe.ThemeId;

            _foldout.style.display = DisplayStyle.Flex;
            RefreshButtonText();
            // The button is a value stand-in, so a disagreement replaces its label with the dash -
            // showing the representative's theme name would read as "they all use this one".
            MixedValueUI.Set(_themeButton, !MixedValue.AllEqual(_keyframes, k => k.ThemeId));
        }
        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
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
                _themeButton.text = _themeId.IsEnabled()
                    ? _loc.Get("editor_theme_not-found", _themeId.value)
                    : _loc.Get("editor_theme_none");
            }
        }

        private void OnThemeButtonClicked(ClickEvent evt)
        {
            if (!IsBind) return;
            _picker.Open(SearchPickerRequest.For(SearchDomain.Theme,
                SearchPayload.Of(_themeId),
                payload => OnThemePicked(payload.AsThemeId())));
        }
        private void OnThemePicked(ThemeId themeId)
        {
            if (!IsBind || themeId == _themeId) return;

            if (_libraryPicks.NeedsImport(themeId))
            {
                PickFromLibrary(themeId).Forget();
                return;
            }

            _themeId = themeId;
            RefreshButtonText();
            Execute();
        }

        // A library theme is imported in the same undo step as the keyframes that switch to it - see
        // LibraryPickStaging.
        private async UniTaskVoid PickFromLibrary(ThemeId picked)
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData);
            if (await _libraryPicks.Stage(picked, group) is not { } themeId) return;
            if (!IsBind) return;

            _themeId = themeId;
            RefreshButtonText();
            AddEdits(group);
            group.Commit();
        }

        private void Execute()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound frame, never one shared instance: a keyframe carries its own
        // Frame, so reusing one would move every selected key onto the representative's frame.
        private void AddEdits(GroupBuilder builder)
            => KeyTrackMultiEdit.AddEventEdits<OpGameKeyThemeValue>(builder, _frames,
                frame => new ThemeKeyframe(_themeId, frame, _ease));

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}
