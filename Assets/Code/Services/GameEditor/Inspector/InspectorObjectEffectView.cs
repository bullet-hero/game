using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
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
    /// focuses the full tab; that tab's own "To Object" button returns here.
    /// </summary>
    public class InspectorObjectEffectView : BaseInspectorObjectView<EffectObject>
    {
        private readonly RegistryManager _registryManager;
        private readonly TextureSelectorView _textureSelector;
        private readonly EditorPanelsService _panels;

        private readonly Foldout _foldout;

        private readonly Button _hasStopTime;
        private readonly IntegerField _stopTime;

        private readonly IntegerField _particleCount;
        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly Button _parameters;

        private readonly AsyncRunner<ChangeEvent<int>> _stopTimeRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _particleCountRunner;

        public InspectorObjectEffectView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, RegistryManager registryManager,
            TextureSelectorView textureSelector, EditorPanelsService panels, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _registryManager = registryManager;
            _textureSelector = textureSelector;
            _panels = panels;

            _foldout = root.Q<Foldout>("inspector-effect-foldout");

            _hasStopTime = root.Q<Button>("inspector-effect-has-stop-time");
            _stopTime = root.Q<IntegerField>("inspector-effect-stop-time");
            _stopTime.isDelayed = true;

            _particleCount = root.Q<IntegerField>("inspector-effect-particle-count");
            _particleCount.isDelayed = true;
            _textureId = root.Q<Button>("inspector-effect-texture-id");
            _texturePreview = root.Q<Image>("inspector-effect-texture-preview");

            _parameters = root.Q<Button>("inspector-effect-parameters");

            _stopTimeRunner = new AsyncRunner<ChangeEvent<int>>(OnStopTimeChanged, editorSettings.DirtyFieldDelay);
            _particleCountRunner = new AsyncRunner<ChangeEvent<int>>(OnParticleCountChanged, editorSettings.DirtyFieldDelay);

            Hide();
        }

        protected override void BindImpl()
        {
            RefreshFields();
            _hasStopTime.SubscribeCallback<ClickEvent>(OnHasStopTimeClicked).AddTo(BindDisposables);
            _stopTime.SubscribeCallbackValue(_stopTimeRunner.CallAsync).AddTo(BindDisposables);
            _particleCount.SubscribeCallbackValue(_particleCountRunner.CallAsync).AddTo(BindDisposables);
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(BindDisposables);
            _parameters.SubscribeCallback<ClickEvent>(OnParametersClicked).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            _hasStopTime.SetCheckedPseudoState(Object.HasStopLocalFrame);
            _stopTime.SetValueWithoutNotify(Object.StopLocalFrame);
            _stopTime.SetEnabled(Object.HasStopLocalFrame);

            _particleCount.SetValueWithoutNotify((int)Object.Core.ParticleCount);

            _textureId.text = $"TextureId={Object.Core.TextureResourceId}";
            if (_registryManager.Textures.Indexes.TryGetValue(new TextureResourceId(Object.Core.TextureResourceId), out var entry))
            {
                var uv = entry.Item3;
                _texturePreview.image = null;
                _texturePreview.image = entry.Item2;
                _texturePreview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            else
            {
                _texturePreview.image = null;
            }
        }

        private void OnHasStopTimeClicked(ClickEvent evt)
        {
            var operation = OperationPool.Get<OpLevelObjectEffectHasStopLocalFrame>();
            operation.Init(Object.ObjectId, !Object.HasStopLocalFrame);
            Editor.Execute(operation, GameData);
        }

        private UniTask OnStopTimeChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var value = Mathf.Max(_stopTime.value, FrameRules.MinFrame);
            if (value == Object.StopLocalFrame)
            {
                _stopTime.SetValueWithoutNotify(value);
                return UniTask.CompletedTask;
            }

            var operation = OperationPool.Get<OpLevelObjectEffectStopLocalFrame>();
            operation.Init(Object.ObjectId, value);
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }

        private UniTask OnParticleCountChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var value = (uint)Mathf.Clamp(_particleCount.value, (int)EffectRules.Core.ParticleCount_Min, (int)EffectRules.Core.ParticleCount_Max);
            if (value == Object.Core.ParticleCount)
            {
                _particleCount.SetValueWithoutNotify((int)value);
                return UniTask.CompletedTask;
            }

            var operation = OperationPool.Get<OpLevelObjectEffectParticleCount>();
            operation.Init(Object.ObjectId, value);
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }

        private void OnTextureIdClicked(ClickEvent evt)
        {
            _textureSelector.Open(new TextureResourceId(Object.Core.TextureResourceId), OnTexturePicked);
        }
        private void OnTexturePicked(TextureResourceId textureResourceId)
        {
            if (textureResourceId.value == Object.Core.TextureResourceId) return;

            var uv = _registryManager.Textures.Indexes.TryGetValue(textureResourceId, out var entry) ? entry.Item3 : default;
            var operation = OperationPool.Get<OpLevelObjectEffectTextureResourceId>();
            operation.Init(Object.ObjectId, textureResourceId.value, uv);
            Editor.Execute(operation, GameData);
        }

        private void OnParametersClicked(ClickEvent evt) => _panels.SetRightPanelTab(RightPanelTab.Effect);

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
