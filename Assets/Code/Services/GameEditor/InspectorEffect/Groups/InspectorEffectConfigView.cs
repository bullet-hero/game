using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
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
    /// EffectObject.HasStopLocalFrame/StopLocalFrame - the "Config" group foldout in the full
    /// effect editor (inspector-effect-tab). See InspectorEffectView (tab root) for the
    /// Bind/Unbind lifecycle this is driven by.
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

        private EffectObject _object;
        public bool IsBind => _object != null;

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

        public void Bind(EffectObject obj)
        {
            _object = obj;
            _foldout.style.display = DisplayStyle.Flex;
            Refresh();
        }
        public void Refresh()
        {
            if (!IsBind) return;
            _hasStopFrame.SetValueWithoutNotify(_object.HasStopLocalFrame);
            _stopFrame.SetValueWithoutNotify(_object.StopLocalFrame);
            _stopFrame.SetEnabled(_object.HasStopLocalFrame);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            _object = null;
            _foldout.style.display = DisplayStyle.None;
        }

        private void OnHasStopFrameChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;

            var operation = _operationPool.Get<OpLevelObjectEffectHasStopLocalFrame>();
            operation.Init(_object.ObjectId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }

        private UniTask OnStopFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            var value = Mathf.Max(_stopFrame.value, FrameRules.MinFrame);
            if (value == _object.StopLocalFrame)
            {
                _stopFrame.SetValueWithoutNotify(value);
                return UniTask.CompletedTask;
            }

            var operation = _operationPool.Get<OpLevelObjectEffectStopLocalFrame>();
            operation.Init(_object.ObjectId, value);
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
