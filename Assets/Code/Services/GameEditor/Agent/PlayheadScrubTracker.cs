using System;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Timelines.Drawers;
using UniRx;
using Unit = UniRx.Unit;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> Whether the author is dragging a playhead, in any of the five timelines. A counter,
    /// since two timelines can be scrubbed by two fingers at once. </summary>
    public sealed class PlayheadScrubTracker : IDisposable
    {
        private readonly Subject<Unit> _frameScrubbed = new();

        private int _depth;

        /// <summary> True between a scrub's first event and its end. </summary>
        public bool IsScrubbing => _depth > 0;

        /// <summary> Fires on every playhead move the author made (handle drag or ruler scrub). </summary>
        public IObservable<Unit> FrameScrubbed => _frameScrubbed;

        /// <summary> A scrub gesture started. Pairs with <see cref="End"/>; nesting counts. </summary>
        public void Begin() => _depth++;

        /// <summary> A scrub gesture ended; one without a matching <see cref="Begin"/> is ignored. </summary>
        public void End()
        {
            if (_depth > 0) _depth--;
        }

        /// <summary> Reports one author-made playhead move. </summary>
        public void NotifyFrameScrubbed() => _frameScrubbed.OnNext(Unit.Default);

        /// <summary> Feeds one timeline's playhead into this tracker: the handle drag, the ruler scrub
        /// and every frame the author moved. Dispose with the view. </summary>
        public IDisposable Bind(BaseTimelineView view, TimeArrowDrawer arrow)
        {
            var binding = new Binding(this);
            arrow.DraggingChanged = binding.OnDragging;

            var subscriptions = new CompositeDisposable(binding)
            {
                arrow.CurrentFrameChanged.Subscribe(_ => NotifyFrameScrubbed()),
                view.HorizontalAreaScrubbed.Subscribe(_ => binding.BeginRuler()),
                view.HorizontalAreaScrubEnded.Subscribe(_ => binding.EndRuler()),
            };
            return subscriptions;
        }

        public void Dispose() => _frameScrubbed.Dispose();

        // The drag half stays outside this binding's own state: TimeArrowDrawer.Dispose reports its end
        // even after the binding is gone, so the counter cannot leak a Begin.
        private sealed class Binding : IDisposable
        {
            private readonly PlayheadScrubTracker _tracker;
            private bool _rulerActive;

            public Binding(PlayheadScrubTracker tracker) => _tracker = tracker;

            public void OnDragging(bool dragging)
            {
                if (dragging) _tracker.Begin();
                else _tracker.End();
            }

            public void BeginRuler()
            {
                if (_rulerActive) return;
                _rulerActive = true;
                _tracker.Begin();
            }

            public void EndRuler()
            {
                if (!_rulerActive) return;
                _rulerActive = false;
                _tracker.End();
            }

            public void Dispose() => EndRuler();
        }
    }
}
