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
using BH.Services.GameEditor.InspectorEffect.Groups;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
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
        private readonly Label _briefInfo;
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

        private ObjectId _boundObjectId = ObjectId.Null;
        private bool IsBound => _boundObjectId.IsValid();

        public InspectorEffectView(GameData gameData, SelectionService selection, LevelEditor editor,
            OperationPool operationPool, EditorSettings settings, EditorPanelsService panels,
            RegistryManager registryManager, GameResources gameResources,
            TextureSelectorView textureSelector, ShapeSelectorView shapeSelector,
            CurveEditorView curveEditor, GradientEditorView gradientEditor, ThemeRefSelectorView themeRefSelector,
            VisualElement root) : base(root)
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
            _briefInfo = root.Q<Label>("brief-info");
            _nameField = root.Q<TextField>("effect-name");
            _nameField.isDelayed = true;
            _toObject = root.Q<Button>("effect-to-object");

            _configView = new InspectorEffectConfigView(root, settings, editor, operationPool, gameData);
            _coreView = new InspectorEffectCoreView(root, settings, registryManager, textureSelector, shapeSelector,
                editor, operationPool, gameData, gameResources);
            _forcesView = new InspectorEffectForcesView(root, settings, editor, operationPool, gameData);
            _shapeView = new InspectorEffectShapeView(root, settings, editor, operationPool, gameData);
            _angleView = new InspectorEffectAngleView(root, settings, editor, operationPool, gameData, curveEditor);
            _scaleView = new InspectorEffectScaleView(root, settings, editor, operationPool, gameData, curveEditor);
            _colorView = new InspectorEffectColorView(root, settings, editor, operationPool, gameData, gradientEditor, themeRefSelector);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _selection.OnAdd.Subscribe(OnSelectionAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnSelectionRemove).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
            _toObject.SubscribeCallback<ClickEvent>(OnToObjectClicked).AddTo(_disposables);
            _nameField.SubscribeCallbackValue(OnNameChanged).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _configView.Dispose();
            _coreView.Dispose();
            _forcesView.Dispose();
            _shapeView.Dispose();
            _angleView.Dispose();
            _scaleView.Dispose();
            _colorView.Dispose();
        }

        private void OnSelectionAdd(ObjectId objectId)
        {
            if (_gameData.Level == null || !_gameData.LevelState.Initialized) return;
            // Read the type off the model directly, not LevelState.Instances.ObjectTypes - an inner
            // template object selected while in Prefab Mode has no LevelState entry at all (see
            // BH.Core.Services.PrefabMaterializer's own doc comment on why materialization is
            // edit-time only) - same reasoning as InspectorView.OnAdd.
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var obj)) return;
            if (obj.GetModelType() != ObjectType.EffectObject) return;

            UnbindCurrent();
            _boundObjectId = objectId;
            var effectObject = (EffectObject)obj;

            _core.style.display = DisplayStyle.Flex;
            _placeholder.style.display = DisplayStyle.None;
            RefreshBriefInfo(effectObject);
            RefreshName(effectObject);

            _configView.Bind(effectObject.EffectId);
            _coreView.Bind(effectObject.EffectId);
            _forcesView.Bind(effectObject.EffectId);
            _shapeView.Bind(effectObject.EffectId);
            _angleView.Bind(effectObject.EffectId);
            _scaleView.Bind(effectObject.EffectId);
            _colorView.Bind(effectObject.EffectId);
        }
        private void OnSelectionRemove(ObjectId objectId)
        {
            if (_boundObjectId != objectId) return;
            UnbindCurrent();
        }
        private void UnbindCurrent()
        {
            if (!IsBound) return;
            _boundObjectId = ObjectId.Null;
            _core.style.display = DisplayStyle.None;
            _placeholder.style.display = DisplayStyle.Flex;
            _briefInfo.text = string.Empty;
            _nameField.SetValueWithoutNotify(string.Empty);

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
            if (!IsBound) return;
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(_boundObjectId, out var obj)) return;

            var effectObject = (EffectObject)obj;
            RefreshBriefInfo(effectObject);
            RefreshName(effectObject);
            _configView.Refresh();
            _coreView.Refresh();
            _forcesView.Refresh();
            _shapeView.Refresh();
            _angleView.Refresh();
            _scaleView.Refresh();
            _colorView.Refresh();
        }

        private void RefreshBriefInfo(EffectObject obj) => _briefInfo.text = $"{obj.Name} (id={obj.ObjectId.value})";

        private void RefreshName(EffectObject obj)
        {
            var hasEffectData = _gameData.Level.Resources.Effects.TryGetValue(obj.EffectId, out var effectData);
            _nameField.SetEnabled(hasEffectData);
            _nameField.SetValueWithoutNotify(hasEffectData ? effectData.Name : string.Empty);
        }
        private void OnNameChanged(ChangeEvent<string> evt)
        {
            if (!IsBound) return;
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(_boundObjectId, out var obj)) return;

            var effectObject = (EffectObject)obj;
            if (!_gameData.Level.Resources.Effects.TryGetValue(effectObject.EffectId, out var effectData) || evt.newValue == effectData.Name) return;

            var operation = _operationPool.Get<OpLevelObjectEffectName>();
            operation.Init(effectObject.EffectId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }

        private void OnToObjectClicked(ClickEvent evt) => _panels.SetRightPanelTab(RightPanelTab.Object);
    }
}
