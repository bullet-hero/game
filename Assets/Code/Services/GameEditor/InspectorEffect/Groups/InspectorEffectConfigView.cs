using System.Collections.Generic;
using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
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
    /// EffectData.HasStopLocalFrame/StopLocalFrame - the "Config" group foldout in the full
    /// effect editor (inspector-effect-tab). Bound by EffectId (resolved to EffectData via
    /// Level.Resources.Effects) rather than EffectObject. See InspectorEffectView (tab root) for
    /// the Bind/Unbind lifecycle this is driven by.
    /// Deferred mode (Bind's optional draft param, non-null when opened from EffectEditorView):
    /// field edits apply directly to the caller-owned draft EffectData instead of executing an
    /// OpLevelObjectEffectXxx operation - see ExecuteOrApply.
    /// </summary>
    public class InspectorEffectConfigView : IDisposable
    {
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;

        private readonly Foldout _foldout;
        private readonly Toggle _hasStopFrame;
        private static readonly ValueRange StopFrameRange =
            ValueRange.Of(EffectRules.StopLocalFrame_Min, EffectRules.StopLocalFrame_Max);

        private readonly IntegerField _stopFrame;

        private readonly AsyncRunner<ChangeEvent<int>> _stopFrameRunner;
        private readonly CompositeDisposable _disposables = new(4);

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        public InspectorEffectConfigView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _foldout = root.Q<Foldout>("effect-config-foldout");
            _hasStopFrame = root.Q<Toggle>("effect-config-has-stop-frame");
            _stopFrame = root.Q<IntegerField>("effect-config-stop-frame");
            _stopFrame.isDelayed = true;

            _stopFrameRunner = new AsyncRunner<ChangeEvent<int>>(OnStopFrameChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _hasStopFrame.SubscribeCallbackValue(OnHasStopFrameChanged).AddTo(_disposables);
            _stopFrame.SubscribeCallbackValue(_stopFrameRunner.CallAsync).AddTo(_disposables);

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-config-actions");
            var groupReset = actions?.Q<Button>("effect-config-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            InspectorRowActions.WrapField(_hasStopFrame,
                "hint_editor_inspector-effect_config-has-stop-frame", ResetHasStopFrame, _disposables);
            InspectorRowActions.WrapField(_stopFrame,
                "hint_editor_inspector-effect_config-stop-frame", ResetStopFrame, _disposables);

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

            _hasStopFrame.SetValueWithoutNotify(effectData.HasStopLocalFrame);
            _stopFrame.SetValueWithoutNotify(effectData.StopLocalFrame);
            _stopFrame.SetEnabled(effectData.HasStopLocalFrame);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _effectId = EffectId.Null;
            _effectIds.Clear();
            _draft = null;
            _foldout.style.display = DisplayStyle.None;
        }

        private void OnHasStopFrameChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            ExecuteOrApply<OpLevelObjectEffectHasStopLocalFrame>((operation, effectId) => operation.Init(effectId, evt.newValue));
        }

        private UniTask OnStopFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            // StopLocalFrame counts from the emitter's own start, so its bound is EffectRules'
            // rather than the level timeline's - the old Mathf.Max only held the floor.
            var value = ValueFieldClamp.Apply(_stopFrame, StopFrameRange, "Effect.StopLocalFrame");
            if (value == effectData.StopLocalFrame)
            {
                _stopFrame.SetValueWithoutNotify(value);
                return UniTask.CompletedTask;
            }

            // Bespoke LevelEditorOperation (not EditEffectResourceOperation<int>, see its own
            // comment - the runtime side needs Level.Settings.Framerate to convert frame->time) -
            // no ApplyTo to reuse, so deferred mode just writes the field on the draft directly,
            // same net effect as the operation's own Redo (minus the LevelState time conversion,
            // which EffectEditorView's atomic Save rebuilds from scratch anyway).
            if (_draft != null)
            {
                effectData.StopLocalFrame = value;
                return UniTask.CompletedTask;
            }

            var operation = _operationPool.Get<OpLevelObjectEffectStopLocalFrame>();
            operation.Init(_effectId, value);
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }

        /// <summary> Puts the stop-frame switch back to what the SDK ships. </summary>
        private void ResetHasStopFrame()
        {
            if (!IsBind) return;
            ExecuteOrApply<OpLevelObjectEffectHasStopLocalFrame>(
                (operation, effectId) => operation.Init(effectId, EffectRules.HasStopLocalFrame_Default));
            Refresh();
        }

        // Not routed through ExecuteOrApply, and it cannot be: OpLevelObjectEffectStopLocalFrame is
        // the bespoke one (it needs Level.Settings.Framerate to convert frame->time) and carries no
        // ApplyTo, so draft mode writes the field itself - exactly what OnStopFrameChanged already
        // does for a typed edit.

        /// <summary> Puts the stop frame back to what the SDK ships. </summary>
        private void ResetStopFrame()
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return;

            if (_draft != null) effectData.StopLocalFrame = EffectRules.StopLocalFrame_Default;
            else ExecuteStopFrame(null, EffectRules.StopLocalFrame_Default);
            Refresh();
        }

        // Both fields as ONE undo step. A group reset is one decision, and two steps would make
        // undoing it a thing the author has to do twice without being told so.

        /// <summary> Puts the whole group back to what the SDK ships. </summary>
        private void ResetGroup()
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return;

            if (_draft != null)
            {
                var operation = _operationPool.Get<OpLevelObjectEffectHasStopLocalFrame>();
                operation.Init(_effectId, EffectRules.HasStopLocalFrame_Default);
                operation.ApplyTo(_draft);
                _operationPool.Release(operation);
                effectData.StopLocalFrame = EffectRules.StopLocalFrame_Default;
                Refresh();
                return;
            }

            using (var group = _editor.BeginGroup(_operationPool, _gameData))
            {
                for (var i = 0; i < _effectIds.Count; i++)
                    group.Add<OpLevelObjectEffectHasStopLocalFrame>()
                        .Init(_effectIds[i], EffectRules.HasStopLocalFrame_Default);
                ExecuteStopFrame(group, EffectRules.StopLocalFrame_Default);
                group.Commit();
            }

            Refresh();
        }

        // One place that knows how the bespoke stop-frame operation is run, so the field reset and
        // the group reset cannot disagree about it. A null builder means "on its own".
        private void ExecuteStopFrame(GroupBuilder group, int value)
        {
            for (var i = 0; i < _effectIds.Count; i++)
            {
                if (group != null)
                {
                    group.Add<OpLevelObjectEffectStopLocalFrame>().Init(_effectIds[i], value);
                    continue;
                }

                var operation = _operationPool.Get<OpLevelObjectEffectStopLocalFrame>();
                operation.Init(_effectIds[i], value);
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
            _stopFrameRunner.Dispose();
        }
    }
}
