using System.Collections.Generic;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // Splitting a keyframe selection by domain and track is the whole of the Keyframe tab's
    // routing, and it is the one part testable without a live UI Toolkit panel - hence a static
    // here rather than a private method on InspectorKeyView, the same reason SelectionBuckets and
    // PanelLayoutMath live outside the things that use them.
    //
    // Three dictionaries rather than one, because KeyId.Id means a different thing in each domain
    // (an ObjectId, an AudioId, or nothing at all) and the three cannot share a bucket without
    // someone downstream having to re-ask which it was.

    public static class KeySelectionGrouping
    {
        public static void Split(IReadOnlyCollection<KeyId> keys,
            Dictionary<KeyTrack, List<KeyId>> objectByTrack,
            Dictionary<KeyTrack, List<KeyId>> audioByTrack,
            Dictionary<KeyTrack, List<int>> eventByTrack)
        {
            foreach (var bucket in objectByTrack.Values) bucket.Clear();
            foreach (var bucket in audioByTrack.Values) bucket.Clear();
            foreach (var bucket in eventByTrack.Values) bucket.Clear();

            if (keys == null) return;

            foreach (var key in keys)
            {
                var track = (KeyTrack)key.Track;

                if (key.IsEventKey)
                {
                    Bucket(eventByTrack, track).Add(key.Frame);
                    continue;
                }
                Bucket(key.IsAudioKey ? audioByTrack : objectByTrack, track).Add(key);
            }
        }

        private static List<TValue> Bucket<TValue>(Dictionary<KeyTrack, List<TValue>> map, KeyTrack track)
        {
            if (map.TryGetValue(track, out var bucket)) return bucket;

            bucket = new List<TValue>();
            map[track] = bucket;
            return bucket;
        }

        /// <summary> How many distinct tracks the selection spans, across all three domains. </summary>
        public static int CountNonEmpty<TValue>(Dictionary<KeyTrack, List<TValue>> map)
        {
            var count = 0;
            foreach (var bucket in map.Values)
                if (bucket.Count > 0) count++;
            return count;
        }
    }
}
