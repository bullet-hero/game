using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Shared.Localization;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.InspectorEffect.Groups
{
    /// <summary>
    /// EffectData.Core group - Render/Loop/ParticleCount/LifetimeBounds/ParticlePivot/
    /// ParticleShapeId/TextureResourceId. LifetimeBounds and ParticlePivot are plain IVector2 on the SDK side
    /// (ParticlePivot via the Alignment wrapper) so they reuse Vector2ValueView unmodified, same
    /// as Position/Scale/etc. keyframes. TextureResourceId mirrors InspectorShapeView's own
    /// texture-id button + preview. Bound by EffectId (resolved to EffectData via
    /// Level.Resources.Effects) rather than EffectObject - EffectData is a shared resource, not
    /// per-object-instance data - see InspectorEffectView (tab root) for the Bind/Unbind
    /// lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectCoreView : IDisposable
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly RegistryManager _registryManager;
        private readonly SearchPickerView _picker;
        private readonly ReferenceNameService _names;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;

        private readonly Foldout _foldout;
        private readonly Toggle _render;
        private readonly Toggle _loop;
        private readonly IntegerField _particleCount;
        private readonly Vector2ValueView _lifetimeBounds;
        private readonly Vector2ValueView _particlePivot;
        private readonly ILocalizedText _text;

        private readonly Button _shapeId;
        private readonly ShapePreviewCanvas _shapePreview;
        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly AsyncRunner<ChangeEvent<int>> _particleCountRunner;
        private readonly CompositeDisposable _disposables = new(8);

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        public InspectorEffectCoreView(VisualElement root, EditorSettings settings, RegistryManager registryManager,
            SearchPickerView picker, ReferenceNameService names, LevelEditor editor,
            OperationPool operationPool, GameData gameData, GameResources gameResources, ILocalizedText text)
        {
            _text = text;
            _gameData = gameData;
            _gameResources = gameResources;
            _registryManager = registryManager;
            _picker = picker;
            _names = names;
            _editor = editor;
            _operationPool = operationPool;

            _foldout = root.Q<Foldout>("effect-core-foldout");
            _render = root.Q<Toggle>("effect-core-render");
            _loop = root.Q<Toggle>("effect-core-loop");
            _particleCount = root.Q<IntegerField>("effect-core-particle-count");
            _particleCount.isDelayed = true;
            _textureId = root.Q<Button>("effect-core-texture-id");
            _texturePreview = root.Q<Image>("effect-core-texture-preview");

            _shapeId = root.Q<Button>("effect-core-shape-id");
            _shapePreview = new ShapePreviewCanvas(settings);
            _shapePreview.style.width = Length.Percent(100);
            _shapePreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("effect-core-shape-preview").Add(_shapePreview);

            _lifetimeBounds = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text,
                ValueRange.Of(EffectRules.Core.LifetimeBounds_Min, EffectRules.Core.LifetimeBounds_Max, 0f, "s"),
                "Effect.LifetimeBounds") { style = { flexGrow = 1 } };
            root.Q<VisualElement>("effect-core-lifetime-bounds").Add(_lifetimeBounds);
            _particlePivot = new Vector2ValueView(settings.Templates.Vector2ValueView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay, text,
                ValueRange.Of(ValueRules.MinAlignment, ValueRules.MaxAlignment),
                "Effect.ParticlePivot") { style = { flexGrow = 1 } };
            root.Q<VisualElement>("effect-core-particle-pivot").Add(_particlePivot);

            _particleCountRunner = new AsyncRunner<ChangeEvent<int>>(OnParticleCountChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _render.SubscribeCallbackValue(OnRenderChanged).AddTo(_disposables);
            _loop.SubscribeCallbackValue(OnLoopChanged).AddTo(_disposables);
            _particleCount.SubscribeCallbackValue(_particleCountRunner.CallAsync).AddTo(_disposables);
            _lifetimeBounds.ValueChanged.Subscribe(OnLifetimeBoundsChanged).AddTo(_disposables);
            _particlePivot.ValueChanged.Subscribe(OnParticlePivotChanged).AddTo(_disposables);
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(_disposables);
            _shapeId.SubscribeCallback<ClickEvent>(OnShapeIdClicked).AddTo(_disposables);
            _disposables.Add(_particleCountRunner);

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-core-actions");
            var groupReset = actions?.Q<Button>("effect-core-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            InspectorRowActions.WrapField(_render,
                "hint_editor_inspector-effect_core-render", ResetRender, _disposables);
            InspectorRowActions.WrapField(_loop,
                "hint_editor_inspector-effect_core-loop", ResetLoop, _disposables);
            InspectorRowActions.WrapField(_particleCount,
                "hint_editor_inspector-effect_core-particle-count", ResetParticleCount, _disposables);
            InspectorRowActions.WrapField(_lifetimeBounds,
                "hint_editor_inspector-effect_core-lifetime-bounds", ResetLifetimeBounds, _disposables);
            InspectorRowActions.WrapField(_particlePivot,
                "hint_editor_inspector-effect_core-particle-pivot", ResetParticlePivot, _disposables);
            InspectorRowActions.WrapField(_shapeId,
                "hint_editor_inspector-effect_core-shape-id", ResetShapeId, _disposables);
            InspectorRowActions.WrapField(_textureId,
                "hint_editor_inspector-effect_core-texture-id", ResetTextureId, _disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        private bool TryGetEffectData(out EffectData effectData)
        {
            if (_draft != null)
            {
                effectData = _draft;
                return true;
            }
            effectData = null;
            return _gameData.ValidLevel && _gameData.Level.Resources.Effects.TryGetValue(_effectId, out effectData);
        }

        public void Bind(IReadOnlyList<EffectId> effectIds, EffectData draft = null)
        {
            _effectIds.Clear();
            if (effectIds != null) _effectIds.AddRange(effectIds);
            _effectId = _effectIds.Count > 0 ? _effectIds[0] : EffectId.Null;
            _draft = draft;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            Refresh();
        }
        public void Refresh()
        {
            if (!IsBind) return;
            if (!TryGetEffectData(out var effectData))
            {
                _foldout.SetEnabled(false);
                return;
            }
            _foldout.SetEnabled(true);

            _render.SetValueWithoutNotify(effectData.Core.Render);
            _loop.SetValueWithoutNotify(effectData.Core.Loop);
            _particleCount.SetValueWithoutNotify((int)effectData.Core.ParticleCount);
            _lifetimeBounds.Bind(effectData.Core.LifetimeBounds);
            _particlePivot.Bind(effectData.Core.ParticlePivot.Value);

            _shapeId.text = _names.Format(_text.Get("field_common_shape"), effectData.Core.ParticleShapeId);
            _shapePreview.SetTriangles(ShapePreviewUtils.GetTriangles(_gameResources, _gameData, effectData.Core.ParticleShapeId));

            _textureId.text = _names.Format(_text.Get("field_common_texture"), effectData.Core.TextureResourceId);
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
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _effectId = EffectId.Null;
            _effectIds.Clear();
            _draft = null;
            _foldout.style.display = DisplayStyle.None;
            _lifetimeBounds.Unbind();
            _particlePivot.Unbind();
        }

        private void OnRenderChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectRender>((operation, effectId) => operation.Init(effectId, evt.newValue));
        }
        private void OnLoopChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectLoop>((operation, effectId) => operation.Init(effectId, evt.newValue));
        }
        private UniTask OnParticleCountChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            var value = (uint)Mathf.Clamp(_particleCount.value, (int)EffectRules.Core.ParticleCount_Min, (int)EffectRules.Core.ParticleCount_Max);
            if (value == effectData.Core.ParticleCount)
            {
                _particleCount.SetValueWithoutNotify((int)value);
                return UniTask.CompletedTask;
            }

            ExecuteOrApply<OpLevelObjectEffectParticleCount>((operation, effectId) => operation.Init(effectId, value));
            return UniTask.CompletedTask;
        }
        private void OnLifetimeBoundsChanged(IVector2 value)
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectLifetimeBounds>((operation, effectId) => operation.Init(effectId, value));
        }
        private void OnParticlePivotChanged(IVector2 value)
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectParticlePivot>((operation, effectId) => operation.Init(effectId, value));
        }
        // allowNone: Null draws no particles at all, which is a legal authored state - the quad is
        // ShapeId.Square.Fill and is the default, not None. See EffectObjectCore.ParticleShapeId.
        private void OnShapeIdClicked(ClickEvent evt)
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return;
            _picker.Open(SearchPickerRequest.For(SearchDomain.Shape,
                SearchPayload.Of(effectData.Core.ParticleShapeId),
                payload => OnShapePicked(payload.AsShapeId()),
                extraOptions: new[]
                {
                    new SearchFixedOption("editor_search-option_none", SearchPayload.Of(ShapeId.Null),
                        !effectData.Core.ParticleShapeId.IsEnabled(), "editor_search-option_no-silhouette"),
                }, offerLibrary: false));
        }
        private void OnShapePicked(ShapeId shapeId)
        {
            if (!IsBind || !TryGetEffectData(out var effectData) || shapeId == effectData.Core.ParticleShapeId) return;

            ExecuteOrApply<OpLevelObjectEffectParticleShapeId>((operation, effectId) => operation.Init(effectId, shapeId));
            Refresh();
        }
        private void OnTextureIdClicked(ClickEvent evt)
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return;
            // Null is this field's default now - an untextured particle - so the picker has to be
            // able to get back to it (same call ShapeObject's texture row makes).
            _picker.Open(SearchPickerRequest.For(SearchDomain.Texture,
                SearchPayload.Of(effectData.Core.TextureResourceId),
                payload => OnTexturePicked(payload.AsTextureResourceId()),
                extraOptions: new[]
                {
                    new SearchFixedOption("editor_search-option_none", SearchPayload.Of(TextureResourceId.Null),
                        !effectData.Core.TextureResourceId.IsValid(), "editor_search-option_unpainted-particles"),
                }));
        }
        private void OnTexturePicked(TextureResourceId textureResourceId)
        {
            if (!IsBind || !TryGetEffectData(out var effectData) || textureResourceId == effectData.Core.TextureResourceId) return;

            // Full cell when the texture never loaded - a zero rect would sample nothing at all.
            _registryManager.Textures.TryGetTextureUV(textureResourceId, out var uv);

            // Bespoke LevelEditorOperation (not EditEffectResourceOperation<TValue>, see its own
            // comment) - no ApplyTo to reuse, so deferred mode just writes both fields on the draft
            // directly, same net effect as the operation's own Redo.
            if (_draft != null)
            {
                effectData.Core.TextureResourceId = textureResourceId;
                return;
            }

            var operation = _operationPool.Get<OpLevelObjectEffectTextureResourceId>();
            operation.Init(_effectId, textureResourceId, uv);
            _editor.Execute(operation, _gameData);
        }

        // Every reset writes the SDK's own default through the SAME path a typed edit takes, so
        // draft mode, the per-preset fan-out and the undo entry are all whatever they already were.
        // The texture operation is the exception and says so where it is.

        private void ResetRender()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectRender>(
                (operation, effectId) => operation.Init(effectId, EffectRules.Core.Render_Default));
            Refresh();
        }
        private void ResetLoop()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectLoop>(
                (operation, effectId) => operation.Init(effectId, EffectRules.Core.Loop_Default));
            Refresh();
        }
        private void ResetParticleCount()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectParticleCount>(
                (operation, effectId) => operation.Init(effectId, EffectRules.Core.ParticleCount_Default));
            Refresh();
        }
        private void ResetLifetimeBounds()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectLifetimeBounds>(
                (operation, effectId) => operation.Init(effectId, DefaultLifetimeBounds()));
            Refresh();
        }
        private void ResetParticlePivot()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectParticlePivot>(
                (operation, effectId) => operation.Init(effectId, DefaultParticlePivot()));
            Refresh();
        }
        private void ResetShapeId()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectParticleShapeId>(
                (operation, effectId) => operation.Init(effectId, EffectRules.Core.ParticleShapeId_Default));
            Refresh();
        }

        // The texture operation is the bespoke one - it carries the UV alongside the id and has no
        // ApplyTo - so this repeats OnTexturePicked's own two branches rather than routing through
        // ExecuteOrApply, which cannot express it.
        private void ResetTextureId()
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return;

            var value = EffectRules.Core.TextureResourceId_Default;
            _registryManager.Textures.TryGetTextureUV(value, out var uv);

            if (_draft != null) effectData.Core.TextureResourceId = value;
            else ExecuteTextureId(null, value, uv);
            Refresh();
        }

        // Every field as ONE undo step. A group reset is one decision, and seven steps would make
        // undoing it seven presses the author was never told about.
        private void ResetGroup()
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return;

            var texture = EffectRules.Core.TextureResourceId_Default;
            _registryManager.Textures.TryGetTextureUV(texture, out var uv);

            if (_draft != null)
            {
                ApplyToDraft<OpLevelObjectEffectRender>(o => o.Init(_effectId, EffectRules.Core.Render_Default));
                ApplyToDraft<OpLevelObjectEffectLoop>(o => o.Init(_effectId, EffectRules.Core.Loop_Default));
                ApplyToDraft<OpLevelObjectEffectParticleCount>(o => o.Init(_effectId, EffectRules.Core.ParticleCount_Default));
                ApplyToDraft<OpLevelObjectEffectLifetimeBounds>(o => o.Init(_effectId, DefaultLifetimeBounds()));
                ApplyToDraft<OpLevelObjectEffectParticlePivot>(o => o.Init(_effectId, DefaultParticlePivot()));
                ApplyToDraft<OpLevelObjectEffectParticleShapeId>(o => o.Init(_effectId, EffectRules.Core.ParticleShapeId_Default));
                effectData.Core.TextureResourceId = texture;
                Refresh();
                return;
            }

            using (var group = _editor.BeginGroup(_operationPool, _gameData))
            {
                for (var i = 0; i < _effectIds.Count; i++)
                {
                    var effectId = _effectIds[i];
                    group.Add<OpLevelObjectEffectRender>().Init(effectId, EffectRules.Core.Render_Default);
                    group.Add<OpLevelObjectEffectLoop>().Init(effectId, EffectRules.Core.Loop_Default);
                    group.Add<OpLevelObjectEffectParticleCount>().Init(effectId, EffectRules.Core.ParticleCount_Default);
                    group.Add<OpLevelObjectEffectLifetimeBounds>().Init(effectId, DefaultLifetimeBounds());
                    group.Add<OpLevelObjectEffectParticlePivot>().Init(effectId, DefaultParticlePivot());
                    group.Add<OpLevelObjectEffectParticleShapeId>().Init(effectId, EffectRules.Core.ParticleShapeId_Default);
                }
                ExecuteTextureId(group, texture, uv);
                group.Commit();
            }

            Refresh();
        }

        // A fresh instance per call rather than a shared static: these are polymorphic Values and
        // the model keeps whichever instance it is handed, so one shared object would put the same
        // reference into several presets.
        private static IVector2 DefaultLifetimeBounds() =>
            new Vector2Value(EffectRules.Core.LifetimeBounds_X_Default, EffectRules.Core.LifetimeBounds_Y_Default);
        private static IVector2 DefaultParticlePivot() =>
            new Vector2Value(EffectRules.Core.Pivot_X_Default, EffectRules.Core.Pivot_Y_Default);

        private void ApplyToDraft<TOperation>(Action<TOperation> init)
            where TOperation : LevelEditorOperation, IEffectResourceOperation
        {
            var operation = _operationPool.Get<TOperation>();
            init(operation);
            operation.ApplyTo(_draft);
            _operationPool.Release(operation);
        }

        // One place that knows how the bespoke texture operation is run, so the field reset and the
        // group reset cannot disagree about it. A null builder means "on its own".
        private void ExecuteTextureId(GroupBuilder group, TextureResourceId value, float4 uv)
        {
            for (var i = 0; i < _effectIds.Count; i++)
            {
                if (group != null)
                {
                    group.Add<OpLevelObjectEffectTextureResourceId>().Init(_effectIds[i], value, uv);
                    continue;
                }

                var operation = _operationPool.Get<OpLevelObjectEffectTextureResourceId>();
                operation.Init(_effectIds[i], value, uv);
                _editor.Execute(operation, _gameData);
            }
        }

        // One operation per DISTINCT EffectId, as a single undo step. The targets are presets, not
        // objects: OpLevelObjectEffectXxx is keyed by EffectId and already reaches every
        // EffectObject pointing at it, so five selected objects sharing one preset must produce ONE
        // operation - five would be five identical writes and five children in the undo step for
        // one logical edit.
        //
        // Draft mode is unchanged and deliberately single-target: the resource editor edits one
        // copy before Save, and there is no selection behind it at all.
        private void ExecuteOrApply<TOperation>(Action<TOperation, EffectId> init)
            where TOperation : LevelEditorOperation, IEffectResourceOperation
        {
            if (_draft != null)
            {
                var operation = _operationPool.Get<TOperation>();
                init(operation, _effectId);
                operation.ApplyTo(_draft);
                _operationPool.Release(operation);
                return;
            }

            _editor.ExecuteForEach(_operationPool, _gameData, _effectIds, init);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _lifetimeBounds.Dispose();
            _particlePivot.Dispose();
        }
    }
}
