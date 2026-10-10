using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.SettingGroups.GameEditor;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using SimpleUITK;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UIElements;
using PointerIdStatic = UnityEngine.UIElements.PointerId;
using PointerTypeStatic = UnityEngine.UIElements.PointerType;
using BH.Services.Shared.UI;
using BH.Services.Shared.Elements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Roles: Utils/EditorInputRoles. Left = all author work (gizmo handle, pan, select within
    // ClickTolerance), middle pans, right is the preview AVATAR's (ControlService.OverrideHoldButton). While
    // the preview player exists, SetAvatarOwnsTouch leaves touches no role.

    public class EditorInputCameraView : View
    {
        public readonly struct PointerWorldEvent
        {
            public readonly int PointerId;
            public readonly float2 WorldPosition;

            public PointerWorldEvent(int pointerId, float2 worldPosition)
            {
                PointerId = pointerId;
                WorldPosition = worldPosition;
            }
        }

        private readonly Camera _camera;
        private readonly PanelSettings _panelSettings;

        // The `input-panel`, the hole the docked panels leave. Root (`input-camera`) is the full-screen
        // pointer surface; this is where the author can SEE.
        private readonly VisualElement _viewportPanel;

        private readonly CameraDragViewportSettings _settings;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly EditorSettings _editorSettings;
        private readonly GameData _gameData;

        // Read per gesture rather than cached, and that is deliberate: these are the author's own
        // preferences, so a change made in Settings has to reach the very next drag rather than the
        // next time the editor is opened. Nothing here is hot enough for a property lookup to matter.
        private EditorCameraSettings CameraSettings => _gameData.Settings.GameEditor.Camera;

        // A finger has no modifier key: a hold is its secondary press. One shared item, since a second finger
        // is a pinch and cancels it.
        private IVisualElementScheduledItem _longPress;
        private SecondaryPressGesture _secondaryPress;

        private const int MaxPointers = 2;

        /// <summary>How far a press may travel and still count as a click, in panel units.</summary>
        private const float ClickTolerance = 8f;

        /// <summary>How much bigger than the framed rect <see cref="FocusRect"/> leaves the
        /// viewport, so a filled-screen object still shows its own border.</summary>
        private const float FocusMargin = 1.08f;

        /// <summary>What <see cref="ResolveViewportRect"/> answers when `input-panel` can't be
        /// measured - the behaviour every focus call had before it was asked at all.</summary>
        private static readonly Rect FullScreenViewport = new(0f, 0f, 1f, 1f);

        private bool _avatarOwnsTouch;

        private readonly ObjectPool<Entry> _pool;
        private readonly Dictionary<int, Entry> _entries;

        /// <summary> True while any pointer is held on the viewport. </summary>
        public bool AnyPointerDown => _entries.Count > 0;

        // Raw pointer stream for world-space drag consumers (GizmosInputService); this view knows nothing of
        // gizmos or selection.
        private readonly Subject<PointerWorldEvent> _onPointerDown = new();
        private readonly Subject<PointerWorldEvent> _onPointerMove = new();
        private readonly Subject<PointerWorldEvent> _onPointerUp = new();
        private readonly Subject<(float2 worldPosition, bool multipleSelection)> _onClick = new();
        private readonly Subject<ContextMenuAnchor> _contextMenuRequested = new();

        public IObservable<PointerWorldEvent> OnPointerDown => _onPointerDown;
        public IObservable<PointerWorldEvent> OnPointerMove => _onPointerMove;
        public IObservable<PointerWorldEvent> OnPointerUp => _onPointerUp;

        /// <summary> Fires on pointer-up when the gesture was a plain click (not a drag, and not
        /// claimed by ClaimPointer - see OnPointerUp). SelectionService subscribes this instead of
        /// being called into directly. </summary>
        public IObservable<(float2 worldPosition, bool multipleSelection)> OnClick => _onClick;

        /// <summary> Fires when a press in the viewport asks for the context menu - the secondary
        /// button on a mouse, a hold on a finger. Carries where it was pressed in both spaces; what
        /// the menu then offers is EditorView's to decide, not this view's. </summary>
        public IObservable<ContextMenuAnchor> ContextMenuRequested => _contextMenuRequested;

        public EditorInputCameraView(Camera camera, PanelSettings panelSettings,
            CameraDragViewportSettings settings, MultiSelectModeService multiSelectMode, EditorSettings editorSettings,
            GameData gameData, VisualElement viewportPanel, VisualElement root) : base(root)
        {
            _camera = camera;
            _panelSettings = panelSettings;
            _viewportPanel = viewportPanel;
            _settings = settings;
            _multiSelectMode = multiSelectMode;
            _editorSettings = editorSettings;
            _gameData = gameData;

            _pool = ObjectPoolFactory.CreateDefault<Entry>(MaxPointers);
            _entries = new Dictionary<int, Entry>(MaxPointers);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            Root.RegisterCallback<PointerDownEvent>(HandlePointerDown);
            Root.RegisterCallback<PointerMoveEvent>(HandlePointerMove);
            Root.RegisterCallback<PointerUpEvent>(HandlePointerUp);
            Root.RegisterCallback<WheelEvent>(OnWheel);

            // The secondary button never becomes an Entry (no role): every mouse button shares one pointerId,
            // so an entry for it would block the next real press.
            _secondaryPress = new SecondaryPressGesture(Root,
                _gameData.Settings.GameEditor.Selection.LongPressMoveThreshold,
                OnSecondaryPress);

            _camera.transform.position = _settings.DefaultPosition;
            _camera.orthographicSize = _settings.DefaultSize;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Root.UnregisterCallback<PointerDownEvent>(HandlePointerDown);
            Root.UnregisterCallback<PointerMoveEvent>(HandlePointerMove);
            Root.UnregisterCallback<PointerUpEvent>(HandlePointerUp);
            Root.UnregisterCallback<WheelEvent>(OnWheel);

            _secondaryPress?.Dispose();
            _contextMenuRequested.Dispose();
        }

        // Both ways into the menu ask EditorInputRoles rather than deciding for themselves, which is
        // what keeps "the avatar owns the right button" written down once: with a preview player up,
        // this press is steering and the viewport must not put a menu on top of it.
        private void OnSecondaryPress(PointerUpEvent e)
        {
            if (EditorInputRoles.ResolveSecondaryPress(EditorSurface.Viewport, e.pointerType,
                    e.button, _avatarOwnsTouch) != PressRole.ContextMenu) return;

            RequestContextMenu(e.localPosition, e.position);
        }

        private void RequestContextMenu(Vector2 localPosition, Vector2 panelPosition)
        {
            var screenPosition = Root.LocalToWorld(localPosition);
            var world = _camera.transform.position.ToFloat2()
                        + _camera.ScreenToLocal2D(_panelSettings, screenPosition);

            _contextMenuRequested.OnNext(new ContextMenuAnchor(panelPosition.ToFloat2(), world));
        }

        // CONTAINED, never fitted by the shorter axis: the game camera letterboxes into the level's aspect, so
        // its whole rect must be on screen (CalculateContainHeight). Both calls frame into `input-panel`, not the
        // screen; the camera stays full-screen. Docs/Editor/EDITOR_VIEWS.md "Viewport input and framing".

        /// <summary> Frames the level camera's own rect. </summary>
        public void FocusCamera(RectTransform2D cameraTransform)
        {
            FocusRect(cameraTransform.position, cameraTransform.size, 1f);
        }

        // The object counterpart: any shape, framed with a MARGIN so its selection border is not cropped. The
        // camera rect takes none: it is a boundary judged by eye.

        /// <summary> Frames an axis-aligned world rect, filling the viewport up to
        /// <see cref="FocusMargin"/>. </summary>
        public void FocusRect(float2 center, float2 size) => FocusRect(center, size, FocusMargin);

        // The clamp is the pan/pinch one: ValueRules.MinZoom is 0, so a zero-size camera or object is
        // ordinary data. The panel offset is measured against the half-size that SURVIVED the clamp.
        private void FocusRect(float2 center, float2 size, float margin)
        {
            var viewport = ResolveViewportRect();
            var height = CameraMath.CalculateContainHeightViewport(size, _camera.aspect, viewport) * margin;

            var orthographicSize = math.clamp(height * 0.5f, CameraSettings.MinSize, CameraSettings.MaxSize);
            var halfSize = new float2(orthographicSize * _camera.aspect, orthographicSize);
            var position = CameraMath.CalculateViewportCenterPosition(center, halfSize, viewport);

            _camera.orthographicSize = orthographicSize;
            _camera.transform.position = new Vector3(position.x, position.y, _camera.transform.position.z);

            CommitFocus();
        }

        /// <summary> The screen fraction `input-panel` occupies, in Unity's bottom-up normalized
        /// viewport space. Falls back to the whole screen whenever the answer can't be trusted -
        /// before the first layout pass a worldBound is NaN, and a collapsed panel is zero-sized.
        /// </summary>
        private Rect ResolveViewportRect()
        {
            if (_viewportPanel == null) return FullScreenViewport;

            var resolution = _panelSettings.GetResolutionUI();
            if (resolution.x <= math.EPSILON || resolution.y <= math.EPSILON) return FullScreenViewport;

            var bounds = _viewportPanel.worldBound;
            if (float.IsNaN(bounds.width) || float.IsNaN(bounds.height) ||
                float.IsNaN(bounds.xMin) || float.IsNaN(bounds.yMax)) return FullScreenViewport;
            if (bounds.width <= math.EPSILON || bounds.height <= math.EPSILON) return FullScreenViewport;

            // A UI Toolkit rect is measured from the TOP, a viewport rect from the bottom - the same
            // single flip CameraMath.ScreenToLocalViewport2D makes, for the same reason.
            return new Rect(bounds.xMin / resolution.x, 1f - bounds.yMax / resolution.y,
                bounds.width / resolution.x, bounds.height / resolution.y);
        }

        // Every jump has to re-anchor the drag state as well as move the camera: _cameraStart /
        // _cameraSize are what an in-flight pan or pinch measures its delta against, and a pointer
        // still down while the camera teleported would otherwise snap the view straight back.
        private void CommitFocus()
        {
            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;

            foreach (var remainingEntry in _entries.Values)
                UpdateStart(remainingEntry);
        }

        private float2 _cameraStart;
        private float _cameraSize;

        private void HandlePointerDown(PointerDownEvent e)
        {
            if (_entries.Count >= MaxPointers)
            {
                // BHLogger.LogWarning($"OnPointerDown, can't process more pointers than {MaxPointers}");
                return;
            }

            var entry = _pool.Get();
            Start(entry, e.pointerId, e.position);
            AssignRoles(entry, e);

            // Asked BEFORE the duplicate check: all mouse buttons share one pointerId, so a role-less button
            // taking the slot would make the next press read as already in entries. Pressing it WHILE panning
            // is ordinary.
            if (!entry.Pans && !entry.Interacts && !entry.Selects)
            {
                Release(entry);
                return;
            }

            if (_entries.ContainsKey(e.pointerId))
            {
                BHLogger.LogWarning($"OnPointerDown, PointerId {e.pointerId} already in entries");
                Release(entry);
                return;
            }

            _entries.Add(e.pointerId, entry);

            Root.CapturePointer(e.pointerId);

            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;

            if (entry.Interacts)
                _onPointerDown.OnNext(new PointerWorldEvent(e.pointerId, _cameraStart + entry.LocalPosition));

            CancelLongPress(); // a second pointer is a pinch, never a hold

            // ...and never a click either, for the finger that leaves first AND the one left behind -
            // see EditorInputRoles.ResolveReleaseSelects, which is where that is written down. Marked
            // here rather than measured on release, because by then the evidence is gone.
            if (_entries.Count > 1)
                foreach (var live in _entries.Values)
                    live.Pinched = true;

            if (_entries.Count == 1 && entry.Selects && !entry.Claimed)
                _longPress = Root.schedule.Execute(() => FireLongPress(entry))
                    .StartingIn((long)(_gameData.Settings.GameEditor.Selection.LongPressDelay * 1000f));
        }

        // A hold is the finger's secondary press and opens the menu (multi-select is one of its items,
        // EditorInputRoles.ResolveHold). The press is still consumed: the release must not also select.
        private void FireLongPress(Entry entry)
        {
            CancelLongPress();
            if (!entry.IsValid || entry.Claimed || MovedBeyondClick(entry)) return;

            var pointerType = entry.IsTouch ? PointerTypeStatic.touch : PointerTypeStatic.mouse;
            if (EditorInputRoles.ResolveHold(EditorSurface.Viewport, pointerType, _avatarOwnsTouch)
                != HoldRole.ContextMenu) return;

            entry.LongPressFired = true;
            _contextMenuRequested.OnNext(new ContextMenuAnchor(entry.ScreenPosition,
                _cameraStart + entry.LocalPosition));
        }

        private void CancelLongPress()
        {
            _longPress?.Pause();
            _longPress = null;
        }

        private void HandlePointerMove(PointerMoveEvent e)
        {
            if (!_entries.TryGetValue(e.pointerId, out var entry))
            {
                // BHLogger.LogWarning($"OnPointerMove, PointerId {e.pointerId} not in entries");
                return;
            }

            Update(entry, e.position);

            if (_longPress != null && MovedBeyondClick(entry)) CancelLongPress();

            if (entry.Interacts)
                _onPointerMove.OnNext(new PointerWorldEvent(e.pointerId, _cameraStart + entry.LocalPosition));

            switch (_entries.Count)
            {
                case 1: // pan or drag
                {
                    // A gizmo handle claimed this pointer (see ClaimPointer) - it's driving its own
                    // drag via OnPointerMove above, the camera must not also pan underneath it.
                    if (entry.Claimed || !entry.Pans) break;

                    var delta = entry.LocalPosition - entry.StartLocalPosition;
                    var settings = CameraSettings;
                    var invertMultiplier = settings.Invert ? -1f : 1f;
                    delta.x *= invertMultiplier * settings.MoveSensitivityX;
                    delta.y *= invertMultiplier * settings.MoveSensitivityY;

                    _camera.transform.position = (_cameraStart + delta).ToVector3();
                    break;
                }
                case 2: // pinch to zoom
                {
                    var entries = GetEntries2();
                    var startDistance = GetStartDistance(entries.entry1, entries.entry2);

                    if (startDistance <= _settings.PinchToZoomEpsilon) break;

                    var distance = GetDistance(entries.entry1, entries.entry2);

                    var oldScreenCenter = GetStartScreenPosition(entries.entry1, entries.entry2);
                    var oldLocalCenter = _camera.ScreenToLocal2D(_panelSettings, oldScreenCenter);

                    var scaleFactor = startDistance / distance;
                    var newSize = math.clamp(_cameraSize * scaleFactor, CameraSettings.MinSize, CameraSettings.MaxSize);
                    _camera.orthographicSize = newSize;

                    var screenCenter = GetScreenPosition(entries.entry1, entries.entry2);
                    var localCenter = _camera.ScreenToLocal2D(_panelSettings, screenCenter);
                    var delta = oldLocalCenter - localCenter;

                    _cameraStart += delta;
                    _camera.transform.position = _cameraStart.ToVector3();
                    _cameraSize = _camera.orthographicSize;

                    // Update start positions for PinchToZoom
                    entries.entry1.UpdateStartPositions();
                    entries.entry2.UpdateStartPositions();

                    break;
                }
            }
        }

        private void HandlePointerUp(PointerUpEvent e)
        {
            // No entry is the ordinary case for a button this view has no role for (see HandlePointerDown)
            // - releasing the steering button is not something to warn about.
            if (!_entries.TryGetValue(e.pointerId, out var entry)) return;

            if (entry.Interacts)
                _onPointerUp.OnNext(new PointerWorldEvent(e.pointerId, _cameraStart + entry.LocalPosition));

            _entries.Remove(e.pointerId);
            CancelLongPress();

            // === (fix #1) === симметрично CapturePointer из OnPointerDown
            if (Root.HasPointerCapture(e.pointerId))
                Root.ReleasePointer(e.pointerId);

            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;

            switch (_entries.Count)
            {
                case 0:
                {
                    // A claimed pointer was a gizmo drag: no OnClick (ClaimPointer). "Did not drag" is a
                    // TOLERANCE, not IsDragging: the selecting button also pans, so a one-pixel twitch must
                    // still read as a click.
                    if (EditorInputRoles.ResolveReleaseSelects(entry.Selects, entry.Claimed,
                            entry.LongPressFired, entry.Pinched, MovedBeyondClick(entry)))
                    {
                        FireClick(entry);
                    }

                    break;
                }
                default:
                {
                    // Update start positions for PinchToZoom
                    foreach (var remainingEntry in _entries.Values)
                        UpdateStart(remainingEntry);
                    break;
                }
            }

            Release(entry);
        }

        private void Release(Entry entry)
        {
            entry.Reset();
            _pool.Release(entry);
        }

        private static bool MovedBeyondClick(Entry entry)
            => math.distance(entry.StartScreenPosition, entry.ScreenPosition) > ClickTolerance;

        // A modifier-click also ENTERS the mode, as in the timelines and the hierarchy; otherwise a
        // Ctrl-click built a multi-selection the toolbar never learned about.
        private void FireClick(Entry entry)
        {
            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            var worldPosition = _cameraStart + entry.LocalPosition;
            _onClick.OnNext((worldPosition, _multiSelectMode.AdditiveClick));
        }

        /// <summary> Called by a gizmo-drag consumer (GizmosInputService) right after it hit-tests
        /// a handle on this pointer's OnPointerDown, so the camera doesn't also pan/click for the
        /// same gesture - see HandlePointerMove's pan branch and HandlePointerUp's click gate. </summary>
        public void ClaimPointer(int pointerId)
        {
            if (_entries.TryGetValue(pointerId, out var entry))
                entry.Claimed = true;
        }

        private void OnWheel(WheelEvent e)
        {
            var delta = e.delta.y;
            var settings = CameraSettings;
            var scrollMultiplier = 1f + delta * settings.WheelMultiplier;
            var newSize = math.clamp(_camera.orthographicSize * scrollMultiplier,
                settings.MinSize, settings.MaxSize);

            if (settings.ZoomToMouse)
            {
                var lastScreenWorldPosition = Root.LocalToWorld(e.mousePosition);
                var lastWorldPosition = _camera.ScreenToLocal2D(_panelSettings, lastScreenWorldPosition);

                _camera.orthographicSize = newSize;

                var screenWorldPosition = Root.LocalToWorld(e.mousePosition);
                var worldPosition = _camera.ScreenToLocal2D(_panelSettings, screenWorldPosition);
                var deltaPos = worldPosition - lastWorldPosition;
                _camera.transform.position -= deltaPos.ToVector3();
            }
            else
            {
                _camera.orthographicSize = newSize;
            }
        }

        /// <summary> What this gesture is allowed to do, decided once on pointer-down - see
        /// <see cref="EditorInputRoles.ResolveViewportRoles"/> for the table itself. </summary>
        private void AssignRoles(Entry entry, PointerDownEvent e)
        {
            var roles = EditorInputRoles.ResolveViewportRoles(e.pointerType, e.button, _avatarOwnsTouch);

            entry.IsTouch = e.pointerType == PointerTypeStatic.touch;
            entry.Pans = roles.Pans;
            entry.Interacts = roles.Interacts;
            entry.Selects = roles.Selects;
        }

        // Called when the preview player appears or goes away. Running touches are ENDED, the up event first
        // so GizmosInputService commits as on a real release; flipping the flag would strand a pan and a
        // gizmo drag.

        /// <summary> Hands every touch to the avatar, or takes them back. Mouse and pen are untouched
        /// either way. </summary>
        public void SetAvatarOwnsTouch(bool owns)
        {
            if (_avatarOwnsTouch == owns) return;
            _avatarOwnsTouch = owns;

            if (!owns) return;
            EndTouchGestures();
        }

        private void EndTouchGestures()
        {
            using var pooled = ListPool<int>.Get(out var touchIds);

            foreach (var pair in _entries)
            {
                if (pair.Value.IsTouch) touchIds.Add(pair.Key);
            }

            foreach (var pointerId in touchIds)
            {
                if (!_entries.TryGetValue(pointerId, out var entry)) continue;

                if (entry.Interacts)
                    _onPointerUp.OnNext(new PointerWorldEvent(pointerId, _cameraStart + entry.LocalPosition));

                _entries.Remove(pointerId);

                if (Root.HasPointerCapture(pointerId))
                    Root.ReleasePointer(pointerId);

                Release(entry);
            }

            _cameraStart = _camera.transform.position.ToFloat2();
            _cameraSize = _camera.orthographicSize;

            // The pinch's other finger may have survived (a pen, a mouse) - whatever is left restarts
            // its gesture from where it currently is, same as it does after an ordinary pointer-up.
            foreach (var remainingEntry in _entries.Values)
                UpdateStart(remainingEntry);
        }

        private void Start(Entry entry, int pointerId, Vector3 inputPosition)
        {
            entry.PointerId = pointerId;
            entry.StartScreenPosition = Root.LocalToWorld(inputPosition);
            entry.StartLocalPosition = _camera.ScreenToLocal2D(_panelSettings, entry.StartScreenPosition);
            entry.ScreenPosition = entry.StartScreenPosition;
            entry.LocalPosition = entry.StartLocalPosition;
            entry.IsDown = true;
            // Debug.Log($"OnDown, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }

        private void Update(Entry entry, Vector3 inputPosition)
        {
            entry.IsDragging = true;
            entry.ScreenPosition = Root.LocalToWorld(inputPosition);
            entry.LocalPosition = _camera.ScreenToLocal2D(_panelSettings, entry.ScreenPosition);
            // Debug.Log($"Update, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }

        private void UpdateStart(Entry entry)
        {
            entry.IsDragging = true;
            entry.StartScreenPosition = entry.ScreenPosition;
            entry.StartLocalPosition = _camera.ScreenToLocal2D(_panelSettings, entry.ScreenPosition);
            // Debug.Log($"UpdateStart, PointerId={entry.PointerId}, Screen={entry.ScreenPosition}, World={entry.LocalPosition}");
        }

        private static float GetStartDistance(Entry entry1, Entry entry2)
            => Vector2.Distance(entry1.StartScreenPosition, entry2.StartScreenPosition);

        private static float GetDistance(Entry entry1, Entry entry2)
            => Vector2.Distance(entry1.ScreenPosition, entry2.ScreenPosition);

        private static float2 GetStartScreenPosition(Entry entry1, Entry entry2)
            => (entry1.StartScreenPosition + entry2.StartScreenPosition) * 0.5f;

        private static float2 GetScreenPosition(Entry entry1, Entry entry2)
            => (entry1.ScreenPosition + entry2.ScreenPosition) * 0.5f;

        private static float2 GetStartLocalPosition(Entry entry1, Entry entry2)
            => (entry1.StartLocalPosition + entry2.StartLocalPosition) * 0.5f;

        private static float2 GetLocalPosition(Entry entry1, Entry entry2)
            => (entry1.LocalPosition + entry2.LocalPosition) * 0.5f;

        private class Entry
        {
            public int PointerId = PointerIdStatic.invalidPointerId;
            public float2 StartScreenPosition = float2.zero;
            public float2 ScreenPosition = float2.zero;
            public float2 StartLocalPosition = float2.zero;
            public float2 LocalPosition = float2.zero;

            public bool IsDown = false;
            public bool IsDragging = false;
            public bool Claimed = false;

            /// <summary>Whether this pointer is a finger - the one kind the avatar can take away.</summary>
            public bool IsTouch = false;

            /// <summary>May move the camera - a left or middle mouse button, or any touch/pen.</summary>
            public bool Pans = false;

            /// <summary>May hit-test and drag gizmos - a left mouse button, or any touch/pen.</summary>
            public bool Interacts = false;

            /// <summary>May select on release - a left mouse button, or any touch/pen.</summary>
            public bool Selects = false;

            /// <summary>A long press already selected through this pointer - its release must not
            /// also fire a click, which would toggle straight back off what it just added.</summary>
            public bool LongPressFired = false;

            /// <summary>A second pointer was down at the same time as this one, so this gesture was a
            /// pinch and its release selects nothing - it stays set after the other pointer leaves.</summary>
            public bool Pinched = false;

            public bool IsValid => PointerId != PointerIdStatic.invalidPointerId;

            public void UpdateStartPositions()
            {
                StartScreenPosition = ScreenPosition;
                StartLocalPosition = LocalPosition;
            }

            public void Reset()
            {
                // var prevPointerId = PointerId;
                PointerId = PointerIdStatic.invalidPointerId;
                StartScreenPosition = float2.zero;
                StartLocalPosition = float2.zero;
                ScreenPosition = float2.zero;
                LocalPosition = float2.zero;
                IsDown = false;
                IsDragging = false;
                Claimed = false;
                IsTouch = false;
                Pans = false;
                Interacts = false;
                Selects = false;
                LongPressFired = false;
                Pinched = false;
                // Debug.Log($"Reset, PointerId={prevPointerId}");
            }
        }

        private Entry GetEntries1()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            return enumerator.Current;
        }

        private (Entry entry1, Entry entry2) GetEntries2()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            var entry1 = enumerator.Current;
            enumerator.MoveNext();
            var entry2 = enumerator.Current;
            return (entry1, entry2);
        }

        private (Entry entry1, Entry entry2, Entry entry3) GetEntries3()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            var entry1 = enumerator.Current;
            enumerator.MoveNext();
            var entry2 = enumerator.Current;
            enumerator.MoveNext();
            var entry3 = enumerator.Current;
            return (entry1, entry2, entry3);
        }

        private (Entry entry1, Entry entry2, Entry entry3, Entry entry4) GetEntries4()
        {
            using var enumerator = _entries.Values.GetEnumerator();
            enumerator.MoveNext();
            var entry1 = enumerator.Current;
            enumerator.MoveNext();
            var entry2 = enumerator.Current;
            enumerator.MoveNext();
            var entry3 = enumerator.Current;
            enumerator.MoveNext();
            var entry4 = enumerator.Current;
            return (entry1, entry2, entry3, entry4);
        }
    }
}