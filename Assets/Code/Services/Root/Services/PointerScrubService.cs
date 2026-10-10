using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared.UI;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // One registration on the PANEL ROOT, so every field (authored, built in C#, pooled) is reached with
    // no opt-in. Mouse is never touched; nothing is ever captured; Reset alone ends a drag, and a second
    // PointerDown with the live id re-arms. Why, and the latch it prevents: Docs/Issues/TEXT_INPUT_HISTORY.md

    /// <summary> Turns finger strokes on value fields into drags, and taps into the input window. </summary>
    public class PointerScrubService : IInitializable, IDisposable, IFieldInputOpener
    {
        private readonly ScreenPanel _panel;
        private readonly FieldInputWindowView _window;

        // Resolved once, from Device.Application rather than Application, so the Device Simulator is
        // honoured - the same word ControlService turns on for the same reason.
        private readonly bool _mobile = UnityEngine.Device.Application.isMobilePlatform;

        // One answer to "is this a finger-only device"; see Docs/Issues/TEXT_INPUT_HISTORY.md section 9.
        public bool IsMobile => _mobile;

        // The two value fields that are drawn by a Label instead of a BaseField, and therefore cannot
        // be found in the tree by type. They register themselves; nothing else is expected to.
        private readonly Dictionary<VisualElement, Zone> _zones = new();

        private VisualElement _root;

        private ScrubGesture _gesture;
        private int _pointerId = PointerId.invalidPointerId;
        private IScrubTarget _scrub;

        // Whether the target was told a drag STARTED. A stroke can end on any of four paths and the
        // value has to be told on every one of them, or it goes on refusing to follow whatever else
        // writes to it - the time counter stops following the playhead, most visibly.
        private bool _dragging;
        private IReadOnlyList<IFieldInputTarget> _row = Array.Empty<IFieldInputTarget>();
        private int _rowIndex;

        public PointerScrubService(ScreenPanel panel, FieldInputWindowView window)
        {
            _panel = panel;
            _window = window;
        }

        public void Initialize()
        {
            if (!_mobile) return;

            _root = _panel.Root;
            if (_root == null) return;

            _root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            _root.RegisterCallback<PointerCancelEvent>(OnPointerCancel, TrickleDown.TrickleDown);
        }

        public void Dispose()
        {
            if (_root != null)
            {
                _root.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
                _root.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
                _root.UnregisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
                _root.UnregisterCallback<PointerCancelEvent>(OnPointerCancel, TrickleDown.TrickleDown);
            }

            Reset();

            _zones.Clear();
            _root = null;
        }

        /// <summary>
        /// Registers a drag zone for a value field that is not a <see cref="BaseField{T}"/> - the
        /// editor's time and speed labels. Harmless on desktop, where nothing here runs.
        /// </summary>
        public void RegisterZone<T>(VisualElement zone, IValueField<T> field, string title, FieldInputKind kind)
        {
            if (zone == null || field == null) return;

            _zones[zone] = new Zone(ScrubTargets.For(field),
                FieldInputTargets.ForValueField(field, title, kind));
        }

        /// <summary> Drops a zone registered by <see cref="RegisterZone{T}"/>. </summary>
        public void UnregisterZone(VisualElement zone)
        {
            if (zone == null) return;

            _zones.Remove(zone);

            // A zone goes away when its screen does, and a stroke still live on it is a stroke whose
            // target is about to be disposed. This service outlives every screen, so nothing else
            // would ever clear it.
            if (_gesture.Phase != ScrubPhase.Idle) Reset();
        }

        // Also reached WITHOUT a press: a screen that focuses its own field in code would open the system
        // keyboard over the layout. The caller keeps Focus() for the false branch (desktop edits in place).

        /// <summary>
        /// Opens the input window on a field nothing pressed. False on desktop, where the caller
        /// should focus the field itself, and for an element that is not an editable field.
        /// </summary>
        public bool TryOpenFor(VisualElement field)
        {
            if (!_mobile || field == null) return false;

            var row = FieldInputRow.Collect(field, out var index);
            if (row.Count == 0) return false;

            _window.Open(row, index);
            return true;
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            // The mouse keeps FieldMouseDragger. Nothing here may see it.
            // Fully qualified: UnityEngine has a PointerType enum of its own, and this is the
            // UI Toolkit one - a set of string constants, which is what `pointerType` holds.
            if (evt.pointerType == UnityEngine.UIElements.PointerType.mouse) return;

            // No compatibility-event suppression: FieldMouseDragger is pointer-driven on this Editor.
            // TEXT_INPUT_HISTORY.md section 9.

            // A pointer cannot go down twice without coming up, so a press carrying the id of the
            // stroke we believe is live is that stroke's lost end - drop it and arm this one. Any
            // OTHER id is a second finger, and one stroke owns the gesture. See the header.
            if (_gesture.Phase != ScrubPhase.Idle)
            {
                if (evt.pointerId != _pointerId) return;
                Reset();
            }

            if (evt.target is not VisualElement target) return;

            // The bar's own field is the one field on screen that IS edited in place.
            if (_window.OwnsElement(target)) return;

            if (TryResolveZone(target, out var zone))
            {
                Begin(evt, zone.Scrub, new[] { zone.Input }, 0);
                return;
            }

            var field = FieldInputRow.FindField(target);
            if (field == null) return;

            var row = FieldInputRow.Collect(target, out var index);
            if (row.Count == 0) return;

            // A field that drags itself keeps its drag: the gesture is armed with no target, a watcher
            // that only turns a tap into the input window. TEXT_INPUT_HISTORY.md sections 9.1-9.2.
            if (field is IValueField<float> or IValueField<int>)
            {
                Begin(evt, null, row, index);
                return;
            }

            // A text field has nothing to drag, so the press is the whole gesture: consumed here, so
            // the field never takes focus and the system keyboard never opens behind the layout.
            _window.Open(row, index);
            evt.StopImmediatePropagation();
        }

        private void Begin(PointerDownEvent evt, IScrubTarget scrub, IReadOnlyList<IFieldInputTarget> row, int index)
        {
            _scrub = scrub;
            _row = row;
            _rowIndex = index;
            _pointerId = evt.pointerId;

            _gesture.Begin(evt.position);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_gesture.Phase == ScrubPhase.Idle) return;
            if (evt.pointerId != _pointerId) return;

            var phase = _gesture.Move(evt.position);

            switch (phase)
            {
                // No target means this stroke was only ever being watched for a tap, and it has just
                // stopped being one - the field's own dragger has it from here.
                case ScrubPhase.Scrubbing:
                    if (_scrub == null) Reset();
                    else Drag(evt);
                    break;

                // The stroke belongs to a ScrollView. Dropped whole, and never re-armed for the rest
                // of this stroke - see ScrubGesture.
                case ScrubPhase.Rejected:
                    Reset();
                    break;
            }
        }

        private void Drag(PointerMoveEvent evt)
        {
            // NOTHING IS CAPTURED, and that is the whole of it - see the header for why the capture
            // this used to take was worth less than it cost.
            if (!_dragging)
            {
                _dragging = true;
                _scrub.Start();
            }

            _scrub.Apply(evt.deltaPosition);

            // Consumed only once the stroke IS a scrub: below the threshold the press still belongs
            // to whatever it landed on.
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_gesture.Phase == ScrubPhase.Idle) return;
            if (evt.pointerId != _pointerId) return;

            var scrubbed = _gesture.IsScrubbing;
            var tap = _gesture.End();

            // The drag is ended by Reset, on this path and on every other one alike.
            if (scrubbed)
            {
                evt.StopPropagation();
            }
            else if (tap && _row.Count > 0)
            {
                _window.Open(_row, _rowIndex);
                evt.StopPropagation();
            }

            Reset();
        }

        // The OS took the stroke - a call, a notification, a second finger. Nothing is committed and
        // nothing is opened.
        private void OnPointerCancel(PointerCancelEvent evt)
        {
            if (evt.pointerId != _pointerId) return;

            _gesture.Cancel();
            Reset();
        }

        private void Reset()
        {
            // Ended only if it was ever begun - StopDragging on a field that never started one
            // re-reads its text and writes the value back.
            if (_dragging)
            {
                _scrub?.Stop();
                _dragging = false;
            }

            _gesture.Cancel();
            _scrub = null;
            _row = Array.Empty<IFieldInputTarget>();
            _rowIndex = 0;
            _pointerId = PointerId.invalidPointerId;
        }

        private bool TryResolveZone(VisualElement element, out Zone zone)
        {
            for (var e = element; e != null; e = e.parent)
                if (_zones.TryGetValue(e, out zone))
                    return true;

            zone = default;
            return false;
        }

        private readonly struct Zone
        {
            public readonly IScrubTarget Scrub;
            public readonly IFieldInputTarget Input;

            public Zone(IScrubTarget scrub, IFieldInputTarget input)
            {
                Scrub = scrub;
                Input = input;
            }
        }
    }
}