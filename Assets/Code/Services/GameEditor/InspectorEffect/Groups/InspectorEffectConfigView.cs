using System;
using System.Threading;
using BH.GameEditor;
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
    /// </summary>
    public class InspectorEffectConfigView : IDisposable
    {
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;

        private readonly Foldout _foldout;
        private readonly Toggle _hasStopFrame;
        private readonly IntegerField _stopFrame;

        private readonly AsyncRunner<ChangeEvent<int>> _stopFrameRunner;
        private readonly CompositeDisposable _disposables = new(4);

        private EffectId _effectId = EffectId.Null;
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

            _stopFrameRunner = new AsyncRunner<ChangeEvent<int>>(OnStopFrameChanged, settings.DirtyFieldDelay);

            _hasStopFrame.SubscribeCallbackValue(OnHasStopFrameChanged).AddTo(_disposables);
            _stopFrame.SubscribeCallbackValue(_stopFrameRunner.CallAsync).AddTo(_disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        private bool TryGetEffectData(out EffectData effectData)
        {
            effectData = null;
            return _gameData.ValidLevel && _gameData.Level.Resources.Effects.TryGetValue(_effectId, out effectData);
        }

        public void Bind(EffectId effectId)
        {
            _effectId = effectId;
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
            _foldout.style.display = DisplayStyle.None;
        }

        private void OnHasStopFrameChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            var operation = _operationPool.Get<OpLevelObjectEffectHasStopLocalFrame>();
            operation.Init(_effectId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }

        private UniTask OnStopFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind || !TryGetEffectData(out var effectData)) return UniTask.CompletedTask;

            var value = Mathf.Max(_stopFrame.value, FrameRules.MinFrame);
            if (value == effectData.StopLocalFrame)
            {
                _stopFrame.SetValueWithoutNotify(value);
                return UniTask.CompletedTask;
            }

            var operation = _operationPool.Get<OpLevelObjectEffectStopLocalFrame>();
            operation.Init(_effectId, value);
            _editor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _stopFrameRunner.Dispose();
        }
    }
}
