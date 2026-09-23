using BH.Services.GameEditor.Utils;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    /// <summary>
    /// Right-panel "Prefab" tab - the active Prefab template's own resource-level settings
    /// (PrefabId, the root's Name and the root's own span length, see Prefab.cs) plus a
    /// collapsed-by-default list of every object
    /// living in it, each clickable to select it (delegates to PrefabTimelineView.SelectObject,
    /// which is the ordinary scope-relative selection - a row REPLACES the selection rather than
    /// adding to it, since the list is a jump-to rather than a picking surface). Shown only while
    /// Prefab Mode is active (PrefabModeService.IsActive) - a placeholder covers it otherwise, same
    /// pattern as every other "nothing to show yet" tab in this folder.
    /// </summary>
    public class InspectorPrefabModeView : View
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly LevelPrefabsService _levelPrefabs;
        private readonly PrefabModeService _prefabModeService;
        private readonly PrefabTimelineView _prefabTimeline;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly BriefInfoView _brief;
        private readonly TextField _prefabId;
        private readonly TextField _name;
        private static readonly ValueRange FrameDurationRange =
            ValueRange.Of(FrameRules.MinFrameDuration, PrefabRules.MaxFrameDuration);

        private readonly IntegerField _frameDuration;
        private readonly Button _exit;
        private readonly VisualElement _objectsList;

        private readonly CompositeDisposable _disposables = new(6);
        private readonly AsyncRunner<ChangeEvent<string>> _nameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _frameDurationChangedRunner;

        public InspectorPrefabModeView(GameData gameData, LevelEditor levelEditor, LevelPrefabsService levelPrefabs,
            EditorSettings editorSettings, PrefabModeService prefabModeService, PrefabTimelineView prefabTimeline,
            ILocalizedText loc, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _levelPrefabs = levelPrefabs;
            _prefabModeService = prefabModeService;
            _prefabTimeline = prefabTimeline;

            _core = Root.Q<VisualElement>("prefab-mode-core");
            _brief = new BriefInfoView(Root, loc);
            _placeholder = Root.Q<VisualElement>("prefab-mode-placeholder");
            _prefabId = Root.Q<TextField>("prefab-mode-id");
            _name = Root.Q<TextField>("prefab-mode-name");
            _frameDuration = Root.Q<IntegerField>("prefab-mode-frame-length");
            _exit = Root.Q<Button>("prefab-mode-exit");
            _objectsList = Root.Q<VisualElement>("prefab-mode-objects-list");

            _prefabId.SetEnabled(false);
            _name.isDelayed = true;
            _frameDuration.isDelayed = true;

            _nameChangedRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _frameDurationChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnFrameDurationChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _exit.SubscribeCallback<ClickEvent>(_ => _prefabModeService.ExitPrefabMode()).AddTo(_disposables);
            _name.SubscribeCallbackValue(_nameChangedRunner.CallAsync).AddTo(_disposables);
            _frameDuration.SubscribeCallbackValue(_frameDurationChangedRunner.CallAsync).AddTo(_disposables);

            var refreshGate = new HiddenRefreshGate(Root, () =>
            {
                if (_prefabModeService.IsActive) RefreshFields();
            }).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);
            _prefabModeService.ModeChanged.Subscribe(_ => RefreshFields()).AddTo(_disposables);

            RefreshFields();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _brief.Dispose();
            _nameChangedRunner.Dispose();
            _frameDurationChangedRunner.Dispose();
        }

        private void RefreshFields()
        {
            var active = _prefabModeService.IsActive && _prefabModeService.ActivePrefab != null;
            _core.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            if (!active)
            {
                _brief.Clear();
                return;
            }

            var prefab = _prefabModeService.ActivePrefab;

            _brief.Set(BriefInfoFormatter.ForPrefabMode(prefab.Root.Name, prefab.Objects.Count));
            _prefabId.SetValueWithoutNotify(prefab.PrefabId.ToString());
            _name.SetValueWithoutNotify(prefab.Root.Name);
            _frameDuration.SetValueWithoutNotify(prefab.Root.Span.FrameDuration);

            // THE ROOT FIRST, and it is not one of Objects' entries - it is what they hang off
            // (see Prefab.Root). Listing it here as well as in the timeline is what makes it
            // reachable from the tab that describes the template.
            _objectsList.Clear();
            _objectsList.Add(CreateRow(prefab.Root));
            foreach (var obj in prefab.Objects.Values)
                _objectsList.Add(CreateRow(obj));
        }

        private VisualElement CreateRow(RectObject obj)
        {
            var button = new Button { text = $"{obj.Name} ({obj.ObjectId.value})" };
            button.AddToClassList("btn1");
            button.style.fontSize = 16;
            var objectId = obj.ObjectId;
            button.clicked += () => _prefabTimeline.SelectObject(objectId);
            return button;
        }

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return UniTask.CompletedTask;
            _levelPrefabs.RenamePrefab(prefab.PrefabId, _name.value);
            return UniTask.CompletedTask;
        }
        private UniTask OnFrameDurationChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return UniTask.CompletedTask;
            _levelPrefabs.SetFrameDuration(prefab.PrefabId,
                ValueFieldClamp.Apply(_frameDuration, FrameDurationRange, "Prefab.Root.Span"));
            return UniTask.CompletedTask;
        }
    }
}
