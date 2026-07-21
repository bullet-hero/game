using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Events;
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

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Hand-rolled leaf for GameEvents.Themes - ThemeKeyframe.ThemeId is edited as a plain
    /// IntegerField index, same convention Color4ValueView/Color3ValueView already use for their ColorThemeRef panel
    /// (no dedicated modal picker for theme references anywhere in this codebase yet).
    /// </summary>
    public class InspectorEventKeyThemeView : IInspectorEventKeyTrackView
    {
        private readonly Foldout _foldout;
        private readonly IntegerField _themeIndex;

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly AsyncRunner<ChangeEvent<int>> _fieldRunner;
        private readonly CompositeDisposable _disposables = new(2);

        private int _frame;
        private EaseType _ease;

        public bool IsBind { get; private set; }
        public bool HasEase => true;
        public EaseType CurrentEase => _ease;

        public InspectorEventKeyThemeView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-theme-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _themeIndex = new IntegerField("Theme Index") { isDelayed = true };
            _themeIndex.AddToClassList("field1");
            _foldout.Add(_themeIndex);

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _fieldRunner = new AsyncRunner<ChangeEvent<int>>(OnFieldChanged, settings.DirtyFieldDelay);
            _themeIndex.SubscribeCallbackValue(_fieldRunner.CallAsync).AddTo(_disposables);
        }

        public void Bind(int frame)
        {
            var list = _gameData.Level.Game.Events.Themes;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;

            var keyframe = list[index];
            _frame = frame;
            _ease = keyframe.Ease;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            _themeIndex.SetValueWithoutNotify(keyframe.ThemeId.value);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _foldout.style.display = DisplayStyle.None;
        }

        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            Execute();
        }

        private UniTask OnFieldChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!IsBind) return UniTask.CompletedTask;

            // Reads _themeIndex.value (live field), NOT evt.newValue - same reasoning Color4ValueView's
            // own ColorThemeRef panel follows (ChangeEvent<T> is pooled/reset by dispatch-end).
            var clamped = Mathf.Clamp(_themeIndex.value, ValueRules.MinThemeIndex, ValueRules.MaxThemeIndex);
            _themeIndex.SetValueWithoutNotify(clamped);
            Execute();
            return UniTask.CompletedTask;
        }
        private void Execute()
        {
            var keyframe = new ThemeKeyframe(new ThemeId(_themeIndex.value), _frame, _ease);
            var operation = _operationPool.Get<OpGameKeyThemeValue>();
            operation.Init(_frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

        private static int FindIndexByFrame(List<ThemeKeyframe> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _fieldRunner.Dispose();
        }
    }
}
