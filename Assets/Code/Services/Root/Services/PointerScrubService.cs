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
    //
    // A STROKE MUST BE ABLE TO END BADLY, and getting that wrong is what made this service hijack
    // the whole screen. The stroke state (the gesture, the target, the pointer id) used to be
    // clearable by exactly one thing - a PointerUp or PointerCancel reaching the panel root with a
    // matching id - while OnPointerDown refused to re-arm for as long as the gesture was not Idle.
    // One lost up-event therefore latched the service PERMANENTLY: the target stayed whatever was
    // dragged last, and since a phone reuses the first finger's pointer id for every later touch,
    // every subsequent move anywhere on the screen went straight back into that target. With the
    // editor's time counter as the target, that is the level being scrubbed by any touch at all,
    // for the rest of the session - the service is app-wide, so even leaving the editor did not
    // clear it. Three rules keep the state honest now, and none of them is a retry:
    //
    //   - A POINTER CANNOT GO DOWN TWICE WITHOUT COMING UP. A PointerDown carrying the id of a
    //     stroke believed to be live is therefore proof that the previous stroke's end was lost, and
    //     it re-arms rather than being dropped. A DIFFERENT id is still ignored - that is a genuine
    //     second finger, and one stroke owns the gesture;
    //   - NOTHING IS EVER CAPTURED. A capture was what the stroke used to hold, and it bought
    //     nothing this service does not already have: every element it can reach is a DESCENDANT of
    //     the root it listens on, so the whole stroke trickles through here whether or not anyone
    //     holds the pointer - a capture taken by a ScrollView or by UI Toolkit's own field dragger
    //     included - and exclusivity is `StopPropagation`, which stops the event above every one of
    //     them. What it cost is a swallowed touch: a capture surviving a stroke retargets the NEXT
    //     PointerDown at the capturing element, so that press never reaches the button or the
    //     viewport it landed on, and the propagation path is fixed by the time this sees it -
    //     releasing the capture here cannot give the press back. The first tap after a stroke whose
    //     end was lost was therefore eaten, which reads exactly like a stray deselect;
    //   - THE DRAG IS ENDED BY Reset AND BY NOTHING ELSE, on all four paths out (up, cancel, a
    //     rejected axis, a zone unregistered under a live stroke), so no target is left believing a
    //     drag is still in progress.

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

            // SUPPRESSING THE COMPATIBILITY MOUSE EVENTS WOULD BUY NOTHING HERE, and it is written
            // down because the shape of this file invites it. `FieldMouseDragger` is mouse-driven in
            // name only on this Editor: reflected against 6000.6 it registers UpdateValueOnPointerDown
            // /Move/Up plus a KeyDown, i.e. POINTER events, so a finger already reaches every
            // FloatField and IntegerField label dragger directly and no compatibility event is
            // involved in any of it. `EventBase.PreventDefault` is also obsolete as of this version.
            // See TEXT_INPUT_HISTORY.md §9 for what the real overlap is and what it costs.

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

            // A FIELD THAT DRAGS ITSELF KEEPS ITS DRAG, and there is exactly one reason this service
            // ever offered to drag one: `FieldMouseDragger` was believed to be mouse-only, so a
            // finger was believed to reach none of them. It is pointer-driven on this Editor - see
            // TEXT_INPUT_HISTORY.md §9 - so every FloatField and IntegerField was being dragged twice
            // over, once by its own dragger and once from here.
            //
            // So the by-type scrub entry is gone entirely, and with it the walk that also swept in
            // every slider (§9.1). What is left here is the half UI Toolkit does NOT provide: the tap
            // that opens the input window. The gesture is armed with no target, which makes it a
            // watcher - a stroke that commits to an axis is the field's own drag and is dropped, a
            // stroke that never moves is a tap.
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