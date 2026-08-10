using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Paints one LevelTrack's waveform into its clip's "timeline-item-content" slot (see
    /// TimelineItemsDrawer.ItemElement.Content / AudioTimelineView.DrawWaveform, which is the only
    /// place SetData/Clear are called). One true bipolar band across the full height, centered on
    /// its own middle - AudioWaveformPeaks already folds every channel into a single Min/Max, so
    /// this always renders as one waveform using both sides of the rect (top for positive peaks,
    /// bottom for negative), same as a standard DAW's mono waveform. "Bipolar" means both edges of
    /// each bucket's real min AND max are drawn, not a folded/one-sided magnitude.
    /// StartFrac/EndFrac (fractions of this element's own width) mark the sub-range that actually
    /// has clip data to draw - see AudioTimelineView.DrawWaveform for how OffsetTime/clip length
    /// carve that range out of the full clip rectangle; outside it, nothing is drawn.
    /// </summary>
    public sealed class AudioWaveformElement : VisualElement
    {
        // Painter2D tessellates each Fill() into a mesh capped at 65535 vertices (UIToolkit's
        // TempMeshAllocator) - one column per screen pixel blows past that at high zoom (a
        // several-thousand-pixel-wide clip already gets close). Capping columns bounds vertex
        // count regardless of zoom; beyond this many columns, extra zoom just widens each column's
        // own drawn step rather than adding real resolution - AudioWaveformCache's buckets (~5ms
        // each) are already coarser than what this cap can show for anything but a tiny clip.
        private const int MaxColumnsPerChannel = 2048;

        private AudioWaveformPeaks _peaks;
        private float _startFrac;
        private float _endFrac;
        private float _startClipTime;
        private float _endClipTime;
        private Color _color;

        public AudioWaveformElement()
        {
            pickingMode = PickingMode.Ignore;
            style.position = new StyleEnum<Position>(Position.Absolute);
            style.left = 0f;
            style.top = 0f;
            style.right = 0f;
            style.bottom = 0f;
            generateVisualContent += OnGenerateVisualContent;
        }

        /// <summary> No resource assigned, or its clip/peaks aren't available - draws nothing. </summary>
        public void ClearWaveform()
        {
            if (_peaks == null) return;
            _peaks = null;
            MarkDirtyRepaint();
        }

        public void SetData(AudioWaveformPeaks peaks, float startFrac, float endFrac,
            float startClipTime, float endClipTime, Color color)
        {
            _peaks = peaks;
            _startFrac = startFrac;
            _endFrac = endFrac;
            _startClipTime = startClipTime;
            _endClipTime = endClipTime;
            _color = color;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            if (_peaks == null || _endFrac <= _startFrac) return;

            var width = contentRect.width;
            var height = contentRect.height;
            if (width <= 0f || height <= 0f) return;

            var xStart = _startFrac * width;
            var xEnd = _endFrac * width;

            var painter = ctx.painter2D;
            painter.fillColor = _color;

            // Both its real min and max are drawn (not a folded magnitude), centered on the rect's
            // own middle - walks the top edge (per-column max) left-to-right, then the bottom edge
            // (per-column min) back right-to-left, so the closed path traces the actual waveform
            // outline (the same technique any bipolar waveform renderer uses to get a single
            // fillable silhouette).
            var centerY = height * 0.5f;
            var columns = Mathf.Clamp(Mathf.RoundToInt(xEnd - xStart), 1, MaxColumnsPerChannel);
            var columnWidth = (xEnd - xStart) / columns; // >= 1px only when the cap above kicked in

            painter.BeginPath();
            painter.MoveTo(new Vector2(xStart, centerY));

            for (var i = 0; i < columns; i++)
            {
                SamplePeak(i, columns, out _, out var peakMax);
                var x0 = xStart + i * columnWidth;
                var x1 = xStart + (i + 1) * columnWidth;
                var y = centerY - peakMax * centerY;
                painter.LineTo(new Vector2(x0, y));
                painter.LineTo(new Vector2(x1, y));
            }
            for (var i = columns - 1; i >= 0; i--)
            {
                SamplePeak(i, columns, out var peakMin, out _);
                var x0 = xStart + i * columnWidth;
                var x1 = xStart + (i + 1) * columnWidth;
                var y = centerY - peakMin * centerY;
                painter.LineTo(new Vector2(x1, y));
                painter.LineTo(new Vector2(x0, y));
            }

            painter.ClosePath();
            painter.Fill();
        }

        // Aggregates every bucket the column's own [clipTime0, clipTime1) span actually covers,
        // rather than sampling the nearest one - avoids aliasing/flicker when zoomed out enough
        // that one column covers many buckets. At extreme zoom-in, several consecutive columns can
        // legitimately land on the SAME bucket (AudioWaveformCache buckets are ~5ms; a narrow
        // column can cover less than that) - that's real bucket-level resolution, not a bug, and
        // shows up as a repeated flat step rather than smooth interpolation between neighbors.
        private void SamplePeak(int column, int columns, out float peakMin, out float peakMax)
        {
            var clipTime0 = Mathf.Lerp(_startClipTime, _endClipTime, column / (float)columns);
            var clipTime1 = Mathf.Lerp(_startClipTime, _endClipTime, (column + 1) / (float)columns);

            // Ordered, not assumed ascending: a track with a negative LevelTrack.Speed walks the clip
            // backwards, so its columns map left-to-right onto DEcreasing clip time. Without this the
            // second Clamp would collapse every such column onto one bucket and drop the aggregation.
            var bucket0 = BucketAt(clipTime0);
            var bucket1 = BucketAt(clipTime1);

            var bucketStart = Mathf.Clamp(Mathf.Min(bucket0, bucket1), 0, _peaks.BucketCount - 1);
            var bucketEnd = Mathf.Clamp(Mathf.Max(bucket0, bucket1), bucketStart, _peaks.BucketCount - 1);

            peakMin = 0f;
            peakMax = 0f;
            for (var b = bucketStart; b <= bucketEnd; b++)
            {
                if (_peaks.Min[b] < peakMin) peakMin = _peaks.Min[b];
                if (_peaks.Max[b] > peakMax) peakMax = _peaks.Max[b];
            }
        }

        private int BucketAt(float clipTime) => (int)(clipTime * _peaks.Frequency / _peaks.SamplesPerBucket);
    }
}
