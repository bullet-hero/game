using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    /// <summary>
    /// Small "at a glance" effect params box in the Object tab (inspector-effect-foldout) - the
    /// most commonly-tweaked fields only (stop time / particle count / texture), duplicating a
    /// subset of what the full InspectorEffectView (inspector-effect-tab) covers. "Parameters"
    /// focuses the full tab; that tab's own "To Object" button returns here. Fields read/write
    /// EffectData resolved via Object.EffectId (Level.Resources.Effects) - EffectData is a
    /// shared resource, not this EffectObject's own data - the box disables itself when the id
    /// doesn't resolve to anything editable (unset, or a game-defined preset).
    /// </summary>
    public class InspectorObjectEffectView : BaseInspectorObjectView<EffectObject>
    {
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly TextureSelectorView _textureSelector;
        private readonly ShapeSelectorView _shapeSelector;
        private readonly EffectSelectorView _effectSelector;
        private readonly EditorPanelsService _panels;

        private readonly Foldout _foldout;

        private readonly Button _effectId;
        private readonly TextField _nameField;

        private readonly Button _hasStopTime;
        private static readonly ValueRange StopFrameRange =
            ValueRange.Of(EffectRules.StopLocalFrame_Min, EffectRules.StopLocalFrame_Max);

        private readonly IntegerField _stopTime;

        private readonly IntegerField _particleCount;
        private readonly Button _shapeId;
        private readonly ShapePreviewCanvas _shapePreview;
        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly Button _parameters;

        private readonly OverrideToggle _effectIdOverride;

        private readonly AsyncRunner<ChangeEvent<int>> _stopTimeRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _particleCountRunner;

        public InspectorObjectEffectView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, RegistryManager registryManager,
            GameResources gameResources, TextureSelectorView textureSelector,
            ShapeSelectorView shapeSelector, EffectSelectorView effectSelector,
            EditorPanelsService panels, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _gameResources = gameResources;
            _registryManager = registryManager;
            _textureSelector = textureSelector;
            _shapeSelector = shapeSelector;
            _effectSelector = effectSelector;
            _panels = panels;

            _foldout = root.Q<Foldout>("inspector-effect-foldout");

            _effectId = root.Q<Button>("inspector-effect-effect-id");
            _nameField = root.Q<TextField>("inspector-effect-name");
            _nameField.isDelayed = true;

            _hasStopTime = root.Q<Button>("inspector-effect-has-stop-time");
            _stopTime = root.Q<IntegerField>("inspector-effect-stop-time");
            _stopTime.isDelayed = true;

            _particleCount = root.Q<IntegerField>("inspector-effect-particle-count");
            _particleCount.isDelayed = true;
            _textureId = root.Q<Button>("inspector-effect-texture-id");
            _texturePreview = root.Q<Image>("inspector-effect-texture-preview");

            _shapeId = root.Q<Button>("inspector-effect-shape-id");
            _shapePreview = new ShapePreviewCanvas(editorSettings);
            _shapePreview.style.width = Length.Percent(100);
            _shapePreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("inspector-effect-shape-preview").Add(_shapePreview);

            _parameters = root.Q<Button>("inspector-effect-parameters");

            _effectIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-effect-effect-id-override"), Names.EffectId);

            _stopTimeRunner = new AsyncRunner<ChangeEvent<int>>(OnStopTimeChanged, editorSettings.DirtyFieldDelay);
            _particleCountRunner = new AsyncRunner<ChangeEvent<int>>(OnParticleCountChanged, editorSettings.DirtyFieldDelay);

            Hide();
        }

        protected override void BindImpl()
        {
            RefreshFields();
            _effectId.SubscribeCallback<ClickEvent>(OnEffectIdClicked).AddTo(BindDisposables);
            _nameField.SubscribeCallbackValue(OnNameChanged).AddTo(BindDisposables);
            _hasStopTime.SubscribeCallback<ClickEvent>(OnHasStopTimeClicked).AddTo(BindDisposables);
            _stopTime.SubscribeCallbackValue(_stopTimeRunner.CallAsync).AddTo(BindDisposables);
            _particleCount.SubscribeCallbackValue(_particleCountRunner.CallAsync).AddTo(BindDisposables);
            _shapeId.SubscribeCallback<ClickEvent>(OnShapeIdClicked).AddTo(BindDisposables);
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(BindDisposables);
            _parameters.SubscribeCallback<ClickEvent>(OnParametersClicked).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private bool TryGetEffectData(out EffectData effectData)
        {
            effectData = null;
            return GameData.ValidLevel && GameData.Level.Resources.Effects.TryGetValue(Object.EffectId, out effectData);
        }

        private void RefreshFields()
        {
            _effectId.text = $"EffectId={Object.EffectId.value}";
            _effectIdOverride.Refresh(Object.ObjectId);

            if (!TryGetEffectData(out var effectData))
            {
                _nameField.SetEnabled(false);
                _hasStopTime.SetEnabled(false);
                _stopTime.SetEnabled(false);
                _particleCount.SetEnabled(false);
                _shapeId.SetEnabled(false);
                _textureId.SetEnabled(false);
                return;
            }
            _nameField.SetEnabled(true);
            _hasStopTime.SetEnabled(true);
            _stopTime.SetEnabled(true);
            _particleCount.SetEnabled(true);
            _shapeId.SetEnabled(true);
            _textureId.SetEnabled(true);

            _nameField.SetValueWithoutNotify(effectData.Name);

            _hasStopTime.SetCheckedPseudoState(effectData.HasStopLocalFrame);
            _stopTime.SetValueWithoutNotify(effectData.StopLocalFrame);
            _stopTime.SetEnabled(effectData.HasStopLocalFrame);

            _particleCount.SetValueWithoutNotify((int)effectData.Core.ParticleCount);

            _shapeId.text = ReferenceLabels.Format("Shape", effectData.Core.ParticleShapeId);
            _shapePreview.SetTriangles(ShapePreviewUtils.GetTriangles(_gameResources, GameData, effectData.Core.ParticleShapeId));

            _textureId.text = ReferenceLabels.Format("Texture", effectData.Core.TextureResourceId);
            if (_registryManager.Textures.Indexes.TryGetValue(effectData.Core.TextureResourceId, out var entry))
            {
                var uv = entry.UV;
                _texturePreview.image = null;
                _texturePreview.image = entry.Texture;
                _texturePreview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            else
            {
                _texturePreview.image = null;
            }
        }

        private void OnEffectIdClicked(ClickEvent evt) => _effectSelector.Open(Object.EffectId, OnEffectPicked);
        private void OnEffectPicked(EffectId effectId)
        {
            if (effectId == Object.EffectId) return;

            var operation = OperationPool.Get<OpLevelObjectEffectId>();
            operation.Init(Object.ObjectId, effectId);
            Editor.Execute(operation, GameData);
        }

        private void OnNameChanged(ChangeEvent<string> evt)
        {
            if (!TryGetEffectData(out var effectData) || evt.newValue == effectData.Name) return;

            var operation = OperationPool.Get<OpLevelObjectEffectName>();
            operation.Init(Object.EffectId, evt.newValue);
            Editor.Execute(operation, GameData);
        }

        private void OnHasStopTimeClicked(ClickEvent evt)
        {
            if (!TryGetEffectData(out var effectData)) return;

            var operation = OperationPool.Get<OpLevelObjectEffectHasStopLocalFrame>();
            operation.Init(Object.EffectId, !effectData.HasStopLocalFrame);
            Editor.Execute(operation, GameData);
        }

        private UniTask OnStopTimeChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            // Same bound InspectorEffectConfigView applies - this box is the quick-params duplicate
            // of that one, so the two must not disagree about what is allowed.
            var value = ValueFieldClamp.Apply(_stopTime, StopFrameRange, "Effect.StopLocalFrame");
            if (value == effectData.StopLocalFrame)
            {
                _stopTime.SetValueWithoutNotify(value);
                return UniTask.CompletedTask;
            }

            var operation = OperationPool.Get<OpLevelObjectEffectStopLocalFrame>();
            operation.Init(Object.EffectId, value);
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }

        private UniTask OnParticleCountChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            var value = (uint)Mathf.Clamp(_particleCount.value, (int)EffectRules.Core.ParticleCount_Min, (int)EffectRules.Core.ParticleCount_Max);
            if (value == effectData.Core.ParticleCount)
            {
                _particleCount.SetValueWithoutNotify((int)value);
                return UniTask.CompletedTask;
            }

            var operation = OperationPool.Get<OpLevelObjectEffectParticleCount>();
            operation.Init(Object.EffectId, value);
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }

        // Both rows allow None, for two different reasons: a None shape draws no particles at all
        // (the quad is ShapeId.Square, the field's default), a None texture is the default and draws
        // an untextured particle - see EffectRules.Core.
        private void OnShapeIdClicked(ClickEvent evt)
        {
            if (!TryGetEffectData(out var effectData)) return;
            _shapeSelector.Open(effectData.Core.ParticleShapeId, OnShapePicked, allowNone: true);
        }
        private void OnShapePicked(ShapeId shapeId)
        {
            if (!TryGetEffectData(out var effectData) || shapeId == effectData.Core.ParticleShapeId) return;

            var operation = OperationPool.Get<OpLevelObjectEffectParticleShapeId>();
            operation.Init(Object.EffectId, shapeId);
            Editor.Execute(operation, GameData);
        }

        private void OnTextureIdClicked(ClickEvent evt)
        {
            if (!TryGetEffectData(out var effectData)) return;
            _textureSelector.Open(effectData.Core.TextureResourceId, OnTexturePicked, allowNone: true);
        }
        private void OnTexturePicked(TextureResourceId textureResourceId)
        {
            if (!TryGetEffectData(out var effectData) || textureResourceId == effectData.Core.TextureResourceId) return;

            // Full cell when the texture never loaded - a zero rect would sample nothing at all.
            _registryManager.Textures.TryGetTextureUV(textureResourceId, out var uv);
            var operation = OperationPool.Get<OpLevelObjectEffectTextureResourceId>();
            operation.Init(Object.EffectId, textureResourceId, uv);
            Editor.Execute(operation, GameData);
        }

        private void OnParametersClicked(ClickEvent evt) => _panels.SetRightPanelTab(RightPanelTab.Effect);

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
