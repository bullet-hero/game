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
    // Numbers are LOCAL to the parent span (FrameSpan.ToLocalFrame/ToGlobalFrame, never a bare subtraction).
    // Typing into an anchored field applies and unticks it; ticking remembers the old edge, per owner,
    // across rebinds of that owner. Docs/Editor/EDITOR_VIEWS.md "Frame span block".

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

        // Centred on the three field rows (the Prefab override dot is reparented in). The template nests
        // elements, never flex ratios across siblings: flex-grow 1:2 on a flex-basis 0 block collapsed to
        // zero width and the fields vanished while the labels stayed.
        public VisualElement OverrideSlot { get; }

        private readonly Subject<FrameSpan> _valueChanged = new();
        public IObservable<FrameSpan> ValueChanged => _valueChanged;

        public bool IsBind { get; private set; }

        // A delegate: the framerate lives on the level, which this view outlives. Null prints bare frame
        // numbers, which is what a test without a level gets.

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

            // Hand-built fallbacks, named and added like the template's, keep the view constructible without
            // a VisualTreeAsset (testable); `Q` must find them either way.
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

        // Disabled, not hidden, per bind. End goes with Duration: one number seen from either side.
        // No inspector passes false now (a placement's length is an override), but other binders may.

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

        // Mixed is decided per field, since the three are derived: typing Start keeps each target's own
        // length, typing End does not.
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
            // "p=" and not a spelled-out label: the readout shares a row with the title, and a docked
            // panel is narrow enough for the two to draw over each other.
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

        // An anchored edge shows the PARENT's edge (ResolveAnchors), resolved on read and never written
        // back: nothing re-snaps the stored edge when the parent changes. Unanchored edges keep the
        // authored number, since an overhang is legal data.
        private FrameSpan Shown() => FrameSpanFitMath.ResolveAnchors(_value, _parent);

        // Every edit goes through one of these four, not the field callbacks: a ChangeEvent fires only for
        // an attached control, which would make the write path untestable.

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

        // Duration moves the free edge, preferring the end; with both pinned the typed value wins and the
        // end unpins.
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

        // Ticking captures the old edge, only on the off -> on transition: re-ticking would read the
        // parent's own edge back and overwrite the only copy. Unticking restores it, or keeps the edge.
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

        // Anchors on the MOVE, not the state: forcing it on the state makes the Start toggle impossible
        // to untick (root CLAUDE.md, "Frames, spans and the timeline").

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