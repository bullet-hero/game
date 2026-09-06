using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing
{
    // EIGHT ROWS BUILT FROM ONE, because a ColorCurves key is eight of the same thing - the channel
    // is an index everywhere else in this feature (see Core's ColorCurveChannel) and it is an index
    // here too. What differs per row is its label and the model property it reads and writes, and
    // both are answered by the channel.
    //
    // A row shows CLEAR rather than a curve summary when nothing is authored, and that is the whole
    // null story on screen: null means neutral, and neutral is not "a flat curve someone drew" - it
    // is the absence of an edit. Clear puts a row back to it, which no curve editor can express.

    public class InspectorEventKeyColorCurvesView : IInspectorEventKeyTrackView
    {
        private static readonly string[] ChannelLabelKeys =
        {
            "field_common_master",
            "field_common_red",
            "field_common_green",
            "field_common_blue",
            "field_common_hue-vs-hue",
            "field_common_hue-vs-sat",
            "field_common_sat-vs-sat",
            "field_common_lum-vs-sat",
        };

        private readonly Foldout _foldout;
        private readonly Toggle _active;
        private readonly Label[] _summaries = new Label[ColorCurveChannels.Count];

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CurveEditorView _curveEditor;
        private readonly ILocalizedText _loc;
        private readonly CompositeDisposable _disposables = new(24);

        private readonly List<int> _frames = new();
        private readonly List<ColorCurvesKey> _keyframes = new();

        // The edited value of every channel, held here rather than read back off the model: a
        // multi-selection has no single answer, and an edit has to apply to all of them.
        private readonly CurveValue[] _curves = new CurveValue[ColorCurveChannels.Count];

        private EaseType _ease;

        public bool IsBind => _frames.Count > 0;
        public bool HasEase => true;

        public EaseType? CurrentEase { get; private set; }

        public InspectorEventKeyColorCurvesView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData,
            CurveEditorView curveEditor, ILocalizedText loc, LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-colorcurves-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None;

            _active = new Toggle(loc.Get("field_common_active"));
            binder.BindLabel(_active, "field_common_active");
            _active.AddToClassList("toggle1");
            _foldout.Add(_active);

            for (var channel = 0; channel < ColorCurveChannels.Count; channel++)
                _foldout.Add(BuildRow(channel, loc, binder));

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _curveEditor = curveEditor;
            _loc = loc;

            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(_disposables);
        }

        private VisualElement BuildRow(int channel, ILocalizedText loc, LocalizedBinder binder)
        {
            var row = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
            row.AddToClassList("inspector-fields");

            var label = new Label(loc.Get(ChannelLabelKeys[channel]));
            label.AddToClassList("text1");
            binder.Bind(label, ChannelLabelKeys[channel], static (element, text) => ((Label)element).text = text);

            var summary = new Label { style = { flexGrow = 1 } };
            summary.AddToClassList("text1");
            _summaries[channel] = summary;

            var edit = new Button(() => OnEditClicked(channel)) { text = loc.Get("editor_inspector-key_curve-edit") };
            edit.AddToClassList("btn1");
            binder.Bind(edit, "editor_inspector-key_curve-edit",
                static (element, text) => ((Button)element).text = text);

            var clear = new Button(() => OnClearClicked(channel))
                { text = loc.Get("editor_inspector-key_curve-clear") };
            clear.AddToClassList("btn1");
            binder.Bind(clear, "editor_inspector-key_curve-clear",
                static (element, text) => ((Button)element).text = text);

            row.Add(label);
            row.Add(summary);
            row.Add(edit);
            row.Add(clear);
            return row;
        }

        public void Bind(IReadOnlyList<int> frames)
        {
            KeyTrackMultiEdit.Collect(_gameData.Level.Game.PostProcessingEvents.ColorCurveses, frames, _frames,
                _keyframes);
            if (_frames.Count == 0)
            {
                Unbind();
                return;
            }

            var keyframe = _keyframes[0];
            _ease = keyframe.Ease;
            CurrentEase = MixedValue.TryGetCommon(_keyframes, k => k.Ease, out var commonEase)
                ? commonEase
                : null;

            _foldout.style.display = DisplayStyle.Flex;
            MixedValueUI.Write(_active, !MixedValue.AllEqual(_keyframes, k => k.Active), keyframe.Active);

            for (var channel = 0; channel < ColorCurveChannels.Count; channel++)
            {
                _curves[channel] = Read(keyframe, (ColorCurveChannel)channel);
                RefreshSummary(channel);
            }
        }

        public void Unbind()
        {
            _frames.Clear();
            _keyframes.Clear();
            CurrentEase = null;
            _foldout.style.display = DisplayStyle.None;
        }

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            if (!IsBind) return;
            Execute();
        }

        // The editor cannot edit "nothing", so an untouched channel opens on the neutral its null
        // stands for - and the moment anything is dragged, the value is no longer null and the row
        // says so. Clear is the only way back.
        private void OnEditClicked(int channel)
        {
            if (!IsBind) return;

            var kind = (ColorCurveChannel)channel;
            var current = _curves[channel] ?? (ColorCurveChannels.IsMapping(kind)
                ? ColorCurvesKey.CreateIdentity()
                : ColorCurvesKey.CreateNeutral());

            _curveEditor.Open("editor_curve-editor_color-curves", current).Subscribe(value =>
            {
                _curves[channel] = value;
                RefreshSummary(channel);
                Execute();
            }).AddTo(_disposables);
        }

        private void OnClearClicked(int channel)
        {
            if (!IsBind) return;
            if (_curves[channel] == null) return;

            _curves[channel] = null;
            RefreshSummary(channel);
            Execute();
        }

        private void RefreshSummary(int channel)
        {
            var curve = _curves[channel];
            _summaries[channel].text = curve == null
                ? _loc.Get("field_common_neutral")
                : curve.KeyFrames.Count.ToString();
        }

        private void Execute()
        {
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // A fresh keyframe per bound frame, and a fresh COPY of every curve inside it: the eight
        // slots here are one shared set across a multi-selection, and handing the same CurveValue
        // instance to several keyframes would let a later edit of one reach into all of them.
        private void AddEdits(GroupBuilder builder)
            => KeyTrackMultiEdit.AddEventEdits<OpPostKeyColorCurvesValue>(builder, _frames, BuildKeyframe);

        private ColorCurvesKey BuildKeyframe(int frame) => new(
            Copy(_curves[(int)ColorCurveChannel.Master]),
            Copy(_curves[(int)ColorCurveChannel.Red]),
            Copy(_curves[(int)ColorCurveChannel.Green]),
            Copy(_curves[(int)ColorCurveChannel.Blue]),
            Copy(_curves[(int)ColorCurveChannel.HueVsHue]),
            Copy(_curves[(int)ColorCurveChannel.HueVsSat]),
            Copy(_curves[(int)ColorCurveChannel.SatVsSat]),
            Copy(_curves[(int)ColorCurveChannel.LumVsSat]),
            _active.value, frame, _ease);

        private static CurveValue Copy(CurveValue value) => value?.Copy();

        private static CurveValue Read(ColorCurvesKey key, ColorCurveChannel channel) => channel switch
        {
            ColorCurveChannel.Master => key.Master,
            ColorCurveChannel.Red => key.Red,
            ColorCurveChannel.Green => key.Green,
            ColorCurveChannel.Blue => key.Blue,
            ColorCurveChannel.HueVsHue => key.HueVsHue,
            ColorCurveChannel.HueVsSat => key.HueVsSat,
            ColorCurveChannel.SatVsSat => key.SatVsSat,
            ColorCurveChannel.LumVsSat => key.LumVsSat,
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, null),
        };

        public void Dispose()
        {
            _disposables.Dispose();
        }
    }
}