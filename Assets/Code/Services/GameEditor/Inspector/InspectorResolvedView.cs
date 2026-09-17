using System.Collections.Generic;
using BH.Core.Models.Primitives;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.GamePlayer.Models;
using BH.GamePlayer;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Transforms;
using BH.Services.GameEditor.Inspector.Resolved;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
using Unity.Mathematics;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    // What the selected objects ARE on the current frame, as opposed to what was authored onto
    // them, plus whether each field carries a keyframe there. The other inspector foldouts all show
    // authored data; this is the only one that reads the simulation.
    //
    // AND IT READS THE SIMULATION RATHER THAN RE-DERIVING IT. Every number here comes out of the
    // very arrays the renderer consumes (LevelFrameState), the same rule InspectorShapeView's
    // resolved-shader label follows - a readout that recomputes its subject is a readout that can
    // disagree with the pixels, which is the one bug it exists to prevent. The cost is stated where
    // it is paid: Prefab Mode simulates no template object at all, so there the values are dashes
    // and only the keyframe indicators (which read the model) still answer.
    //
    // THREE GATES, ANY OF WHICH MAKES A FRAME FREE: the foldout is collapsed (its default), its
    // rows are not displayed in the hierarchy (a collapsed panel or another tab - the VContainer
    // tick and the scheduler both keep running there, and resolvedStyle.display on the element
    // itself still reads Flex), or nothing is simulated yet. Past them, values are gathered every
    // tick and KEYS only on a frame change or an applied operation, since a track's content can
    // change no other way.

    public class InspectorResolvedView : BaseInspectorObjectView<RectObject>
    {
        private const string TitleKey = "editor_inspector-resolved_title";
        private const string KeyTooltipKey = "editor_inspector-resolved_indicator";
        private const string PrevTooltipKey = "editor_inspector-resolved_prev";
        private const string NextTooltipKey = "editor_inspector-resolved_next";

        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly KeySelectionService _keySelection;
        private readonly SearchNavigationService _navigation;
        private readonly EditorPanelsService _panels;
        private readonly PrefabModeService _prefabMode;
        private readonly ILocalizedText _text;

        private readonly Foldout _foldout;
        private readonly VisualElement _rowsRoot;

        private readonly List<ResolvedRowElement> _elements = new();
        private readonly List<ResolvedField> _fields = new();
        private readonly List<ObjectType> _types = new();

        // Everything a row shows that is decided by the KEYS rather than by the values: recomputed
        // only on a frame change or an applied operation, and read back on every other tick.
        private readonly List<int> _prevFrames = new();
        private readonly List<int> _nextFrames = new();
        private readonly List<ResolvedRowState> _states = new();

        private readonly CompositeDisposable _disposables = new(4);

        private IVisualElementScheduledItem _hiddenRetry;
        private bool _keysDirty = true;
        private bool _missedWhileHidden;

        public InspectorResolvedView(LevelEditor editor, OperationPool operationPool,
            EditorSettings editorSettings, GameData gameData, PlayData playData,
            PlayerService playerService, LevelPlayer player, KeySelectionService keySelection,
            SearchNavigationService navigation, EditorPanelsService panels, PrefabModeService prefabMode,
            ILocalizedText text, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, text, root)
        {
            _playData = playData;
            _playerService = playerService;
            _player = player;
            _keySelection = keySelection;
            _navigation = navigation;
            _panels = panels;
            _prefabMode = prefabMode;
            _text = text;

            _foldout = root.Q<Foldout>("inspector-resolved-foldout");
            _rowsRoot = root.Q<VisualElement>("inspector-resolved-rows");
            _foldout.style.display = DisplayStyle.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // The `?` is authored inside the content and moved onto the header here - a uxml child
            // of a Foldout lands in its CONTENT, and a button placed inside the header Toggle is
            // fired by that Toggle and would fold the panel instead of opening the hint.
            InspectorRowActions.MoveActionsIntoHeader(_foldout, "inspector-resolved-actions");

            _foldout.text = _text.Get(TitleKey);
            _text.LanguageChanged.Subscribe(_ => OnLanguageChanged()).AddTo(_disposables);

            _foldout.RegisterValueChangedCallback(OnFoldoutToggled);
        }

        // NOT SHOWN AT ALL INSIDE A TEMPLATE. A template plays no frames of its own, so there is
        // nothing here to resolve AT a frame: every row read "unavailable" and a note under them
        // said so in words. A whole foldout of dashes explaining itself is worse than no foldout -
        // the note is gone with it, and so is the only thing that ever displayed it.
        protected override void ShowImpl() =>
            _foldout.style.display = _prefabMode.IsActive ? DisplayStyle.None : DisplayStyle.Flex;

        protected override void HideImpl() => _foldout.style.display = DisplayStyle.None;

        protected override void BindImpl()
        {
            BuildRows();

            _playerService.LevelSimulated.Subscribe(OnSimulated).AddTo(BindDisposables);
            _playerService.LevelInitialized.Subscribe(_ => InvalidateKeys()).AddTo(BindDisposables);
            _playerService.ForceUpdated.Subscribe(_ => InvalidateKeys()).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(_ => InvalidateKeys()).AddTo(BindDisposables);

            Refresh();
        }

        protected override void UnbindImpl()
        {
            StopHiddenRetry();
            ClearRows();
        }

        protected override void DisposeImpl()
        {
            StopHiddenRetry();
            ClearRows();
            _disposables.Dispose();
            base.DisposeImpl();
        }

        // ==================== Rows ====================

        private void BuildRows()
        {
            ClearRows();

            var objects = Objects;
            _types.Clear();
            for (var i = 0; i < objects.Count; i++)
            {
                var type = objects[i].GetModelType();
                if (!_types.Contains(type)) _types.Add(type);
            }

            ResolvedFieldCatalog.Intersect(_types, _fields);

            for (var i = 0; i < _fields.Count; i++)
            {
                // The composed block opens with a rule: a summed layer and an inherited flag are a
                // different KIND of answer from the tracks above them, and without the line the panel
                // reads as one undifferentiated column of numbers.
                var opensGroup = _fields[i].Space != ResolvedSpace.Local
                                 && (i == 0 || _fields[i - 1].Space == ResolvedSpace.Local);

                var element = new ResolvedRowElement(_fields[i], _text.Get(_fields[i].LabelKey), opensGroup);
                element.SetTooltips(_text.Get(KeyTooltipKey), _text.Get(PrevTooltipKey), _text.Get(NextTooltipKey));

                var index = i;
                element.KeyClicked.Subscribe(_ => OnKeyClicked(index)).AddTo(BindDisposables);
                element.PrevClicked.Subscribe(_ => OnNavigate(index, -1)).AddTo(BindDisposables);
                element.NextClicked.Subscribe(_ => OnNavigate(index, 1)).AddTo(BindDisposables);

                _elements.Add(element);
                _rowsRoot.Add(element.Root);
            }

            _prevFrames.Clear();
            _nextFrames.Clear();
            _states.Clear();
            for (var i = 0; i < _fields.Count; i++)
            {
                _prevFrames.Add(int.MinValue);
                _nextFrames.Add(int.MaxValue);
                _states.Add(ResolvedRowState.Default);
            }

            _keysDirty = true;
        }

        private void ClearRows()
        {
            for (var i = 0; i < _elements.Count; i++) _elements[i].Dispose();
            _elements.Clear();
            _rowsRoot?.Clear();
        }

        private void OnLanguageChanged()
        {
            _foldout.text = _text.Get(TitleKey);

            for (var i = 0; i < _elements.Count; i++)
            {
                _elements[i].SetCaption(_text.Get(_elements[i].Field.LabelKey));
                _elements[i].SetTooltips(_text.Get(KeyTooltipKey), _text.Get(PrevTooltipKey),
                    _text.Get(NextTooltipKey));
            }
        }

        // ==================== The tick ====================

        private void OnFoldoutToggled(ChangeEvent<bool> evt)
        {
            if (!evt.newValue) return;
            _keysDirty = true;
            Refresh();
        }

        private void OnSimulated(bool frameChanged)
        {
            if (frameChanged) _keysDirty = true;
            Refresh();
        }

        private void InvalidateKeys()
        {
            _keysDirty = true;
            Refresh();
        }

        private void Refresh()
        {
            if (!IsBind || _elements.Count == 0) return;
            if (!_foldout.value) return;

            // A hidden subtree's layout is frozen and nothing announces its return, so a skipped
            // update records a debt and a cheap parent-chain poll repays it - FrameHierarchyView's
            // own CheckBecameVisible shape.
            if (!_rowsRoot.IsDisplayedInHierarchy())
            {
                _missedWhileHidden = true;
                StartHiddenRetry();
                return;
            }

            StopHiddenRetry();
            _missedWhileHidden = false;

            WriteRows();
        }

        private void StartHiddenRetry()
        {
            if (_hiddenRetry != null) return;
            _hiddenRetry = Root.schedule.Execute(CheckBecameVisible).Every(200);
        }

        private void StopHiddenRetry()
        {
            _hiddenRetry?.Pause();
            _hiddenRetry = null;
        }

        private void CheckBecameVisible()
        {
            if (!_missedWhileHidden || !IsBind) return;
            if (!_foldout.value || !_rowsRoot.IsDisplayedInHierarchy()) return;

            StopHiddenRetry();
            _missedWhileHidden = false;
            _keysDirty = true;
            WriteRows();
        }

        // ==================== Reading the frame ====================

        private void WriteRows()
        {
            var objects = Objects;
            if (objects.Count == 0) return;

            var settings = GameData.Settings.GameEditor.Interface;
            var angleFactor = AngleUnits.DisplayFactor(settings);
            var angleSuffix = AngleUnits.UnitSuffix(settings);

            var globalFrame = EditorFrameUtils.GetActiveFrame(_panels, _prefabMode, _playData);
            var simulated = IsSimulationReadable();

            // A template's own frames are not the level's, and GoToFrame moves the level clock - so
            // inside Prefab Mode the arrows have nowhere honest to jump to and stay disabled.
            var navigable = !_prefabMode.IsActive;

            if (_keysDirty) GatherKeys(objects, globalFrame);

            var frame = new FrameSnapshot(ref _player.LevelFrameState);

            for (var r = 0; r < _elements.Count; r++)
            {
                var field = _fields[r];
                var element = _elements[r];

                var state = _states[r];
                var hasPrev = navigable && _prevFrames[r] != int.MinValue;
                var hasNext = navigable && _nextFrames[r] != int.MaxValue;

                if (!simulated)
                {
                    element.WriteUnavailable(state, hasPrev, hasNext);
                    continue;
                }

                var value = float4x4.zero;
                var mixed = ValueMixedMask.None;
                var any = false;

                for (var i = 0; i < objects.Count; i++)
                {
                    if (!TryRead(frame, objects[i], field, out var read)) continue;

                    if (!any)
                    {
                        value = read;
                        any = true;
                        continue;
                    }

                    mixed |= Differences(field.Kind, value, read);
                }

                if (!any)
                {
                    element.WriteUnavailable(state, hasPrev, hasNext);
                    continue;
                }

                element.Write(value, mixed, state, angleFactor, angleSuffix, hasPrev, hasNext);
            }

            _keysDirty = false;
        }

        // Keys change only through an operation, so this runs on a frame change or an applied
        // operation and never on an ordinary tick - which is what keeps a 100-key track off the
        // per-frame path.
        private void GatherKeys(IReadOnlyList<RectObject> objects, int globalFrame)
        {
            for (var r = 0; r < _fields.Count; r++)
            {
                var field = _fields[r];
                if (!field.Keyable)
                {
                    _states[r] = ResolvedRowState.Default;
                    _prevFrames[r] = int.MinValue;
                    _nextFrames[r] = int.MaxValue;
                    continue;
                }

                var state = ResolvedRowState.Default;
                var hasState = false;
                var prev = int.MinValue;
                var next = int.MaxValue;

                for (var i = 0; i < objects.Count; i++)
                {
                    var obj = objects[i];

                    // An object whose span does not reach this frame carries no key here - it is not
                    // playing at all, and its own track's state would describe another moment.
                    if (!obj.Span.Contains(globalFrame))
                    {
                        state = hasState
                            ? KeyPresenceMath.Aggregate(state, ResolvedRowState.Default)
                            : ResolvedRowState.Default;
                        hasState = true;
                        continue;
                    }

                    var localFrame = obj.Span.ToLocalFrame(globalFrame);
                    var scan = LocalTracks.Scan(obj, field.Track, localFrame);
                    var objectState = KeyPresenceMath.StateOf(scan);

                    state = hasState ? KeyPresenceMath.Aggregate(state, objectState) : objectState;
                    hasState = true;

                    // Neighbours are compared in GLOBAL frames: the objects have different spans, so
                    // their local frames are not comparable to each other at all.
                    if (scan.HasPrev)
                    {
                        var globalPrev = obj.Span.ToGlobalFrame(scan.PrevFrame);
                        if (globalPrev < globalFrame && globalPrev > prev) prev = globalPrev;
                    }

                    if (scan.HasNext)
                    {
                        var globalNext = obj.Span.ToGlobalFrame(scan.NextFrame);
                        if (globalNext > globalFrame && globalNext < next) next = globalNext;
                    }
                }

                _states[r] = state;
                _prevFrames[r] = prev;
                _nextFrames[r] = next;
            }
        }

        private bool IsSimulationReadable()
        {
            if (_prefabMode.IsActive) return false;
            if (!GameData.LevelState.Initialized) return false;
            return _player.LevelFrameState.Initialized;
        }

        // THE FRAME'S ARRAYS ARE TAKEN ONCE, NOT PER READ. LevelFrameState is a large, non-readonly
        // struct, so passing it as `in` makes the compiler copy it defensively before EVERY member
        // access - measured by Rider as an impure call on a readonly variable, and paid once per
        // object per row. The nine handles below are what the reader actually touches; a
        // NativeArray is itself a handle, so the snapshot copies pointers rather than data.
        private readonly struct FrameSnapshot
        {
            public readonly Unity.Collections.NativeHashMap<ObjectId, int> Id2Index;
            public readonly Unity.Collections.NativeArray<int> Index2ShapeIndex;
            public readonly Unity.Collections.NativeArray<int> Index2TextIndex;
            public readonly Unity.Collections.NativeArray<RectTransform2D> LocalTransforms;
            public readonly Unity.Collections.NativeArray<RectTransform2D> GlobalTransforms;
            public readonly Unity.Collections.NativeArray<bool> GlobalActiveMasks;
            public readonly Unity.Collections.NativeArray<float4> ShapeUVs;
            public readonly Unity.Collections.NativeArray<float4x4> ShapeColorMatrices;
            public readonly Unity.Collections.NativeArray<TextFrameData> TextData;

            public FrameSnapshot(ref LevelFrameState state)
            {
                Id2Index = state.FrameIds.Id2Index;
                Index2ShapeIndex = state.FrameIds.Index2ShapeIndex;
                Index2TextIndex = state.FrameIds.Index2TextIndex;
                LocalTransforms = state.FrameInstances.LocalTransforms;
                GlobalTransforms = state.FrameInstances.GlobalTransforms;
                GlobalActiveMasks = state.FrameInstances.GlobalActiveMasks;
                ShapeUVs = state.FrameShapeInstances.ShapeUVs;
                ShapeColorMatrices = state.FrameShapeInstances.ShapeColorMatrices;
                TextData = state.FrameTextInstances.FrameTextData;
            }
        }

        private static bool TryRead(in FrameSnapshot frame, RectObject obj, in ResolvedField field,
            out float4x4 value)
        {
            value = float4x4.zero;

            if (!frame.Id2Index.TryGetValue(obj.ObjectId, out var index)) return false;

            if (field.Space != ResolvedSpace.Local)
                return TryReadComposed(frame, index, field, out value);

            switch (field.Track)
            {
                case KeyTrack.Position:
                case KeyTrack.Rotation:
                case KeyTrack.Scale:
                case KeyTrack.Size:
                case KeyTrack.AnchorMin:
                case KeyTrack.AnchorMax:
                case KeyTrack.Pivot:
                    value = FromTransform(frame.LocalTransforms[index], field.Track);
                    return true;

                case KeyTrack.Color when obj is ShapeObject:
                case KeyTrack.UV:
                    return TryReadShape(frame, index, field, out value);

                case KeyTrack.Color:
                case KeyTrack.FontSize:
                case KeyTrack.Fillment:
                case KeyTrack.Appearing:
                    return TryReadText(frame, index, field, out value);

                default:
                    return false;
            }
        }

        // An object can be in the frame and still hold no dense slot of its own: the per-family
        // index spaces are clamped independently, and an overflowing frame writes FrameIndex.Invalid
        // rather than dropping the object. Every consumer of an Index2X map has to check it.
        private static bool TryReadShape(in FrameSnapshot frame, int index, in ResolvedField field,
            out float4x4 value)
        {
            value = float4x4.zero;

            var shapeIndex = frame.Index2ShapeIndex[index];
            if (shapeIndex == FrameIndex.Invalid) return false;

            if (field.Track == KeyTrack.UV)
            {
                value = ResolvedValuePack.Float4(frame.ShapeUVs[shapeIndex]);
                return true;
            }

            value = frame.ShapeColorMatrices[shapeIndex];
            return true;
        }

        private static bool TryReadText(in FrameSnapshot frame, int index, in ResolvedField field,
            out float4x4 value)
        {
            value = float4x4.zero;

            var textIndex = frame.Index2TextIndex[index];
            if (textIndex == FrameIndex.Invalid) return false;

            var data = frame.TextData[textIndex];
            value = field.Track switch
            {
                KeyTrack.Color => ResolvedValuePack.Float4(data.Color),
                KeyTrack.FontSize => ResolvedValuePack.FontSize(data.FontSizeMin, data.FontSizeMax, data.AutoSize),
                KeyTrack.Fillment => ResolvedValuePack.Scalar(data.Fillment),
                _ => ResolvedValuePack.Scalar(data.Appearing)
            };
            return true;
        }

        private static bool TryReadComposed(in FrameSnapshot frame, int index, in ResolvedField field,
            out float4x4 value)
        {
            var global = frame.GlobalTransforms[index];

            value = field.Composed switch
            {
                ResolvedComposed.GlobalLayer => ResolvedValuePack.Scalar(global.layer),
                ResolvedComposed.GlobalActive => ResolvedValuePack.Bool(frame.GlobalActiveMasks[index]),
                ResolvedComposed.GlobalPosition => ResolvedValuePack.Float2(global.position),
                ResolvedComposed.GlobalRotation => ResolvedValuePack.Scalar(global.rotation),
                ResolvedComposed.GlobalScale => ResolvedValuePack.Float2(global.scale),
                _ => ResolvedValuePack.Float2(global.size)
            };
            return true;
        }

        private static float4x4 FromTransform(in RectTransform2D transform, KeyTrack track) => track switch
        {
            KeyTrack.Position => ResolvedValuePack.Float2(transform.position),
            KeyTrack.Rotation => ResolvedValuePack.Scalar(transform.rotation),
            KeyTrack.Scale => ResolvedValuePack.Float2(transform.scale),
            KeyTrack.Size => ResolvedValuePack.Float2(transform.size),
            KeyTrack.AnchorMin => ResolvedValuePack.Float2(transform.anchorMin),
            KeyTrack.AnchorMax => ResolvedValuePack.Float2(transform.anchorMax),
            _ => ResolvedValuePack.Float2(transform.pivot)
        };

        // Per component, never one bool: three positions sharing an X and differing in Y read as the
        // number beside a dash, which is the rule MixedValue.Mask already states for the fields.
        //
        // The comparisons are EXACT on purpose. This asks whether two objects resolved to the same
        // value, not whether they are close: a tolerance here would hide a real difference the
        // author is looking at the panel to find, and both sides came out of the same computation
        // over the same frame, so equal inputs really do produce bit-identical results.
        private static ValueMixedMask Differences(ResolvedValueKind kind, in float4x4 a, in float4x4 b)
        {
            if (kind == ResolvedValueKind.Color4X4)
                return a.Equals(b) ? ValueMixedMask.None : ValueMixedMask.All;

            var mask = ValueMixedMask.None;
            var count = ResolvedValuePack.ComponentCount(kind);

            if (a.c0.x != b.c0.x) mask |= ValueMixedMask.X;
            if (count > 1 && a.c0.y != b.c0.y) mask |= ValueMixedMask.Y;
            if (count > 2 && a.c0.z != b.c0.z) mask |= ValueMixedMask.Z;
            if (count > 3 && a.c0.w != b.c0.w) mask |= ValueMixedMask.W;

            // Auto-sizing is not a component but it changes what the row spells, so a disagreement
            // about it has to read as one.
            if (kind == ResolvedValueKind.FontSize && a.c0.z != b.c0.z) mask |= ValueMixedMask.All;

            return mask;
        }

        // ==================== Actions ====================

        private void OnKeyClicked(int rowIndex)
        {
            if (rowIndex >= _fields.Count) return;

            var field = _fields[rowIndex];
            if (!field.Keyable) return;

            var globalFrame = EditorFrameUtils.GetActiveFrame(_panels, _prefabMode, _playData);
            var objects = Objects;
            var selectedAny = false;

            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                if (!obj.Span.Contains(globalFrame)) continue;

                var localFrame = obj.Span.ToLocalFrame(globalFrame);
                if (!LocalTracks.Scan(obj, field.Track, localFrame).Exists) continue;

                // Replacing, never extending: the same call InspectorKeyView's own navigation makes.
                if (!selectedAny)
                {
                    _keySelection.DeselectAll();
                    selectedAny = true;
                }

                _keySelection.Select(new KeyId(obj.ObjectId, field.Track, localFrame));
            }
        }

        private void OnNavigate(int rowIndex, int direction)
        {
            if (rowIndex >= _prevFrames.Count) return;
            if (_prefabMode.IsActive) return;

            var target = direction < 0 ? _prevFrames[rowIndex] : _nextFrames[rowIndex];
            if (target == int.MinValue || target == int.MaxValue) return;

            _navigation.GoToFrame(target);
        }
    }
}