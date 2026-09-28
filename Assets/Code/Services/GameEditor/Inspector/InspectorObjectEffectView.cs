using System.Threading;
using System.Collections.Generic;
using System;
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
using BH.Services.GameEditor.Models.Search;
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
using BH.Services.Shared.Search.Models;
using BH.Shared.Localization;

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
        private readonly SearchPickerView _picker;
        private readonly LibraryPickStaging _libraryPicks;
        private readonly EditorPanelsService _panels;
        private readonly ReferenceNameService _names;
        private readonly LevelEffectsService _effects;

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
            GameResources gameResources, SearchPickerView picker, LevelEffectsService effects,
            EditorPanelsService panels, ReferenceNameService names, ILocalizedText loc,
            LibraryPickStaging libraryPicks, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, loc, root)
        {
            _libraryPicks = libraryPicks;
            _gameResources = gameResources;
            _effects = effects;
            _registryManager = registryManager;
            _picker = picker;
            _panels = panels;
            _names = names;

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

            _parameters = root.Q<Button>("inspector-effect-to-effect");

            _effectIdOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-effect-effect-id-override"), ModificationFields.EffectId);

            _stopTimeRunner = new AsyncRunner<ChangeEvent<int>>(OnStopTimeChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _particleCountRunner = new AsyncRunner<ChangeEvent<int>>(OnParticleCountChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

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
            RefreshOnEveryEdit(RefreshFields);
        }

        protected override void UnbindImpl()
        {
        }

        private readonly List<EffectId> _distinctEffectIds = new();
        private readonly List<EffectData> _distinctEffectDatas = new();

        private bool TryGetEffectData(out EffectData effectData)
            => TryGetEffectData(Object == null ? default : Object.EffectId, out effectData);

        private bool TryGetEffectData(EffectId effectId, out EffectData effectData)
        {
            effectData = null;
            return GameData.ValidLevel && GameData.Level.Resources.Effects.TryGetValue(effectId, out effectData);
        }

        // Every field below the EffectId row edits the shared EffectData RESOURCE, not the object -
        // OpLevelObjectEffectXxx is keyed by EffectId and intentionally reaches every EffectObject
        // pointing at it. So the fan-out targets are the DISTINCT EffectIds of the selection: five
        // objects sharing one preset is one operation, not five identical writes and five children
        // in the undo step. Only the EffectId row itself is a per-object edit.
        private List<EffectId> DistinctEffectIds()
        {
            _distinctEffectIds.Clear();
            var objects = Objects;
            for (var i = 0; i < objects.Count; i++)
            {
                var id = objects[i].EffectId;
                if (!_distinctEffectIds.Contains(id)) _distinctEffectIds.Add(id);
            }

            return _distinctEffectIds;
        }

        private List<EffectData> DistinctEffectDatas()
        {
            _distinctEffectDatas.Clear();
            foreach (var id in DistinctEffectIds())
                if (TryGetEffectData(id, out var data))
                    _distinctEffectDatas.Add(data);
            return _distinctEffectDatas;
        }

        private bool ExecuteForEachEffect<TOperation>(Func<TOperation, EffectId, bool> init)
            where TOperation : LevelEditorOperation
            => Editor.ExecuteForEach(OperationPool, GameData, DistinctEffectIds(), init);

        private void RefreshFields()
        {
            var objects = Objects;
            if (objects.Count == 0) return;

            MixedValueUI.Write(_effectId, !MixedValue.AllEqual(objects, o => o.EffectId),
                _names.Format(Loc.Get("field_common_effect"), Object.EffectId));
            _effectIdOverride.Refresh(ObjectIds);

            var datas = DistinctEffectDatas();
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

            MixedValueUI.Write(_nameField, !MixedValue.AllEqual(datas, d => d.Name), effectData.Name);

            var stopAgrees = MixedValue.AllEqual(datas, d => d.HasStopLocalFrame);
            _hasStopTime.SetCheckedPseudoState(effectData.HasStopLocalFrame);
            MixedValueUI.Set(_hasStopTime, !stopAgrees);

            MixedValueUI.Write(_stopTime, !MixedValue.AllEqual(datas, d => d.StopLocalFrame),
                effectData.StopLocalFrame);
            // Editable while the presets disagree about the flag: with several bound, "some have a
            // stop time" still leaves a value worth typing for the ones that do.
            _stopTime.SetEnabled(effectData.HasStopLocalFrame || !stopAgrees);

            MixedValueUI.Write(_particleCount, !MixedValue.AllEqual(datas, d => d.Core.ParticleCount),
                (int)effectData.Core.ParticleCount);

            var shapeAgrees = MixedValue.AllEqual(datas, d => d.Core.ParticleShapeId);
            MixedValueUI.Write(_shapeId, !shapeAgrees,
                _names.Format(Loc.Get("field_common_shape"), effectData.Core.ParticleShapeId));
            _shapePreview.SetTriangles(shapeAgrees
                ? ShapePreviewUtils.GetTriangles(_gameResources, GameData, effectData.Core.ParticleShapeId)
                : null);

            var textureAgrees = MixedValue.AllEqual(datas, d => d.Core.TextureResourceId);
            MixedValueUI.Write(_textureId, !textureAgrees,
                _names.Format(Loc.Get("field_common_texture"), effectData.Core.TextureResourceId));
            if (!textureAgrees)
            {
                _texturePreview.image = null;
            }
            else if (_registryManager.Textures.Indexes.TryGetValue(effectData.Core.TextureResourceId, out var entry))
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

        // The picker can MINT one, because this is the field that is empty the moment an effect
        // object is created: a fresh EffectObject points at no preset, and every route to making one
        // ran through Level Settings > Effects and back. Creating from here lands the new preset on
        // the object in the same gesture - the create commits its own operation and the pick commits
        // OpLevelObjectEffectId on top of it, which is two undo steps because they are two edits.
        // NONE IS AN ANSWER HERE, not the absence of one. An EffectObject holding EffectId.Null is
        // legal authored data - a group node that emits nothing, which is what BuildInstancesJob
        // means by "any id not registered is valid, not missing data" - and without this option the
        // field was one-way: once an effect had been picked, nothing in the picker could take it
        // back off. The option is the CALLER's rather than the provider's, the same way the Shape
        // and Texture rows below decide it, because a generator parameter asking for an effect is
        // not obliged to accept one.
        private void OnEffectIdClicked(ClickEvent evt) => _picker.Open(SearchPickerRequest.For(
            SearchDomain.Effect, SearchPayload.Of(Object.EffectId),
            payload => OnEffectPicked(payload.AsEffectId()),
            extraOptions: new[]
            {
                new SearchFixedOption("editor_search-option_none", SearchPayload.Of(EffectId.Null),
                    !Object.EffectId.IsEnabled(), "editor_search-option_no-effect"),
            },
            onCreate: () => SearchPayload.Of(_effects.AddEffect(LevelEffectsService.DefaultName)),
            createLabelKey: "editor_search-picker_create-effect"));

        private void OnEffectPicked(EffectId effectId)
        {
            if (_libraryPicks.NeedsImport(effectId))
            {
                PickEffectFromLibrary(effectId).Forget();
                return;
            }

            ExecuteForAll<OpLevelObjectEffectId>((operation, obj) =>
            {
                if (obj.EffectId == effectId) return false;
                operation.Init(obj.ObjectId, effectId);
                return true;
            });
        }

        // A library effect is imported in the same undo step as the assignment - see LibraryPickStaging.
        private async UniTaskVoid PickEffectFromLibrary(EffectId picked)
        {
            using var builder = Editor.BeginGroup(OperationPool, GameData);
            if (await _libraryPicks.Stage(picked, builder) is not { } effectId) return;

            var objects = Objects;
            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                if (obj.EffectId == effectId) continue;
                builder.Add<OpLevelObjectEffectId>().Init(obj.ObjectId, effectId);
            }

            builder.Commit();
        }

        private void OnNameChanged(ChangeEvent<string> evt)
        {
            var value = evt.newValue;
            ExecuteForEachEffect<OpLevelObjectEffectName>((operation, effectId) =>
            {
                if (!TryGetEffectData(effectId, out var data) || data.Name == value) return false;
                operation.Init(effectId, value);
                return true;
            });
        }

        // Follows the REPRESENTATIVE preset, so one click means one thing for the whole selection
        // rather than flipping each preset independently - "turn stop times off" has to reach the
        // ones that were already off too, or a second click would be needed to finish the job.
        private void OnHasStopTimeClicked(ClickEvent evt)
        {
            if (!TryGetEffectData(out var representative)) return;
            var target = !representative.HasStopLocalFrame;

            ExecuteForEachEffect<OpLevelObjectEffectHasStopLocalFrame>((operation, effectId) =>
            {
                if (!TryGetEffectData(effectId, out var data) || data.HasStopLocalFrame == target) return false;
                operation.Init(effectId, target);
                return true;
            });
        }

        private UniTask OnStopTimeChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            // Same bound InspectorEffectConfigView applies - this box is the quick-params duplicate
            // of that one, so the two must not disagree about what is allowed.
            var value = ValueFieldClamp.Apply(_stopTime, StopFrameRange, "Effect.StopLocalFrame");
            _stopTime.SetValueWithoutNotify(value);

            ExecuteForEachEffect<OpLevelObjectEffectStopLocalFrame>((operation, effectId) =>
            {
                if (!TryGetEffectData(effectId, out var data) || data.StopLocalFrame == value) return false;
                operation.Init(effectId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }

        private UniTask OnParticleCountChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            var value = (uint)Mathf.Clamp(_particleCount.value, (int)EffectRules.Core.ParticleCount_Min,
                (int)EffectRules.Core.ParticleCount_Max);
            _particleCount.SetValueWithoutNotify((int)value);

            ExecuteForEachEffect<OpLevelObjectEffectParticleCount>((operation, effectId) =>
            {
                if (!TryGetEffectData(effectId, out var data) || data.Core.ParticleCount == value) return false;
                operation.Init(effectId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }

        // Both rows allow None, for two different reasons: a None shape draws no particles at all
        // (the quad is ShapeId.Square.Fill, the field's default), a None texture is the default and draws
        // an untextured particle - see EffectRules.Core.
        private void OnShapeIdClicked(ClickEvent evt)
        {
            if (!TryGetEffectData(out var effectData)) return;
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
            ExecuteForEachEffect<OpLevelObjectEffectParticleShapeId>((operation, effectId) =>
            {
                if (!TryGetEffectData(effectId, out var data) || data.Core.ParticleShapeId == shapeId) return false;
                operation.Init(effectId, shapeId);
                return true;
            });
        }

        private void OnTextureIdClicked(ClickEvent evt)
        {
            if (!TryGetEffectData(out var effectData)) return;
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
            // Full cell when the texture never loaded - a zero rect would sample nothing at all.
            _registryManager.Textures.TryGetTextureUV(textureResourceId, out var uv);

            ExecuteForEachEffect<OpLevelObjectEffectTextureResourceId>((operation, effectId) =>
            {
                if (!TryGetEffectData(effectId, out var data)
                    || data.Core.TextureResourceId == textureResourceId) return false;
                operation.Init(effectId, textureResourceId, uv);
                return true;
            });
        }

        private void OnParametersClicked(ClickEvent evt) => _panels.SetRightPanelTab(RightPanelTab.Effect);

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}