using System;
using System.Threading;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorEffect.Groups
{
    /// <summary>
    /// EffectObject.Core group - Render/Loop/ParticleCount/LifetimeBounds/ParticlePivot/
    /// TextureResourceId. LifetimeBounds and ParticlePivot are plain IVector2 on the SDK side
    /// (ParticlePivot via the Alignment wrapper) so they reuse Vector2ValueView unmodified, same
    /// as Position/Scale/etc. keyframes. TextureResourceId mirrors InspectorTextureView's own
    /// texture-id button + preview. See InspectorEffectView (tab root) for the Bind/Unbind
    /// lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectCoreView : IDisposable
    {
        private readonly RegistryManager _registryManager;
        private readonly TextureSelectorView _textureSelector;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;

        private readonly Foldout _foldout;
        private readonly Toggle _render;
        private readonly Toggle _loop;
        private readonly IntegerField _particleCount;
        private readonly Vector2ValueView _lifetimeBounds;
        private readonly Vector2ValueView _particlePivot;
        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly AsyncRunner<ChangeEvent<int>> _particleCountRunner;
        private readonly CompositeDisposable _disposables = new(8);

        private EffectObject _object;
        public bool IsBind => _object != null;

        public InspectorEffectCoreView(VisualElement root, EditorSettings settings, RegistryManager registryManager,
            TextureSelectorView textureSelector, LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _registryManager = registryManager;
            _textureSelector = textureSelector;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _foldout = root.Q<Foldout>("effect-core-foldout");
            _render = root.Q<Toggle>("effect-core-render");
            _loop = root.Q<Toggle>("effect-core-loop");
            _particleCount = root.Q<IntegerField>("effect-core-particle-count");
            _particleCount.isDelayed = true;
            _textureId = root.Q<Button>("effect-core-texture-id");
            _texturePreview = root.Q<Image>("effect-core-texture-preview");

            _lifetimeBounds = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            root.Q<VisualElement>("effect-core-lifetime-bounds").Add(_lifetimeBounds);
            _particlePivot = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            root.Q<VisualElement>("effect-core-particle-pivot").Add(_particlePivot);

            _particleCountRunner = new AsyncRunner<ChangeEvent<int>>(OnParticleCountChanged, settings.DirtyFieldDelay);

            _render.SubscribeCallbackValue(OnRenderChanged).AddTo(_disposables);
            _loop.SubscribeCallbackValue(OnLoopChanged).AddTo(_disposables);
            _particleCount.SubscribeCallbackValue(_particleCountRunner.CallAsync).AddTo(_disposables);
            _lifetimeBounds.ValueChanged.Subscribe(OnLifetimeBoundsChanged).AddTo(_disposables);
            _particlePivot.ValueChanged.Subscribe(OnParticlePivotChanged).AddTo(_disposables);
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(_disposables);
            _disposables.Add(_particleCountRunner);

            _foldout.style.display = DisplayStyle.None;
        }

        public void Bind(EffectObject obj)
        {
            _object = obj;
            _foldout.style.display = DisplayStyle.Flex;
            Refresh();
        }
        public void Refresh()
        {
            if (!IsBind) return;

            _render.SetValueWithoutNotify(_object.Core.Render);
            _loop.SetValueWithoutNotify(_object.Core.Loop);
            _particleCount.SetValueWithoutNotify((int)_object.Core.ParticleCount);
            _lifetimeBounds.Bind(_object.Core.LifetimeBounds);
            _particlePivot.Bind(_object.Core.ParticlePivot.Value);

            _textureId.text = $"TextureId={_object.Core.TextureResourceId}";
            if (_registryManager.Textures.Indexes.TryGetValue(new TextureResourceId(_object.Core.TextureResourceId), out var entry))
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
        public void Unbind()
        {
            if (!IsBind) return;
            _object = null;
            _foldout.style.display = DisplayStyle.None;
            _lifetimeBounds.Unbind();
            _particlePivot.Unbind();
        }

        private void OnRenderChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            var operation = _operationPool.Get<OpLevelObjectEffectRender>();
            operation.Init(_object.ObjectId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }
        private void OnLoopChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            var operation = _operationPool.Get<OpLevelObjectEffectLoop>();
            operation.Init(_object.ObjectId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }
        private UniTask OnParticleCountChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            var value = (uint)Mathf.Clamp(_particleCount.value, (int)EffectRules.Core.ParticleCount_Min, (int)EffectRules.Core.ParticleCount_Max);
            if (value == _object.Core.ParticleCount)
            {
                _particleCount.SetValueWithoutNotify((int)value);
                return UniTask.CompletedTask;
            }

            var operation = _operationPool.Get<OpLevelObjectEffectParticleCount>();
            operation.Init(_object.ObjectId, value);
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
        private void OnLifetimeBoundsChanged(IVector2 value)
        {
            if (!IsBind) return;
            var operation = _operationPool.Get<OpLevelObjectEffectLifetimeBounds>();
            operation.Init(_object.ObjectId, value);
            _editor.Execute(operation, _gameData);
        }
        private void OnParticlePivotChanged(IVector2 value)
        {
            if (!IsBind) return;
            var operation = _operationPool.Get<OpLevelObjectEffectParticlePivot>();
            operation.Init(_object.ObjectId, value);
            _editor.Execute(operation, _gameData);
        }
        private void OnTextureIdClicked(ClickEvent evt)
        {
            if (!IsBind) return;
            _textureSelector.Open(new TextureResourceId(_object.Core.TextureResourceId), OnTexturePicked);
        }
        private void OnTexturePicked(TextureResourceId textureResourceId)
        {
            if (!IsBind || textureResourceId.value == _object.Core.TextureResourceId) return;

            var uv = _registryManager.Textures.Indexes.TryGetValue(textureResourceId, out var entry) ? entry.Item3 : default;
            var operation = _operationPool.Get<OpLevelObjectEffectTextureResourceId>();
            operation.Init(_object.ObjectId, textureResourceId.value, uv);
            _editor.Execute(operation, _gameData);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _lifetimeBounds.Dispose();
            _particlePivot.Dispose();
        }
    }
}
