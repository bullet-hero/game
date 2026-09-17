using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.GameEditor.Services.Search;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.GamePlayer;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using UnityEngine.UIElements;
using BH.Shared.Localization;
using BH.Shared.Profiling;

namespace BH.Services.GameEditor.Inspector
{
    // Rebinds off the whole selection once, rather than binding per OnAdd. Two reasons, and the
    // second is not optional:
    //
    // Multi-editing needs the set, not the last id - binding per OnAdd was "last one wins" and made
    // an inspector that silently ignored everything but the most recently clicked object.
    //
    // And OnAdd does not mean "newly selected": SelectionService.ReaffirmSelection re-emits it for
    // the ENTIRE selection after every single operation, so a per-id bind path runs N times per
    // edit. SelectionService.OnChanged is the "the set really changed" channel, and the rebind is
    // additionally coalesced onto the next frame so the DeselectAll + N x Select storm that
    // EditorExtensions.ApplySelectionSnapshot produces on an Undo costs one rebind, not N + 1.

    public class InspectorView : View
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly CompositeDisposable _disposables;

        private readonly InspectorRectView _rectView;
        private readonly InspectorShapeView _shapeView;
        private readonly InspectorObjectEffectView _effectView;
        private readonly InspectorTextView _textView;
        private readonly InspectorPrefabView _prefabView;
        private readonly InspectorResolvedView _resolvedView;

        private readonly VisualElement _scrollView;
        private readonly VisualElement _placeholder;

        private readonly List<ObjectId> _selectedIds = new();
        private readonly List<RectObject> _all = new();
        private readonly Dictionary<ObjectType, List<RectObject>> _byType = new();
        private readonly List<ShapeObject> _shapes = new();
        private readonly List<EffectObject> _effects = new();
        private readonly List<TextObject> _texts = new();
        private readonly List<PrefabObject> _prefabs = new();

        private IVisualElementScheduledItem _pendingRebind;

        public InspectorView(GameData gameData, SelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings editorSettings, SearchPickerView picker,
            PrefabModeService prefabModeService, PlayData playData, PlayerService playerService,
            LevelPlayer player, KeySelectionService keySelection, SearchNavigationService navigation,
            StringLocalizedEditorView stringLocalizedEditorView,
            RegistryManager registryManager, GameResources gameResources, EditorPanelsService panels,
            FrameSpanContextService spanContext, ReferenceNameService names, LevelEffectsService effects,
            ILocalizedText text, FileLoaderService fileLoader,
            LevelPrefabsService prefabs, PrefabFlattenService prefabFlatten, PrefabPackService prefabPack,
            UserLogger logger, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _selection = selection;
            _disposables = new CompositeDisposable(8);

            _rectView = new InspectorRectView(editor, operationPool, editorSettings, gameData, selection, picker,
                prefabModeService, prefabs, spanContext, text, root);
            _shapeView = new InspectorShapeView(editor, operationPool, editorSettings, gameData, registryManager,
                gameResources, picker, names, fileLoader, text, root);
            _effectView = new InspectorObjectEffectView(editor, operationPool, editorSettings, gameData,
                registryManager, gameResources, picker, effects, panels, names, text, root);
            _textView = new InspectorTextView(editor, operationPool, editorSettings, gameData,
                stringLocalizedEditorView, picker, names, root, text);
            _prefabView = new InspectorPrefabView(editor, operationPool, editorSettings, gameData,
                picker, prefabModeService, selection, names, prefabs, prefabFlatten, logger, text, root);
            _resolvedView = new InspectorResolvedView(editor, operationPool, editorSettings, gameData,
                playData, playerService, player, keySelection, navigation, panels, prefabModeService,
                text, root);

            _scrollView = root.Q<VisualElement>("inspector-scrollview");
            _placeholder = root.Q<VisualElement>("inspector-object-placeholder");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _selection.OnChanged.Subscribe(_ => MarkDirty()).AddTo(_disposables);

            _rectView.Initialize();
            _shapeView.Initialize();
            _effectView.Initialize();
            _textView.Initialize();
            _prefabView.Initialize();
            _resolvedView.Initialize();

            _rectView.AddTo(_disposables);
            _shapeView.AddTo(_disposables);
            _effectView.AddTo(_disposables);
            _textView.AddTo(_disposables);
            _prefabView.AddTo(_disposables);
            _resolvedView.AddTo(_disposables);

            Rebind(); // a selection can already exist by the time this view initializes
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _pendingRebind?.Pause();
            _pendingRebind = null;
            _disposables.Dispose();
        }

        private void MarkDirty()
        {
            _pendingRebind?.Pause();
            _pendingRebind = Root.schedule.Execute(Rebind);
        }

        private void Rebind()
        {
            using var _ = Profile.InspectorRebind();

            _pendingRebind?.Pause();
            _pendingRebind = null;

            _selectedIds.Clear();
            using (var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp))
            {
                foreach (var id in ids) _selectedIds.Add(id);
            }

            SelectionBuckets.Split(_gameData.ActiveObjectScope, _selectedIds, _all, _byType);
            BindBuckets();
        }

        private void BindBuckets()
        {
            UpdateSelectionVisibility(_all.Count > 0);

            if (_all.Count == 0)
            {
                UnbindAll();
                return;
            }

            // Every object gets the shared Rect fields; each type foldout gets only its own kind.
            _rectView.Bind(_all);
            _resolvedView.Bind(_all);
            _shapeView.Bind(SelectionBuckets.Typed(_byType, ObjectType.ShapeObject, _shapes));
            _effectView.Bind(SelectionBuckets.Typed(_byType, ObjectType.EffectObject, _effects));
            _textView.Bind(SelectionBuckets.Typed(_byType, ObjectType.TextObject, _texts));
            _prefabView.Bind(SelectionBuckets.Typed(_byType, ObjectType.PrefabObject, _prefabs));
        }

        private void UpdateSelectionVisibility(bool hasSelection)
        {
            _scrollView.style.display = hasSelection ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = hasSelection ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary> Direct entry point for PrefabTimelineView - bypasses SelectionService entirely
        /// (Prefab Mode never shares selection with the rest of the editor). </summary>
        public void BindPrefabObject(RectObject obj)
        {
            // Drop any rebind still queued from before Prefab Mode opened - it would read
            // SelectionService (empty in Prefab Mode) a frame later and clear what this just bound.
            _pendingRebind?.Pause();
            _pendingRebind = null;

            _selectedIds.Clear();
            _selectedIds.Add(obj.ObjectId);
            SelectionBuckets.Split(_gameData.ActiveObjectScope, _selectedIds, _all, _byType);
            BindBuckets();
        }

        public void UnbindPrefabObject()
        {
            _pendingRebind?.Pause();
            _pendingRebind = null;

            _selectedIds.Clear();
            _all.Clear();
            foreach (var bucket in _byType.Values) bucket.Clear();
            BindBuckets();
        }

        private void UnbindAll()
        {
            _resolvedView.Unbind();
            _textView.Unbind();
            _effectView.Unbind();
            _shapeView.Unbind();
            _prefabView.Unbind();
            _rectView.Unbind();
        }
    }
}