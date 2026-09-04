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
    // ONE REGISTRATION ON THE PANEL ROOT, and every field in the game is reachable by a finger. The
    // same payoff HintRouter records: every screen, every modal and every pooled row is a descendant
    // of this element, so a field authored in .uxml, one built in C# and one cloned into a list at
    // frame 40000 are all handled identically and none of them opts in.
    //
    // That is not a preference here, it is the only workable shape. Numeric fields are declared in
    // both directions - 55 in EditorScreen.uxml, 64 in LevelSettingsScreen.uxml, plus every one
    // built by GeneratorFormBuilder and RawFieldFactory at runtime - so a manipulator attached at
    // construction would cover the smaller half of them.
    //
    // WHAT THIS FIXES: Unity's manual states that in a runtime panel "touch, pens, or other pointing
    // devices generate other events, not mouse events". The project's whole scrub mechanism -
    // FieldMouseDragger, inside every FloatField and behind the editor's time and speed labels -
    // listens to mouse events, so on a phone no value could be dragged at all.
    //
    // MOUSE IS NEVER TOUCHED, deliberately: this ignores the mouse pointer entirely, so the desktop
    // keeps FieldMouseDragger and its exact behaviour, and no value can receive one delta twice.
    //
    // A STROKE IS ONE OF THREE THINGS and ScrubGesture decides which - a horizontal drag edits the
    // value, a vertical one belongs to the ScrollView the field sits in, and a press that never
    // moves opens the input window. The window is the whole of text entry on a phone: fields are
    // never focused in place, so the system keyboard cannot cover the field being edited.

    /// <summary> Turns finger strokes on value fields into drags, and taps into the input window. </summary>
    public class PointerScrubService : IInitializable, IDisposable, IFieldInputOpener
    {
        private readonly ScreenPanel _panel;
        private readonly FieldInputWindowView _window;

        // Resolved once, from Device.Application rather than Application, so the Device Simulator is
        // honoured - the same word ControlService turns on for the same reason.
        private readonly bool _mobile = UnityEngine.Device.Application.isMobilePlatform;

        // ONE ANSWER TO "IS THIS A FINGER-ONLY DEVICE", read by whoever also installs a
        // FieldMouseDragger. That dragger is not inert on a phone the way it looks: UI Toolkit sends
        // COMPATIBILITY MOUSE EVENTS for the primary touch, so it starts a drag and takes the mouse
        // capture from a finger - and the moment this service captures the pointer for a scrub, the
        // compatibility MouseUp that would have ended it is never sent. The dragger is then stuck
        // holding the capture with `dragging` still true, so every later touch anywhere on screen is
        // routed into it and moves that value. The editor's time label is where it was found: any
        // touch plus a sideways move scrubbed the level, from a frame it had remembered.
        public bool IsMobile => _mobile;

        // The two value fields that are drawn by a Label instead of a BaseField, and therefore cannot
        // be found in the tree by type. They register themselves; nothing else is expected to.
        private readonly Dictionary<VisualElement, Zone> _zones = new();

        private VisualElement _root;

        private ScrubGesture _gesture;
        private int _pointerId = PointerId.invalidPointerId;
        private IScrubTarget _scrub;
        private VisualElement _captured;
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
        }

        // A FIELD IS ALSO REACHED WITHOUT A PRESS, and that is the hole this closes. A screen that
        // opens ready to be typed into focuses its own field in code - the search palette does, since
        // the author pressed a button that MEANS "start typing" - and a focused field on a phone is
        // exactly what the input window exists to prevent: the system keyboard opens over the layout
        // and the field is edited in place, under it.
        //
        // The caller keeps the Focus() call for the false branch rather than this method having a
        // desktop half: on a desktop a field IS edited in place, and moving that decision in here
        // would make one line read as if the two platforms shared a behaviour.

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
            if (_gesture.Phase != ScrubPhase.Idle) return;
            if (evt.target is not VisualElement target) return;

            // The bar's own field is the one field on screen that IS edited in place.
            if (_window.OwnsElement(target)) return;

            if (TryResolveZone(target, out var zone))
            {
                Begin(evt, zone.Scrub, new[] { zone.Input }, 0);
                return;
            }

            var scrub = ScrubTargets.Resolve(target);
            var row = FieldInputRow.Collect(target, out var index);

            if (scrub == null && row.Count == 0) return;

            // A text field has nothing to drag, so the press is the whole gesture: consumed here, so
            // the field never takes focus and the system keyboard never opens behind the layout.
            if (scrub == null)
            {
                _window.Open(row, index);
                evt.StopImmediatePropagation();
                return;
            }

            Begin(evt, scrub, row, index);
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
                case ScrubPhase.Scrubbing:
                    Drag(evt);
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
            if (_captured == null && evt.target is VisualElement element)
            {
                _captured = element;
                _captured.CapturePointer(_pointerId);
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

            if (scrubbed)
            {
                _scrub?.Stop();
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
            if (_captured != null)
            {
                if (_captured.HasPointerCapture(_pointerId)) _captured.ReleasePointer(_pointerId);
                _scrub?.Stop();
                _captured = null;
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