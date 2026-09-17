using System;
using BH.Core.Utils;
using BH.GameEditor.Composites.Fields;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views.Values
{
    // One editor for the whole lifetime of anything that has one - an object or an audio track -
    // replacing the two independent IntegerFields that used to sit in InspectorRectView and
    // InspectorAudioView. Those were the visible half of the old two-field lifetime: they disagreed
    // with playback about whether the end was inclusive, and the audio one clamped nothing at all.
    //
    // Numbers shown here are LOCAL to the parent span (an object's parent object, or the scope's own
    // timeline for a root), which is what makes the anchors readable: an object pinned to its
    // parent's start reads FrameRules.MinFrame whatever frame the parent sits on. The stored span
    // stays absolute.
    //
    // A LOCAL FRAME IS A FRAME, NOT AN OFFSET, so the conversion is FrameSpan.ToLocalFrame /
    // ToGlobalFrame and never a bare subtraction (root CLAUDE.md, "Frames, spans and the timeline").
    // Subtracting outright is off by MinFrame, and for a ROOT object - whose parent span is the
    // scope's own timeline, starting on frame 1 - local and global are the same number, so the whole
    // error was visible in the plainest case there is: an object authored at 100 read 99.
    //
    // An anchor never makes a field read-only. Typing into an anchored field is an explicit
    // statement about where that edge goes, so the value applies immediately and the anchor unticks
    // itself - "pinned" is a choice the author can override by simply editing, not a lock to undo
    // first. Ticking an anchor therefore remembers where the edge WAS, and that is what unticking
    // restores.
    //
    // That memory survives a rebind of the SAME owner, and only that. It has to: ticking an anchor
    // executes an operation, the inspector rebinds off LevelEditor.AnyApplied, and a memory cleared
    // by every Bind would already be gone by the time the author unticks - which is the whole
    // double-click-the-toggle gesture. The model has nowhere to keep it (two ints and the anchor
    // bits, see FrameSpan's own header), so the view does, keyed by owner: binding a different
    // object drops it, because it was never that object's value.

    /// <summary> Reusable editor for one FrameSpan, shown relative to its parent span. </summary>
    public class FrameSpanView : VisualElement
    {
        private readonly IntegerField _start;
        private readonly IntegerField _end;
        private readonly IntegerField _duration;
        private readonly Toggle _startAnchor;
        private readonly Toggle _endAnchor;
        private readonly Label _startGlobal;
        private readonly Label _endGlobal;
        private readonly Label _parentInfo;

        // Centred on the three field rows, so a caller's own per-field decoration sits against the
        // block as a whole rather than against whichever row happens to be last. InspectorRectView
        // reparents its Prefab override dot in here.
        //
        // Everything in the template is positioned by NESTING, never by flex ratios across siblings:
        // the Start toggle lives inside the Start line, and the End toggle beside a block holding
        // End+Duration, so "centred on its own group" places each one without any element having to
        // know how tall a row is. An earlier version divided one column by flex-grow 1:2 instead and
        // collapsed outright - flex-basis: 0 on the fields left the whole block zero-width, and the
        // fields vanished while the labels stayed. Widths are plain percentages for the same reason.
        public VisualElement OverrideSlot { get; }

        private readonly Subject<FrameSpan> _valueChanged = new();
        public IObservable<FrameSpan> ValueChanged => _valueChanged;

        public bool IsBind { get; private set; }

        // A delegate rather than an int: the framerate lives on the level, the view outlives any one
        // level, and nothing rebinds a span when Level Settings changes the framerate under it.
        // Left null the view still works - it just prints bare frame numbers, which is what every
        // test that builds one without a level gets.

        /// <summary> Where the framerate for the time readouts comes from. Null (or an invalid
        /// framerate) drops the time half and leaves the plain frame number. </summary>
        public Func<int> FramerateSource { get; set; }

        private FrameSpan _value;
        private FrameSpan _parent;

        // What each anchor threw away when it was ticked - see the header for why this outlives a
        // rebind and what drops it.
        private int _pendingLocalStart;
        private bool _hasPendingStart;
        private int _pendingLocalEnd;
        private bool _hasPendingEnd;
        private int _ownerKey;

        /// <param name="showAnchors"> False for a span whose owner has no parent to follow - the
        /// level's beat segments. An anchor means "this edge tracks the parent's", so on those it is
        /// not merely useless: ticking one writes a flag the model strips again on the way in, and
        /// the toggle would spring back on the next refresh. </param>
        public FrameSpanView(VisualTreeAsset template, float dirtyFieldDelay, bool showAnchors = true)
        {
            template?.CloneTree(this);

            // Every field falls back to a hand-built one so the view is constructible without a
            // VisualTreeAsset, which is what makes it testable outside a live UI Toolkit panel
            // (same trick as Vector2Fields). A fallback is named and added to the hierarchy like the
            // template's own, so `Q` finds it either way - without that the view would build without
            // throwing and then answer null to everything that looks for its fields.
            _start = Resolve<IntegerField>("span-start", () => new IntegerField("Start"));
            _end = Resolve<IntegerField>("span-end", () => new IntegerField("End"));
            _duration = Resolve<IntegerField>("span-duration", () => new IntegerField("Duration"));
            _startAnchor = Resolve<Toggle>("span-start-anchor", () => new Toggle());
            _endAnchor = Resolve<Toggle>("span-end-anchor", () => new Toggle());
            _startGlobal = Resolve<Label>("span-start-global", () => new Label());
            _endGlobal = Resolve<Label>("span-end-global", () => new Label());
            _parentInfo = Resolve<Label>("span-parent-info", () => new Label());
            OverrideSlot = Resolve<VisualElement>("span-override-slot", () => new VisualElement());

            _start.isDelayed = true;
            _end.isDelayed = true;
            _duration.isDelayed = true;

            _start.RegisterValueChangedCallback(evt => WriteStart(evt.newValue));
            _end.RegisterValueChangedCallback(evt => WriteEnd(evt.newValue));
            _duration.RegisterValueChangedCallback(evt => WriteDuration(evt.newValue));
            _startAnchor.RegisterValueChangedCallback(evt => WriteAnchor(FrameAnchor.Start, evt.newValue));
            _endAnchor.RegisterValueChangedCallback(evt => WriteAnchor(FrameAnchor.End, evt.newValue));

            if (showAnchors) return;
            _startAnchor.style.display = DisplayStyle.None;
            _endAnchor.style.display = DisplayStyle.None;
        }

        // DISABLED, NOT HIDDEN, and per-bind rather than per-instance (unlike showAnchors above).
        // End goes with Duration because the two are one number seen from either side - End is
        // Start + Duration, and leaving one editable would be the same edit under another name.
        //
        // Nothing in the inspector passes false any more: a prefab placement's length used to be
        // the one length nobody could type, and it is an override now (ModificationFields
        // .PlacementDuration). The pair stays because the block is bound by things other than the
        // object inspector and a length that cannot be typed is still a state worth having.

        /// <summary> Whether the length half of this span (Duration, and End with it) is the
        /// author's to type. Start stays editable either way. </summary>
        public void SetLengthEditable(bool editable)
        {
            _end.SetEnabled(editable);
            _duration.SetEnabled(editable);
        }

        /// <param name="ownerKey"> Identifies whose span this is (an ObjectId/AudioId value). Rebinding
        /// the same owner keeps what an anchor captured; a different one drops it. </param>
        public void Bind(FrameSpan value, FrameSpan parentSpan, int ownerKey = 0)
        {
            if (ownerKey != _ownerKey)
            {
                _ownerKey = ownerKey;
                _hasPendingStart = false;
                _hasPendingEnd = false;
            }

            _value = value;
            _parent = parentSpan;
            IsBind = true;
            Refresh();
        }

        public void Unbind()
        {
            IsBind = false;
            SetMixed(ValueMixedMask.None, false, false);
        }

        // The three number fields are DERIVED from each other, so which of them may show a dash is
        // decided per field rather than for the row as a whole: a multi-selection can share a Start
        // and differ in Duration, and it reads honestly only if Start shows its number. Editing one
        // of them stays absolute for whichever field the author typed - the other two are then
        // recomputed per target from that target's own numbers, so typing Start = 40 keeps every
        // object's own length while typing End = 40 does not.
        /// <param name="mask">X = Start, Y = End, Z = Duration.</param>
        public void SetMixed(ValueMixedMask mask, bool startAnchor, bool endAnchor)
        {
            MixedValueUI.Set(_start, mask.HasFlag(ValueMixedMask.X));
            MixedValueUI.Set(_end, mask.HasFlag(ValueMixedMask.Y));
            MixedValueUI.Set(_duration, mask.HasFlag(ValueMixedMask.Z));
            MixedValueUI.Set(_startAnchor, startAnchor);
            MixedValueUI.Set(_endAnchor, endAnchor);

            // A global frame is a single object's absolute position - there is no honest shared
            // reading of it across a disagreeing selection, so the labels blank rather than show
            // the representative's.
            if (mask.HasFlag(ValueMixedMask.X)) _startGlobal.text = MixedValueUI.Dash;
            if (mask.HasFlag(ValueMixedMask.Y)) _endGlobal.text = MixedValueUI.Dash;
        }

        // The fields read local, the labels beside them read global: the same edge in the two
        // coordinate systems, side by side, so an author reading "Start 0" can see which frame of
        // the level that actually is without doing the addition in their head.
        public void Refresh()
        {
            var shown = Shown();

            _start.SetValueWithoutNotify(_parent.ToLocalFrame(shown.StartFrame));
            _end.SetValueWithoutNotify(_parent.ToLocalFrame(shown.EndFrame));
            _duration.SetValueWithoutNotify(shown.FrameDuration);
            _startAnchor.SetValueWithoutNotify(_value.IsAnchoredStart);
            _endAnchor.SetValueWithoutNotify(_value.IsAnchoredEnd);

            // Only the two edges get a global counterpart. A duration is a length, not a position -
            // it reads the same in either coordinate system, so its row holds a bare spacer where the
            // other two hold a label, and all three fields stay the same width.
            _startGlobal.text = FormatFrame(shown.StartFrame);
            _endGlobal.text = FormatFrame(shown.EndFrame);
            // "p=" rather than "parent.duration = ": the readout shares one row with the block
            // title, and a panel narrow enough to be docked beside the viewport is the normal
            // case rather than the squeezed one - spelled out, the two labels met in the middle
            // and drew over each other.
            _parentInfo.text = $"p={FormatFrame(_parent.FrameDuration)}";
        }

        // Duration goes through the same formatter as the two edges: a length spelled as a time is
        // exactly what ToTimeText computes for frame N anyway (N frames from zero).
        private string FormatFrame(int frame) => FrameTimeText.Format(frame, FramerateSource?.Invoke() ?? 0);

        private TElement Resolve<TElement>(string name, System.Func<TElement> fallback)
            where TElement : VisualElement
        {
            var existing = this.Q<TElement>(name);
            if (existing != null) return existing;

            var built = fallback();
            built.name = name;
            Add(built);
            return built;
        }

        private int LocalStart() => _parent.ToLocalFrame(_value.StartFrame);
        private int LocalEnd() => _parent.ToLocalFrame(_value.EndFrame);

        // AN ANCHORED EDGE IS NOT AN AUTHORED NUMBER, so it is read off the PARENT rather than out of
        // the model. Ticking an anchor snaps the stored edge onto the parent's, and nothing re-snaps
        // it when the parent is edited afterwards - so shrinking a parent from 600 to 120 left a child
        // anchored to its end still reading 600 while `FrameSpanFitMath.Fit` had it playing at 120,
        // and unticking the anchor was the only thing that made the number agree with the object.
        //
        // RESOLVED ON READ RATHER THAN WRITTEN BACK, which is the same rule the runtime follows (root
        // CLAUDE.md, "Frames, spans and the timeline"): the authored span stays exactly as the author
        // left it, so unticking still restores what the anchor captured, and a parent edit does not
        // quietly rewrite a subtree's data.
        //
        // ONLY the anchored edges are substituted. An unanchored child hanging outside its parent is
        // legal authored data that simply never plays, and the brief line above already says so -
        // showing the clipped number there would hide what the author typed.
        private FrameSpan Shown() => FrameSpanFitMath.ResolveAnchors(_value, _parent);

        // Every edit goes through one of these four rather than through the field callbacks, so the
        // whole write path stays reachable without a live UI Toolkit panel - UI Toolkit dispatches a
        // ChangeEvent only for an attached control, which is what makes a view untestable otherwise
        // (the same reason GeneratorFormBuilder routes its writes through GeneratorForm.Write).

        // Editing an edge clears that edge's own anchor and nothing else. The other edge keeps
        // whatever it had, so pinning an end and then typing a start reads exactly as it looks.

        public void WriteStart(int localStart)
        {
            if (!IsBind) return;

            var anchors = _value.Anchors & ~FrameAnchor.Start;
            Emit(FrameSpan.FromBounds(_parent.ToGlobalFrame(localStart), _value.EndFrame, anchors));
        }

        public void WriteEnd(int localEnd)
        {
            if (!IsBind) return;

            var anchors = _value.Anchors & ~FrameAnchor.End;
            Emit(FrameSpan.FromBounds(_value.StartFrame, _parent.ToGlobalFrame(localEnd), anchors));
        }

        // Duration is the one field with no anchor of its own, so it moves whichever edge is free,
        // preferring the end because "make this two seconds long" reads as "extend it". With both
        // edges pinned there is no free one, and the same rule as the other two fields applies: the
        // typed value wins and the end unpins itself, rather than the edit being swallowed.
        public void WriteDuration(int frameDuration)
        {
            if (!IsBind) return;

            var duration = frameDuration < FrameRules.MinFrameDuration
                ? FrameRules.MinFrameDuration
                : frameDuration;

            if (_value.IsAnchoredEnd && !_value.IsAnchoredStart)
            {
                Emit(FrameSpan.FromBounds(_value.EndFrame - duration, _value.EndFrame, _value.Anchors));
                return;
            }

            var anchors = _value.Anchors & ~FrameAnchor.End;
            Emit(new FrameSpan(_value.StartFrame, duration, anchors));
        }

        // Ticking an anchor snaps the edge onto the parent's, capturing where it was so unticking can
        // put it back; unticking restores that, or - with nothing captured this binding - a default
        // that leaves the edge exactly where the anchor had put it.
        //
        // The capture is guarded on the off -> on transition specifically. Re-ticking an anchor that
        // is already on would read the parent's own edge back (that is where an anchored edge always
        // sits) and overwrite the only copy of what there was to restore.
        public void WriteAnchor(FrameAnchor anchor, bool enabled)
        {
            if (!IsBind) return;

            var anchors = enabled ? _value.Anchors | anchor : _value.Anchors & ~anchor;

            if (anchor == FrameAnchor.Start)
            {
                if (enabled && !_value.IsAnchoredStart)
                {
                    _pendingLocalStart = LocalStart();
                    _hasPendingStart = true;
                }

                var localStart = enabled
                    ? FrameRules.MinFrame
                    : _hasPendingStart
                        ? _pendingLocalStart
                        : FrameRules.MinFrame;
                Emit(FrameSpan.FromBounds(_parent.ToGlobalFrame(localStart), _value.EndFrame, anchors));
                return;
            }

            if (enabled && !_value.IsAnchoredEnd)
            {
                _pendingLocalEnd = LocalEnd();
                _hasPendingEnd = true;
            }

            var parentLocalEnd = _parent.ToLocalFrame(_parent.EndFrame);
            var localEnd = enabled
                ? parentLocalEnd
                : _hasPendingEnd
                    ? _pendingLocalEnd
                    : parentLocalEnd;
            Emit(FrameSpan.FromBounds(_value.StartFrame, _parent.ToGlobalFrame(localEnd), anchors));
        }

        // Putting a start exactly onto the parent's own start anchors it, so two objects that look
        // identical on the timeline behave identically when the parent moves. It fires on the MOVE,
        // not on the state: an edge that is already there and gets its anchor explicitly unticked
        // stays unticked, and every later edit to the other fields leaves it that way. Forcing on the
        // state instead makes the Start toggle impossible to untick at all - it would re-tick itself
        // inside the very emit that cleared it.

        /// <summary> Commits a span as this view's new value and publishes it. </summary>
        private void Emit(FrameSpan span)
        {
            var movedOntoParentStart = _value.StartFrame != _parent.StartFrame &&
                                       span.StartFrame == _parent.StartFrame;
            if (movedOntoParentStart)
                span = span.WithAnchors(span.Anchors | FrameAnchor.Start);

            _value = span;
            Refresh();
            _valueChanged.OnNext(span);
        }
    }
}