using Unity.Collections;
using BH.GameEditor.Composites.Fields;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Shared.Localization;
using BH.Services.GameEditor.InspectorEffect.Groups;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorEffect
{
    /// <summary>
    /// Root of the full effect parameter editor (inspector-effect-tab) - Bind/Unbind pattern like
    /// InspectorView/InspectorKeyView, but driven directly by SelectionService and only ever binds
    /// while the current selection resolves to an EffectObject. Every group is its own
    /// simultaneously-visible child view/Foldout (unlike InspectorKeyView's exactly-one-active-
    /// track routing) - Config/Core/Forces so far; Shape/Angle/Scale/Color are a much larger,
    /// separate polymorphic pass (see InspectorEffect/Groups/* for the shared shape to extend).
    /// "To Object" mirrors InspectorObjectEffectView's own "Parameters" button (Inspector/, the
    /// small duplicate-params box in the Object tab), going the other way - both just call
    /// EditorPanelsService.SetRightPanelTab.
    /// </summary>
    public class InspectorEffectView : View
    {
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly EditorPanelsService _panels;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly BriefInfoView _brief;
        private readonly TextField _nameField;
        private readonly Button _toObject;

        private readonly InspectorEffectConfigView _configView;
        private readonly InspectorEffectCoreView _coreView;
        private readonly InspectorEffectForcesView _forcesView;
        private readonly InspectorEffectShapeView _shapeView;
        private readonly InspectorEffectAngleView _angleView;
        private readonly InspectorEffectScaleView _scaleView;
        private readonly InspectorEffectColorView _colorView;

        private readonly CompositeDisposable _disposables = new(8);

        private readonly List<EffectObject> _boundObjects = new();
        private readonly List<EffectId> _effectIds = new();

        private IVisualElementScheduledItem _pendingRebind;

        public InspectorEffectView(GameData gameData, SelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings settings, EditorPanelsService panels,
            RegistryManager registryManager, GameResources gameResources,
            SearchPickerView picker, ReferenceNameService names,
            CurveEditorView curveEditor, GradientEditorView gradientEditor, ThemeRefSelectorView themeRefSelector,
            VisualElement root,
            ILocalizedText loc, LocalizedBinder binder) : base(root)
        {
            _gameData = gameData;
            _selection = selection;
            _editor = editor;
            _operationPool = operationPool;
            _panels = panels;

            _core = root.Q<VisualElement>("effect-core");
            _core.style.display = DisplayStyle.None; // hidden until Bind() - nothing selected yet
            _placeholder = root.Q<VisualElement>("effect-placeholder");
            _placeholder.style.display = DisplayStyle.Flex;
            _brief = new BriefInfoView(root, loc);
            _nameField = root.Q<TextField>("effect-name");
            _nameField.isDelayed = true;
            _toObject = root.Q<Button>("effect-to-object");

            _configView = new InspectorEffectConfigView(root, settings, editor, operationPool, gameData);
            _coreView = new InspectorEffectCoreView(root, settings, registryManager, picker, names,
                editor, operationPool, gameData, gameResources, loc);
            _forcesView = new InspectorEffectForcesView(root, settings, editor, operationPool, gameData, loc);
            _shapeView = new InspectorEffectShapeView(root, settings, editor, operationPool, gameData, loc, binder);
            _angleView = new InspectorEffectAngleView(root, settings, editor, operationPool, gameData, curveEditor, loc, binder);
            _scaleView = new InspectorEffectScaleView(root, settings, editor, operationPool, gameData, curveEditor, loc, binder);
            _colorView = new InspectorEffectColorView(root, settings, editor, operationPool, gameData, gradientEditor, themeRefSelector, loc, binder);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // OnChanged, not OnAdd/OnRemove: SelectionService.ReaffirmSelection re-emits OnAdd for
            // the WHOLE selection after every operation, so a per-id bind path rebinds N times per
            // edit. The rebind is additionally coalesced onto the next frame, so the DeselectAll +
            // N x Select storm an Undo produces costs one rebind rather than N + 1.
            _selection.OnChanged.Subscribe(_ => MarkDirty()).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
            _toObject.SubscribeCallback<ClickEvent>(OnToObjectClicked).AddTo(_disposables);
            _nameField.SubscribeCallbackValue(OnNameChanged).AddTo(_disposables);

            Rebind(); // a selection can already exist by the time this view initializes
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _pendingRebind?.Pause();
            _pendingRebind = null;
            _disposables.Dispose();
            _brief.Dispose();
            _configView.Dispose();
            _coreView.Dispose();
            _forcesView.Dispose();
            _shapeView.Dispose();
            _angleView.Dispose();
            _scaleView.Dispose();
            _colorView.Dispose();
        }

        private void MarkDirty()
        {
            _pendingRebind?.Pause();
            _pendingRebind = Root.schedule.Execute(Rebind);
        }

        // Targets are the DISTINCT EffectIds of the selected EffectObjects, not the objects: every
        // field below the id row edits the shared EffectData RESOURCE, and OpLevelObjectEffectXxx
        // already reaches every object pointing at it. Five objects sharing one preset is one
        // target, not five.
        private void Rebind()
        {
            _pendingRebind?.Pause();
            _pendingRebind = null;

            _boundObjects.Clear();
            _effectIds.Clear();

            if (_gameData.Level != null && _gameData.LevelState.Initialized)
            {
                using var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
                foreach (var objectId in ids)
                {
                    // Read the type off the model directly, not LevelState.Instances.ObjectTypes - an
                    // inner template object selected while in Prefab Mode has no LevelState entry at
                    // all (see BH.Core.Services.PrefabMaterializer) - same reasoning as InspectorView.
                    if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var obj)) continue;
                    if (obj.GetModelType() != ObjectType.EffectObject) continue;

                    var effectObject = (EffectObject)obj;
                    _boundObjects.Add(effectObject);
                    if (!_effectIds.Contains(effectObject.EffectId)) _effectIds.Add(effectObject.EffectId);
                }
            }

            BindGroups();
        }

        private void BindGroups()
        {
            var any = _boundObjects.Count > 0;
            _core.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;

            if (!any)
            {
                UnbindCurrent();
                return;
            }

            // A coarse marker rather than a per-field dash, and deliberately so: every control below
            // belongs to a whole preset, and two different presets disagree about all of it at once -
            // "these are not the same preset" is the honest thing to say, and the fields go on
            // showing the representative's real values so an edit still has a baseline to start from.
            MixedValueUI.Set(_core, _effectIds.Count > 1);

            RefreshBriefInfo(_boundObjects[0]);
            RefreshName(_boundObjects[0]);

            _configView.Bind(_effectIds);
            _coreView.Bind(_effectIds);
            _forcesView.Bind(_effectIds);
            _shapeView.Bind(_effectIds);
            _angleView.Bind(_effectIds);
            _scaleView.Bind(_effectIds);
            _colorView.Bind(_effectIds);
        }
        private void UnbindCurrent()
        {
            _brief.Clear();
            _nameField.SetValueWithoutNotify(string.Empty);
            MixedValueUI.Set(_core, false);

            _configView.Unbind();
            _coreView.Unbind();
            _forcesView.Unbind();
            _shapeView.Unbind();
            _angleView.Unbind();
            _scaleView.Unbind();
            _colorView.Unbind();
        }

        // Any edit (including from InspectorObjectEffectView's own quick-params box, or Undo/Redo)
        // must refresh every field here too - both views act on the very same EffectObject.
        private void OnOperationApplied(LevelEditorOperation operation)
        {
            if (_boundObjects.Count == 0) return;
            Rebind();
        }

        // The PRESET's name rather than the object's, because that is what this tab is about and
        // what the status underneath is about: an EffectObject pointing at an EffectId the level
        // does not carry looks exactly like one that resolves, and nothing else on screen says so.
        private void RefreshBriefInfo(EffectObject obj)
        {
            var hasEffectData = _gameData.Level.Resources.Effects.TryGetValue(obj.EffectId, out var effectData);
            _brief.Set(BriefInfoFormatter.ForEffects(_boundObjects, _effectIds.Count,
                hasEffectData ? effectData.Name : null, hasEffectData));
        }

        private void RefreshName(EffectObject obj)
        {
            var hasEffectData = _gameData.Level.Resources.Effects.TryGetValue(obj.EffectId, out var effectData);
            _nameField.SetEnabled(hasEffectData);
            MixedValueUI.Write(_nameField, _effectIds.Count > 1,
                hasEffectData ? effectData.Name : string.Empty);
        }
        private void OnNameChanged(ChangeEvent<string> evt)
        {
            if (_effectIds.Count == 0) return;
            var value = evt.newValue;

            _editor.ExecuteForEach<OpLevelObjectEffectName, EffectId>(_operationPool, _gameData, _effectIds,
                (operation, effectId) =>
                {
                    if (!_gameData.Level.Resources.Effects.TryGetValue(effectId, out var effectData)
                        || effectData.Name == value) return false;
                    operation.Init(effectId, value);
                    return true;
                });
        }

        private void OnToObjectClicked(ClickEvent evt) => _panels.SetRightPanelTab(RightPanelTab.Object);
    }
}
