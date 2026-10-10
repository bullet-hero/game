using System.Collections.Generic;
using BH.GameEditor.Composites.Fields;
using System.Threading;
using BH.Core;
using BH.Core.Models.Scriptables;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.LevelKeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorKey.Tracks;
using BH.Services.GameEditor.InspectorKey.Tracks.PostProcessing;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.Views.Values;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.InspectorKey
{
    /// <summary>
    /// Root of the keyframe inspector (inspector-keyframe-tab) - Bind/Unbind pattern like
    /// InspectorView, but driven by KeySelectionService/KeyId instead of SelectionService/ObjectId.
    /// The "keyframe-core" wrapper (base fields) is hidden until something is selected (mirrors
    /// BaseInspectorObjectView's Hide/Show).
    ///
    /// EVERY track the selection touches is bound and visible at once, not one - a selection can
    /// legitimately span Position and Rotation, several objects, and even the object/audio/event
    /// domains together, and showing only the last-clicked key's track would hide most of what the
    /// author just selected. That is the same "one foldout per group, all visible" shape
    /// InspectorEffectView already uses.
    /// </summary>
    public class InspectorKeyView : View
    {
        private readonly GameData _gameData;
        private readonly GameResources _gameResources;
        private readonly KeySelectionService _keySelection;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly SearchPickerView _picker;
        private readonly LocalTimelineView _localTimeline;
        private readonly EventsTimelineView _eventsTimeline;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly ILocalizedText _loc;
        private readonly BriefInfoView _brief;
        private readonly FrameKeyView _frameView;
        private readonly IntegerField _frameField;
        private readonly Button _delete;
        private readonly Button _ease;
        private readonly Button _prev;
        private readonly Button _next;
        private readonly EasePreviewCanvas _easePreview;

        private readonly AsyncRunner<ChangeEvent<int>> _frameChangedRunner;
        private readonly Dictionary<KeyTrack, IInspectorKeyTrackView> _trackViews;
        private readonly Dictionary<KeyTrack, IInspectorAudioKeyTrackView> _audioTrackViews;
        private readonly Dictionary<KeyTrack, IInspectorEventKeyTrackView> _eventTrackViews;
        private readonly CompositeDisposable _disposables = new(8);

        // Rebuilt on every rebind; the three maps are what decides which foldouts are visible.
        private readonly List<KeyId> _selectedKeys = new();
        private readonly Dictionary<KeyTrack, List<KeyId>> _objectKeysByTrack = new();
        private readonly Dictionary<KeyTrack, List<KeyId>> _audioKeysByTrack = new();
        private readonly Dictionary<KeyTrack, List<int>> _eventFramesByTrack = new();
        private readonly List<ObjectKeyTarget> _objectTargets = new();
        private readonly List<AudioKeyTarget> _audioTargets = new();

        private IVisualElementScheduledItem _pendingRebind;

        public InspectorKeyView(GameData gameData, GameResources gameResources, KeySelectionService keySelection,
            LevelEditor editor,
            OperationPool operationPool, SearchPickerView picker,
            ThemeRefSelectorView themeRefSelector, LocalTimelineView localTimeline, EventsTimelineView eventsTimeline,
            CurveEditorView curveEditor,
            EditorSettings settings, ILocalizedText loc, LocalizedBinder binder,
            LibraryPickStaging libraryPicks, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _gameResources = gameResources;
            _keySelection = keySelection;
            _editor = editor;
            _operationPool = operationPool;
            _picker = picker;
            _localTimeline = localTimeline;
            _eventsTimeline = eventsTimeline;

            _core = root.Q<VisualElement>("keyframe-core");
            _core.style.display = DisplayStyle.None; // hidden until Bind() - nothing selected yet
            _placeholder = root.Q<VisualElement>("keyframe-placeholder");
            _placeholder.style.display = DisplayStyle.Flex;
            _loc = loc;
            _brief = new BriefInfoView(root, loc);
            _delete = root.Q<Button>("keyframe-delete");
            _ease = root.Q<Button>("keyframe-ease");
            _prev = root.Q<Button>("keyframe-prev");
            _next = root.Q<Button>("keyframe-next");

            // The Frame row is FrameKeyView's template now, not EditorScreen.uxml's own markup, so
            // it lines up with the span block above it column for column. The ease button stays
            // authored where it was and moves into the view's slot - same reparenting
            // InspectorRectView does with the span's override slot.
            _frameView = new FrameKeyView(settings.Templates.FrameKeyView)
            {
                FramerateSource = () => _gameData.ValidLevel ? _gameData.Level.Settings.Fps : 0,
            };
            var frameSlot = root.Q<VisualElement>("keyframe-frame-slot");
            frameSlot.Insert(0, _frameView);
            _frameView.ExtraSlot.Add(_ease);
            _frameField = _frameView.Frame;

            // The button only had a click handler to OPEN the picker - nothing ever showed which
            // Ease is currently assigned. Same EasePreviewCanvas the picker's own grid cells use
            // (see EaseSearchProvider's own preview binding), sized to fill the button.
            _easePreview = new EasePreviewCanvas(settings)
                { style = { width = Length.Percent(100), height = Length.Percent(100) } };
            _ease.Add(_easePreview);

            _frameChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnFrameChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _trackViews = new Dictionary<KeyTrack, IInspectorKeyTrackView>
            {
                {
                    KeyTrack.Position,
                    new InspectorKeyPositionView(root, settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.Rotation,
                    new InspectorKeyRotationView(root, settings, editor, operationPool, gameData, loc)
                },
                { KeyTrack.Scale, new InspectorKeyScaleView(root, settings, editor, operationPool, gameData, loc) },
                { KeyTrack.Size, new InspectorKeySizeView(root, settings, editor, operationPool, gameData, loc) },
                {
                    KeyTrack.AnchorMin,
                    new InspectorKeyAnchorMinView(root, settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.AnchorMax,
                    new InspectorKeyAnchorMaxView(root, settings, editor, operationPool, gameData, loc)
                },
                { KeyTrack.Pivot, new InspectorKeyPivotView(root, settings, editor, operationPool, gameData, loc) },
                {
                    KeyTrack.Color,
                    new InspectorKeyColorView(root, settings, editor, operationPool, gameData, themeRefSelector, loc, binder)
                },
                { KeyTrack.UV, new InspectorKeyUVView(root, settings, editor, operationPool, gameData, loc, binder) },
                {
                    KeyTrack.FontSize,
                    new InspectorKeyFontSizeView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                { KeyTrack.Fillment, new InspectorKeyFillmentView(root, editor, operationPool, gameData, loc) },
                { KeyTrack.Appearing, new InspectorKeyAppearingView(root, editor, operationPool, gameData, loc) },
            };
            _audioTrackViews = new Dictionary<KeyTrack, IInspectorAudioKeyTrackView>
            {
                { KeyTrack.Volume, new InspectorKeyVolumeView(root, settings, editor, operationPool, gameData, loc) },
                {
                    KeyTrack.StereoPan,
                    new InspectorKeyStereoPanView(root, settings, editor, operationPool, gameData, loc)
                },
            };
            _eventTrackViews = new Dictionary<KeyTrack, IInspectorEventKeyTrackView>
            {
                {
                    KeyTrack.CameraPosition,
                    new InspectorEventKeyCameraPositionView(root, settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.CameraRotation,
                    new InspectorEventKeyCameraRotationView(root, settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.CameraZoom,
                    new InspectorEventKeyCameraZoomView(root, settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.CameraPivot,
                    new InspectorEventKeyCameraPivotView(root, settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.CameraShake,
                    new InspectorEventKeyCameraShakeView(root, settings, editor, operationPool, gameData, loc, binder)
                },

                {
                    KeyTrack.Marker,
                    new InspectorEventKeyMarkerView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.Checkpoint,
                    new InspectorEventKeyCheckpointView(root, settings, editor, operationPool, gameData,
                        themeRefSelector, loc, binder)
                },
                {
                    KeyTrack.ScreenLimit,
                    new InspectorEventKeyScreenLimitView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.Background,
                    new InspectorEventKeyBackgroundView(root, settings, editor, operationPool, gameData,
                        themeRefSelector, loc)
                },
                {
                    KeyTrack.Theme,
                    new InspectorEventKeyThemeView(root, settings, editor, operationPool, gameData, gameResources,
                        picker, loc, libraryPicks)
                },

                {
                    KeyTrack.Bloom,
                    new InspectorEventKeyBloomView(root, settings, editor, operationPool, gameData, themeRefSelector,
                        loc, binder)
                },
                {
                    KeyTrack.Chromatic,
                    new InspectorEventKeyChromaticView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.Vignette,
                    new InspectorEventKeyVignetteView(root, settings, editor, operationPool, gameData, themeRefSelector,
                        loc, binder)
                },
                {
                    KeyTrack.Lens,
                    new InspectorEventKeyLensView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.Grain,
                    new InspectorEventKeyGrainView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.MotionBlur,
                    new InspectorEventKeyMotionBlurView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.ColorCurves,
                    new InspectorEventKeyColorCurvesView(root, settings, editor, operationPool, gameData,
                        curveEditor, loc, binder)
                },
                {
                    KeyTrack.LiftGammaGain,
                    new InspectorEventKeyLiftGammaGainView(root, settings, editor, operationPool, gameData,
                        themeRefSelector, loc, binder)
                },
                {
                    KeyTrack.ShadowsMidtonesHighlights,
                    new InspectorEventKeyShadowsMidtonesHighlightsView(root, settings, editor, operationPool, gameData,
                        themeRefSelector, loc, binder)
                },
                {
                    KeyTrack.WhiteBalance,
                    new InspectorEventKeyWhiteBalanceView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.AnalogGlitch,
                    new InspectorEventKeyAnalogGlitchView(root, settings, editor, operationPool, gameData, loc, binder)
                },
                {
                    KeyTrack.DigitalGlitch,
                    new InspectorEventKeyDigitalGlitchView(root, settings, editor, operationPool, gameData, loc, binder)
                },

                {
                    KeyTrack.PlayerVisible, new InspectorEventKeyBoolTrackView(root, "keyframe-playervisible-foldout",
                        "Visible",
                        level => level.Game.PlayerEvents.Visibilities, typeof(OpPlayerKeyVisibleValue), editor,
                        operationPool, gameData)
                },
                {
                    KeyTrack.PlayerControl, new InspectorEventKeyBoolTrackView(root, "keyframe-playercontrol-foldout",
                        "Control",
                        level => level.Game.PlayerEvents.Controls, typeof(OpPlayerKeyControlValue), editor,
                        operationPool, gameData)
                },
                {
                    KeyTrack.PlayerCollision, new InspectorEventKeyBoolTrackView(root,
                        "keyframe-playercollision-foldout", "Collision",
                        level => level.Game.PlayerEvents.Collisions, typeof(OpPlayerKeyCollisionValue), editor,
                        operationPool, gameData)
                },
                {
                    KeyTrack.PlayerSize, new InspectorEventKeyPlayerFloatTrackView(root, "keyframe-playersize-foldout",
                        "Player.Size",
                        ValueRules.MinPlayerSize, level => level.Game.PlayerEvents.Sizes, typeof(OpPlayerKeySizeValue),
                        settings, editor, operationPool, gameData, loc)
                },
                {
                    KeyTrack.PlayerSpeed, new InspectorEventKeyPlayerFloatTrackView(root,
                        "keyframe-playerspeed-foldout", "Player.Speed",
                        ValueRules.MinPlayerSpeed, level => level.Game.PlayerEvents.Speeds,
                        typeof(OpPlayerKeySpeedValue),
                        settings, editor, operationPool, gameData, loc)
                },
            };
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // OnChanged, not OnAdd/OnRemove: the latter fire per key, so one Undo restoring a
            // five-key selection would rebind five times, and KeySelectionService's bulk deselects
            // would rebind once per key on the way out too.
            _keySelection.OnChanged.Subscribe(_ => MarkDirty()).AddTo(_disposables);
            var refreshGate = new HiddenRefreshGate(Root, OnOperationApplied).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);

            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(_disposables);
            _ease.SubscribeCallback<ClickEvent>(OnEaseClicked).AddTo(_disposables);
            _prev.SubscribeCallback<ClickEvent>(OnPrevClicked).AddTo(_disposables);
            _next.SubscribeCallback<ClickEvent>(OnNextClicked).AddTo(_disposables);
            _frameField.SubscribeCallbackValue(_frameChangedRunner.CallAsync).AddTo(_disposables);

            Rebind(); // a selection can already exist by the time this view initializes
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _pendingRebind?.Pause();
            _pendingRebind = null;
            _disposables.Dispose();
            _frameChangedRunner.Dispose();
            _brief.Dispose();
            foreach (var trackView in _trackViews.Values)
                trackView.Dispose();
            foreach (var trackView in _audioTrackViews.Values)
                trackView.Dispose();
            foreach (var trackView in _eventTrackViews.Values)
                trackView.Dispose();
        }

        private void MarkDirty()
        {
            _pendingRebind?.Pause();
            _pendingRebind = Root.schedule.Execute(Rebind);
        }

        private void Rebind()
        {
            _pendingRebind?.Pause();
            _pendingRebind = null;

            _selectedKeys.Clear();
            if (_gameData.Level != null)
                foreach (var key in _keySelection.SelectedKeys)
                    _selectedKeys.Add(key);

            KeySelectionGrouping.Split(_selectedKeys, _objectKeysByTrack, _audioKeysByTrack, _eventFramesByTrack);
            BindTracks();
        }

        private void BindTracks()
        {
            var any = _selectedKeys.Count > 0;
            _core.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;

            foreach (var pair in _trackViews)
            {
                if (!any || !_objectKeysByTrack.TryGetValue(pair.Key, out var keys) || keys.Count == 0)
                {
                    pair.Value.Unbind();
                    continue;
                }

                _objectTargets.Clear();
                for (var i = 0; i < keys.Count; i++)
                {
                    // A raw id can outlive what it named (Prefab Mode swap, an Undo that removed the
                    // object) - skip it rather than blanking the whole track.
                    if (!_gameData.ActiveObjectScope.TryGetObject(keys[i].AsObjectId, out var obj)) continue;
                    _objectTargets.Add(new ObjectKeyTarget(obj, keys[i].Frame));
                }

                pair.Value.Bind(_objectTargets);
            }

            foreach (var pair in _audioTrackViews)
            {
                if (!any || !_audioKeysByTrack.TryGetValue(pair.Key, out var keys) || keys.Count == 0)
                {
                    pair.Value.Unbind();
                    continue;
                }

                _audioTargets.Clear();
                for (var i = 0; i < keys.Count; i++)
                {
                    var track = FindTrack(keys[i].AsAudioId);
                    if (track == null) continue;
                    _audioTargets.Add(new AudioKeyTarget(keys[i].AsAudioId, track, keys[i].Frame));
                }

                pair.Value.Bind(_audioTargets);
            }

            foreach (var pair in _eventTrackViews)
            {
                if (!any || !_eventFramesByTrack.TryGetValue(pair.Key, out var frames) || frames.Count == 0)
                {
                    pair.Value.Unbind();
                    continue;
                }

                pair.Value.Bind(frames);
            }

            RefreshBaseFields();
        }

        // Undo/Redo (and any other Execute) routes through AnyApplied same as a fresh edit - the
        // bound track leaves must be re-Bind()'ed here or their displayed values go stale whenever
        // the operation that changed them wasn't their own edit (e.g. an Undo reverting a value this
        // view never itself pushed). Every leaf's Bind is safe/cheap to call again while already
        // bound (same reasoning as every object inspector's refresh). Deferred while hidden.
        private void OnOperationApplied()
        {
            if (_selectedKeys.Count == 0) return;
            BindTracks();
        }

        // The one key a single-selection action can act on - navigation and the frame field both
        // need it, and both are meaningless once several keys are selected.
        private bool TryGetSingleKey(out KeyId key)
        {
            key = default;
            if (_selectedKeys.Count != 1) return false;
            key = _selectedKeys[0];
            return true;
        }

        private void RefreshBaseFields()
        {
            if (_selectedKeys.Count == 0)
            {
                _brief.Clear();
                _frameView.ClearGlobalFrame(string.Empty);
                _easePreview.SetPoints(System.Array.Empty<Vector2>());
                RefreshNavigation();
                return;
            }

            RefreshBriefInfo();
            RefreshFrameField();
            RefreshEase();
            RefreshNavigation();
        }

        private void RefreshBriefInfo()
        {
            var tracks = KeySelectionGrouping.CountNonEmpty(_objectKeysByTrack)
                         + KeySelectionGrouping.CountNonEmpty(_audioKeysByTrack)
                         + KeySelectionGrouping.CountNonEmpty(_eventFramesByTrack);
            _brief.Set(BriefInfoFormatter.ForKeys(_selectedKeys, tracks));
        }

        // An event key is already level-global; the other two are local to whatever they hang off,
        // exactly like a span's own fields. A key whose owner cannot be found falls back to the
        // local number rather than to nothing - the same fallback the summary line used to carry.

        /// <summary> Where on the LEVEL's timeline this key sits. </summary>
        private int GlobalFrameOf(KeyId key)
        {
            if (key.IsEventKey) return key.Frame;

            if (key.IsAudioKey)
            {
                var track = FindTrack(key.AsAudioId);
                return track == null ? key.Frame : track.Span.ToGlobalFrame(key.Frame);
            }

            return _gameData.ActiveObjectScope.TryGetObject(key.AsObjectId, out var obj)
                ? obj.Span.ToGlobalFrame(key.Frame)
                : key.Frame;
        }

        // Editing the frame MOVES a keyframe, and Frame is unique per track
        // (RuleCollectionUnique) - typing one number for several selected keys would collapse them
        // onto each other and silently drop all but one. Shown as a dash and disabled instead; the
        // relative tool for moving several keys at once is the timeline drag.
        private void RefreshFrameField()
        {
            if (TryGetSingleKey(out var key))
            {
                MixedValueUI.Write(_frameField, false, key.Frame);
                _frameView.SetGlobalFrame(GlobalFrameOf(key));
                _frameField.SetEnabled(true);
                return;
            }

            var frames = _selectedKeys;
            var agrees = true;
            for (var i = 1; i < frames.Count; i++)
                if (frames[i].Frame != frames[0].Frame)
                {
                    agrees = false;
                    break;
                }

            MixedValueUI.Write(_frameField, !agrees, frames[0].Frame);
            // A global frame is one key's absolute position, and several keys on several tracks do
            // not share one - the readout blanks rather than showing the first key's.
            _frameView.ClearGlobalFrame(MixedValueUI.Dash);
            _frameField.SetEnabled(false);
        }

        private void RefreshEase()
        {
            var hasEase = false;
            var mixed = false;
            EaseType? common = null;

            foreach (var view in BoundEaseViews())
            {
                hasEase = true;
                var ease = view.Ease;
                if (ease == null)
                {
                    mixed = true;
                    continue;
                }

                if (common == null) common = ease;
                else if (common.Value != ease.Value) mixed = true;
            }

            _ease.SetEnabled(hasEase);

            // The button holds an EasePreviewCanvas rather than a label, so a disagreement is shown
            // by clearing the curve and dimming the button - writing a dash into its text would
            // draw on top of the canvas instead of replacing it.
            MixedValueUI.Set(_ease, hasEase && (mixed || common == null));
            if (!hasEase || mixed || common == null)
            {
                _easePreview.SetPoints(System.Array.Empty<Vector2>());
                return;
            }

            RefreshEasePreview(common.Value);
        }

        // Every currently bound track that has an Ease at all, as one sequence - the Ease button is
        // cross-track by design, so both reading it and writing it iterate the same set.
        private IEnumerable<(EaseType? Ease, IInspectorKeyTrackView Object, IInspectorAudioKeyTrackView Audio,
            IInspectorEventKeyTrackView Event)> BoundEaseViews()
        {
            foreach (var pair in _trackViews)
            {
                if (!_objectKeysByTrack.TryGetValue(pair.Key, out var keys) || keys.Count == 0) continue;
                yield return (pair.Value.CurrentEase, pair.Value, null, null);
            }

            foreach (var pair in _audioTrackViews)
            {
                if (!_audioKeysByTrack.TryGetValue(pair.Key, out var keys) || keys.Count == 0) continue;
                yield return (pair.Value.CurrentEase, null, pair.Value, null);
            }

            foreach (var pair in _eventTrackViews)
            {
                if (!pair.Value.HasEase) continue;
                if (!_eventFramesByTrack.TryGetValue(pair.Key, out var frames) || frames.Count == 0) continue;
                yield return (pair.Value.CurrentEase, null, null, pair.Value);
            }
        }

        // ==================== Prev/Next keyframe navigation (keyframe-prev/keyframe-next buttons) ====================

        // Every domain (object/audio -> LocalTimelineView, event -> EventsTimelineView) already
        // maintains its own KeyId <-> (frame, lane) picture for whatever it currently shows - see
        // ITimelineKeyNavigation - so navigation here never needs its own copy of "sorted frames
        // per track", just picks which of the two timelines is relevant to the bound key's domain.
        private ITimelineKeyNavigation ResolveTimeline(KeyId key) => key.IsEventKey ? _eventsTimeline : _localTimeline;

        // Navigation replaces the selection with ONE neighbour, so it only makes sense from one
        // key - offering it for a multi-selection would silently throw the rest away.
        // The ARROWS are not text: they say which way the button moves the playhead, and they read
        // the same in every language. Only the word beside each one is translated.
        private string PrevText => "◀ " + _loc.Get("editor_keyframe_prev");
        private string NextText => _loc.Get("editor_keyframe_next") + " ▶";

        private void RefreshNavigation()
        {
            if (!TryGetSingleKey(out var key))
            {
                SetNavButton(_prev, false, null, PrevText);
                SetNavButton(_next, false, null, NextText);
                return;
            }

            var timeline = ResolveTimeline(key);

            var hasPrev = timeline.TryGetNeighborKey(key, -1, out var prevKey);
            var hasNext = timeline.TryGetNeighborKey(key, 1, out var nextKey);

            SetNavButton(_prev, hasPrev, hasPrev ? prevKey.Frame : null, PrevText);
            SetNavButton(_next, hasNext, hasNext ? nextKey.Frame : null, NextText);
        }

        private static void SetNavButton(Button button, bool enabled, int? targetFrame, string baseText)
        {
            button.SetEnabled(enabled);
            button.text = enabled && targetFrame.HasValue ? $"{baseText} ({targetFrame.Value})" : baseText;
        }

        private void OnPrevClicked(ClickEvent evt) => NavigateTo(-1);
        private void OnNextClicked(ClickEvent evt) => NavigateTo(1);

        private void NavigateTo(int direction)
        {
            if (!TryGetSingleKey(out var key)) return;
            var timeline = ResolveTimeline(key);
            if (!timeline.TryGetNeighborKey(key, direction, out var neighbor)) return;

            // Re-selecting rebinds everything (OnKeyRemove/OnKeyAdd -> RefreshBaseFields ->
            // RefreshNavigation), same pattern OnFrameChanged's own re-select already follows.
            _keySelection.Deselect(key);
            _keySelection.Select(neighbor);
            timeline.TryFocusKey(neighbor);
        }

        private void RefreshEasePreview(EaseType ease)
        {
            foreach (var preset in _gameResources.EasePresets)
            {
                if (preset.Ease != ease) continue;
                _easePreview.SetPoints(preset.Points);
                return;
            }

            _easePreview.SetPoints(System.Array.Empty<Vector2>()); // no matching preset asset assigned yet
        }

        private LevelTrack FindTrack(AudioId audioId)
        {
            if (_gameData.Level == null) return null;
            return _gameData.Level.Audio.Tracks.GetValueOrDefault(audioId);
        }

        // Reuses the existing STRUCTURAL Move operation (Assets/Code/GameEditor/Operations/Keyframes)
        // - editing the frame moves where the keyframe sits, it doesn't touch its payload/Ease.
        // Reads _frameField.value (the live field), NOT evt.newValue - ChangeEvent<T> is pooled by
        // UI Toolkit and its fields get reset once the event finishes dispatching, so reading
        // evt.newValue after the AsyncRunner's debounce delay reads stale/reset data (always 0) -
        // same reasoning InspectorRectView's span field already follows.
        private UniTask OnFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (!TryGetSingleKey(out var key)) return UniTask.CompletedTask;

            if (key.IsEventKey)
            {
                var track = (KeyTrack)key.Track;
                var maxFrame = FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration);
                var newEventFrame = Mathf.Clamp(_frameField.value, FrameRules.MinFrame, maxFrame);
                if (newEventFrame == key.Frame)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                var eventOperation =
                    (ILevelKeyframeOperation)_operationPool.Get(LevelKeyOperationTypes.GetStructural(track));
                eventOperation.InitMove(key.Frame, newEventFrame);
                _editor.Execute((LevelEditorOperation)eventOperation, _gameData);

                if (eventOperation.MoveSkipped)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                _keySelection.Deselect(key);
                _keySelection.Select(KeyId.Event((int)track, newEventFrame));
                return UniTask.CompletedTask;
            }

            if (key.IsAudioKey)
            {
                var boundTrack = FindTrack(key.AsAudioId);
                if (boundTrack == null) return UniTask.CompletedTask;
                var audioDuration = boundTrack.Span.FrameDuration;
                var newAudioFrame = Mathf.Clamp(_frameField.value, FrameRules.MinFrame, FrameRules.LastFrameOf(audioDuration));
                if (newAudioFrame == key.Frame)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                var audioOperation =
                    (IAudioKeyframeOperation)_operationPool.Get(
                        AudioKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                audioOperation.InitMove(key.AsAudioId, key.Frame, newAudioFrame);
                _editor.Execute((LevelEditorOperation)audioOperation, _gameData);

                if (audioOperation.MoveSkipped)
                {
                    _frameField.SetValueWithoutNotify(key.Frame);
                    return UniTask.CompletedTask;
                }

                _keySelection.Deselect(key);
                _keySelection.Select(new KeyId(key.AsAudioId, key.Track, newAudioFrame));
                return UniTask.CompletedTask;
            }

            if (!_gameData.ActiveObjectScope.TryGetObject(key.AsObjectId, out var boundObject))
                return UniTask.CompletedTask;
            // A FRAME IS A CELL AND A DURATION IS A BOUNDARY, so the last LOCAL frame a keyframe can
            // sit on is `FrameRules.LastFrameOf(FrameDuration)` - an object 600 frames long holds
            // frames 1..600, and 601 is the
            // end boundary rather than a frame of it. Both this and the audio branch above clamped to
            // the duration itself, which let the inspector place a keyframe one past the end of the
            // thing it belongs to; the event branch had it right all along. See the root CLAUDE.md's
            // "Frames, spans and the timeline".
            var duration = boundObject.Span.FrameDuration;
            var newFrame = Mathf.Clamp(_frameField.value, FrameRules.MinFrame, FrameRules.LastFrameOf(duration));
            if (newFrame == key.Frame)
            {
                _frameField.SetValueWithoutNotify(key.Frame);
                return UniTask.CompletedTask;
            }

            var operation =
                (IKeyframeOperation)_operationPool.Get(
                    KeyOperationTypes.GetStructural((KeyTrack)key.Track, boundObject));
            operation.InitMove(key.AsObjectId, key.Frame, newFrame);
            _editor.Execute((LevelEditorOperation)operation, _gameData);

            // Target frame already held a different keyframe on this track - the operation
            // rejected the move (RuleCollectionUnique), so nothing actually moved. Reset the field
            // instead of re-selecting a KeyId no keyframe exists at.
            if (operation.MoveSkipped)
            {
                _frameField.SetValueWithoutNotify(key.Frame);
                return UniTask.CompletedTask;
            }

            // KeyId is (ObjectId, Track, Frame) - moving the frame changes identity, so re-select
            // the moved key (this also re-binds via OnKeyRemove/OnKeyAdd above).
            _keySelection.Deselect(key);
            _keySelection.Select(new KeyId(key.AsObjectId, key.Track, newFrame));
            return UniTask.CompletedTask;
        }

        // Every selected key, one undo step - the same batch shape DeleteSelectionService uses for
        // the Delete keybinding, and for the same reason: one press is one action.
        private void OnDeleteClicked(ClickEvent evt)
        {
            if (_selectedKeys.Count == 0) return;

            var keys = _selectedKeys.ToArray(); // snapshot - deselecting below mutates the live set
            using (var group = _editor.BeginGroup(_operationPool, _gameData))
            {
                foreach (var key in keys)
                {
                    if (key.IsEventKey)
                    {
                        var eventOperation =
                            (ILevelKeyframeOperation)group.Add(
                                LevelKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                        eventOperation.InitRemove(key.Frame);
                        continue;
                    }

                    if (key.IsAudioKey)
                    {
                        var audioOperation =
                            (IAudioKeyframeOperation)group.Add(
                                AudioKeyOperationTypes.GetStructural((KeyTrack)key.Track));
                        audioOperation.InitRemove(key.AsAudioId, key.Frame);
                        continue;
                    }

                    if (!_gameData.ActiveObjectScope.TryGetObject(key.AsObjectId, out var obj)) continue;

                    var operation =
                        (IKeyframeOperation)group.Add(KeyOperationTypes.GetStructural((KeyTrack)key.Track, obj));
                    operation.InitRemove(key.AsObjectId, key.Frame);
                }

                group.Commit();
            }

            foreach (var key in keys) _keySelection.Deselect(key);
        }

        // Cross-track by design: a selection spanning Position and Rotation gets ONE undo step, so
        // the batch is owned here and every bound track only ADDS to it (IInspectorKeyTrackView
        // .AddSetEase). That is the one place the operation layer's GroupBuilder reaches into a view
        // interface, and it is deliberate - the alternative is a service owning the batch for a
        // single caller.
        private void OnEaseClicked(ClickEvent evt)
        {
            if (_selectedKeys.Count == 0) return;

            EaseType? common = null;
            foreach (var view in BoundEaseViews())
            {
                if (view.Ease == null)
                {
                    common = null;
                    break;
                }

                if (common == null) common = view.Ease;
                else if (common.Value != view.Ease.Value)
                {
                    common = null;
                    break;
                }
            }

            _picker.Open(SearchPickerRequest.For(SearchDomain.Ease,
                SearchPayload.FromInt((int)(common ?? EaseType.Linear)),
                payload => ApplyEase((EaseType)payload.Int)));
        }

        private void ApplyEase(EaseType ease)
        {
            using var group = _editor.BeginGroup(_operationPool, _gameData);
            foreach (var view in BoundEaseViews())
            {
                view.Object?.AddSetEase(group, ease);
                view.Audio?.AddSetEase(group, ease);
                view.Event?.AddSetEase(group, ease);
            }

            group.Commit();
        }
    }
}