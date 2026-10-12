using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Utils;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Agent.Steps;
using BH.Services.GameEditor.Models;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> An object as readable JSON, and a keyframe as the AI sees it. Frames are global; values are
    /// the codec's. </summary>
    public static class AgentObjectJson
    {
        // What Describe writes itself; the codec supplies every other member, so a new one appears unasked.
        private static readonly HashSet<string> Handled = new()
        {
            nameof(RectObject.ObjectId), nameof(RectObject.ParentObjectId), nameof(RectObject.Name),
            nameof(RectObject.Active), nameof(RectObject.Span), nameof(RectObject.Layer),
        };

        /// <summary> One object in full, its keyframes summarised per track. </summary>
        public static JObject Describe(Level level, IObjectScope scope, RectObject obj, int kids,
            Dictionary<ObjectId, FrameSpan> cache)
        {
            var span = obj.Span;
            var result = new JObject
            {
                ["id"] = obj.ObjectId.value,
                ["type"] = AgentObjectLines.TypeOf(obj),
                ["name"] = obj.Name,
                ["active"] = obj.Active,
                ["parent"] = obj.ParentObjectId.IsNotNull() ? obj.ParentObjectId.value : JValue.CreateNull(),
                ["layer"] = obj.Layer,
                ["effectiveLayer"] = LayerMath.GetGlobalLayer(obj, scope),
                ["span"] = SpanJson(span),
                ["kids"] = kids,
            };

            if (FrameSpanFitMath.TryResolve(scope, obj.ObjectId, cache, out var played))
            {
                result["plays"] = true;
                if (!played.Equals(span)) result["playsAs"] = SpanJson(played);
            }
            else
            {
                result["plays"] = false;
            }

            if (obj is ShapeObject shape)
            {
                result["shapeName"] = AgentObjectLines.ShapeName(level, shape.ShapeId);
                result["colliderName"] = shape.ColliderId.IsEnabled()
                    ? AgentObjectLines.ShapeName(level, shape.ColliderId)
                    : "none";
            }

            foreach (var member in AgentValueCodec.MembersOf(obj.GetType()))
            {
                if (Handled.Contains(member.Name) || IsKeyframeList(member.PropertyType)) continue;
                if (typeof(IDictionary).IsAssignableFrom(member.PropertyType)) continue;

                var name = AgentValueCodec.MemberName(member);
                try
                {
                    result[name] = AgentValueCodec.Encode(member.GetValue(obj));
                }
                catch (AgentValueException)
                {
                    result[name] = "(no readable form)";
                }
            }

            result["tracks"] = TracksJson(obj);
            return result;
        }

        /// <summary> Count and first/last GLOBAL frame of every track the object can have. </summary>
        public static JObject TracksJson(RectObject obj)
        {
            var tracks = new JObject();
            foreach (var name in AgentKeyTracks.Names)
            {
                AgentKeyTracks.TryParse(name, out var track);
                if (AgentKeyTracks.WhyNotOn(track, obj) != null) continue;

                var list = AgentKeyTracks.GetList(track, obj);
                var entry = new JObject { ["count"] = list.Count };
                if (list.Count > 0)
                {
                    var first = int.MaxValue;
                    var last = int.MinValue;
                    foreach (IKeyframe key in list)
                    {
                        first = Math.Min(first, key.Frame);
                        last = Math.Max(last, key.Frame);
                    }

                    entry["first"] = obj.Span.ToGlobalFrame(first);
                    entry["last"] = obj.Span.ToGlobalFrame(last);
                }

                tracks[name] = entry;
            }

            return tracks;
        }

        /// <summary> One level track's keys inside <c>[from, to]</c> (global frames, as stored), windowed
        /// by the paging; <paramref name="total"/> counts them before the window. </summary>
        public static List<AgentKey> LevelKeys(Level level, KeyTrack track, int? from, int? to,
            AgentPagedRequest paging, out int total)
        {
            var model = AgentLevelTracks.Get(level, track);
            var matching = new List<IFrame>();
            for (var i = 0; i < model.Count; i++)
            {
                var key = model.At(i);
                if (from.HasValue && key.Frame < from.Value) continue;
                if (to.HasValue && key.Frame > to.Value) continue;
                matching.Add(key);
            }

            matching.Sort((a, b) => a.Frame.CompareTo(b.Frame));
            total = matching.Count;

            AgentPaging.Window(paging, matching.Count, out var start, out var end);
            var keys = new List<AgentKey>(end - start);
            for (var i = start; i < end; i++)
            {
                var key = matching[i];
                keys.Add(new AgentKey
                {
                    Frame = key.Frame,
                    Ease = (key as IKeyframe)?.Ease.ToString(),
                    Value = ValueOf(key),
                });
            }

            return keys;
        }

        /// <summary> The keys of one track inside <c>[from, to]</c> (global frames), in frame order, windowed
        /// by the paging; <paramref name="total"/> counts them before the window. </summary>
        public static List<AgentKey> Keys(RectObject obj, KeyTrack track, int? from, int? to,
            AgentPagedRequest paging, out int total)
        {
            var span = obj.Span;
            var matching = new List<IKeyframe>();
            foreach (IKeyframe key in AgentKeyTracks.GetList(track, obj))
            {
                var global = span.ToGlobalFrame(key.Frame);
                if (from.HasValue && global < from.Value) continue;
                if (to.HasValue && global > to.Value) continue;
                matching.Add(key);
            }

            matching.Sort((a, b) => a.Frame.CompareTo(b.Frame));
            total = matching.Count;

            AgentPaging.Window(paging, matching.Count, out var start, out var end);
            var keys = new List<AgentKey>(end - start);
            for (var i = start; i < end; i++)
            {
                var key = matching[i];
                keys.Add(new AgentKey
                {
                    Frame = span.ToGlobalFrame(key.Frame),
                    Ease = key.Ease.ToString(),
                    Value = ValueOf(key),
                });
            }

            return keys;
        }

        // The mirror of AgentKeyTracks.Build: a key with one payload member shows that member alone.

        /// <summary> A key's value in the form <c>key</c> and <c>levelkey</c> take. </summary>
        public static JToken ValueOf(IFrame key)
        {
            var whole = (JObject)AgentValueCodec.Encode(key);
            whole.Remove(AgentValueCodec.MemberName(typeof(IKeyframe).GetProperty(nameof(IKeyframe.Ease))));

            var payload = AgentValueCodec.MembersOf(key.GetType()).Where(m => m.Name != nameof(IKeyframe.Ease))
                .ToList();
            return payload.Count == 1 ? whole[AgentValueCodec.MemberName(payload[0])] : whole;
        }

        /// <summary> A default key of <paramref name="keyframeType"/> in that form, or null when the type
        /// cannot be built without arguments. </summary>
        public static JToken FormOf(Type keyframeType)
        {
            if (keyframeType.IsInterface || keyframeType.IsAbstract) return null;

            try
            {
                return Activator.CreateInstance(keyframeType) is IFrame key ? ValueOf(key) : null;
            }
            catch (Exception e) when (e is MissingMethodException || e is AgentValueException)
            {
                return null;
            }
        }

        private static JObject SpanJson(FrameSpan span) => new()
        {
            ["start"] = span.StartFrame,
            ["duration"] = span.FrameDuration,
            ["anchoredStart"] = span.IsAnchoredStart,
            ["anchoredEnd"] = span.IsAnchoredEnd,
        };

        private static bool IsKeyframeList(Type type)
            => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)
                                  && typeof(IKeyframe).IsAssignableFrom(type.GetGenericArguments()[0]);
    }
}