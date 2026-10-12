using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Agent;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using Newtonsoft.Json.Linq;

namespace BH.Services.GameEditor.Agent.Steps
{
    /// <summary> What a keyframe track means to the AI: its name, the list holding it on an object, and how
    /// a readable value becomes one whole keyframe. </summary>
    public static class AgentKeyTracks
    {
        private static readonly Dictionary<string, KeyTrack> ByName = new(StringComparer.OrdinalIgnoreCase)
        {
            ["position"] = KeyTrack.Position,
            ["rotation"] = KeyTrack.Rotation,
            ["scale"] = KeyTrack.Scale,
            ["size"] = KeyTrack.Size,
            ["anchorMin"] = KeyTrack.AnchorMin,
            ["anchorMax"] = KeyTrack.AnchorMax,
            ["pivot"] = KeyTrack.Pivot,
            ["color"] = KeyTrack.Color,
            ["uv"] = KeyTrack.UV,
            ["textFontSize"] = KeyTrack.FontSize,
            ["textAppearing"] = KeyTrack.Appearing,
            ["textFillment"] = KeyTrack.Fillment,
        };

        private static readonly Dictionary<Type, Type> KeyframeTypes = new();

        /// <summary> The names a client may use, for an error that lists them. </summary>
        public static IEnumerable<string> Names => ByName.Keys;

        /// <summary> The name a client uses for <paramref name="track"/>. </summary>
        public static string NameOf(KeyTrack track)
        {
            foreach (var pair in ByName)
                if (pair.Value == track)
                    return pair.Key;

            return track.ToString();
        }

        public static bool TryParse(string name, out KeyTrack track)
        {
            track = default;
            return name != null && ByName.TryGetValue(name, out track);
        }

        /// <summary> Why <paramref name="track"/> does not exist on this kind of object, or null. </summary>
        public static string WhyNotOn(KeyTrack track, RectObject obj)
        {
            switch (track)
            {
                case KeyTrack.UV:
                    return obj is ShapeObject ? null : "uv keys need a shape object.";
                case KeyTrack.Color:
                    return obj is ShapeObject || obj is TextObject ? null : "color keys need a shape or text object.";
                case KeyTrack.FontSize:
                case KeyTrack.Appearing:
                case KeyTrack.Fillment:
                    return obj is TextObject ? null : "text tracks need a text object.";
                default:
                    return null;
            }
        }

        /// <summary> The list the track's keyframes live in on <paramref name="obj"/>. </summary>
        public static IList GetList(KeyTrack track, RectObject obj) => track switch
        {
            KeyTrack.Position => obj.Positions,
            KeyTrack.Rotation => obj.Rotations,
            KeyTrack.Scale => obj.Scales,
            KeyTrack.Size => obj.Sizes,
            KeyTrack.AnchorMin => obj.AnchorsMin,
            KeyTrack.AnchorMax => obj.AnchorsMax,
            KeyTrack.Pivot => obj.Pivots,
            KeyTrack.UV => ((ShapeObject)obj).UVs,
            KeyTrack.Color => obj is ShapeObject shape ? shape.Colors : (IList)((TextObject)obj).Colors,
            KeyTrack.FontSize => ((TextObject)obj).FontSizes,
            KeyTrack.Fillment => ((TextObject)obj).Fillments,
            KeyTrack.Appearing => ((TextObject)obj).Appearings,
            _ => throw new ArgumentOutOfRangeException(nameof(track), track, null),
        };

        /// <summary> The keyframe on <paramref name="localFrame"/>, or null. </summary>
        public static IKeyframe Find(IList list, int localFrame)
        {
            foreach (var item in list)
                if (item is IKeyframe key && key.Frame == localFrame)
                    return key;

            return null;
        }

        /// <summary> The keyframe class a track holds on this object, read off the operation that
        /// edits it. </summary>
        public static Type KeyframeTypeOf(KeyTrack track, RectObject obj)
        {
            var valueOperation = KeyOperationTypes.GetValue(track, obj);
            lock (KeyframeTypes)
            {
                if (KeyframeTypes.TryGetValue(valueOperation, out var found)) return found;

                // KeyframeValueOperation<TObject, TKeyframe, TKeyState>
                found = valueOperation.BaseType.GetGenericArguments()[1];
                KeyframeTypes[valueOperation] = found;
                return found;
            }
        }

        /// <summary> Builds one whole keyframe at <paramref name="localFrame"/> from the readable
        /// payload. A key
        /// with one payload member takes that member's value directly; any other is written whole. </summary>
        /// <exception cref="AgentValueException"> The value is not what the track holds. </exception>
        public static IKeyframe Build(Type keyframeType, JToken value, int localFrame, EaseType ease)
            => (IKeyframe)BuildFrame(keyframeType, value, localFrame, ease);

        /// <summary> <see cref="Build"/> for any frame-keyed model: the ease is written only when the type has
        /// one (a marker or a checkpoint has none). </summary>
        /// <exception cref="AgentValueException"> The value is not what the track holds. </exception>
        public static IFrame BuildFrame(Type keyframeType, JToken value, int localFrame, EaseType ease)
        {
            var token = value;
            string wrapped = null;
            if (keyframeType == typeof(IColor4X4Key) && IsPlainColor(value))
            {
                token = new JObject { [AgentValueCodec.KindKey] = "Color4Key", ["value"] = value };
                wrapped = "value";
            }
            else if (keyframeType == typeof(IFontSizeKey) && IsPlainNumber(value))
            {
                token = new JObject { [AgentValueCodec.KindKey] = nameof(FontSizeKey), ["value"] = value };
                wrapped = "value";
            }
            else if (keyframeType == typeof(IFontSizeKey) && value is JObject band && band[AgentValueCodec.KindKey] == null
                     && (band["minValue"] != null || band["maxValue"] != null))
            {
                token = (JObject)band.DeepClone();
                token[AgentValueCodec.KindKey] = nameof(AutoFontSizeKey);
            }
            else if (!keyframeType.IsInterface && !keyframeType.IsAbstract)
            {
                var payload = AgentValueCodec.MembersOf(keyframeType)
                    .Where(m => m.Name != nameof(IKeyframe.Ease)).ToList();
                var alreadyWhole = value is JObject obj && obj[AgentValueCodec.KindKey] == null
                                                        && payload.Any(m => obj.Properties().Any(p =>
                                                            string.Equals(p.Name, AgentValueCodec.MemberName(m),
                                                                StringComparison.OrdinalIgnoreCase)));

                if (payload.Count == 1 && !alreadyWhole)
                {
                    wrapped = AgentValueCodec.MemberName(payload[0]);
                    token = new JObject { [wrapped] = value };
                }
            }

            IFrame key;
            try
            {
                key = (IFrame)AgentValueCodec.Decode(keyframeType, token);
            }
            catch (AgentValueException exception) when (wrapped != null && IsUnder(exception.Path, Root + "." + wrapped))
            {
                // The member this method wrapped the value in is not one the caller wrote: name the path as given.
                var given = Root + exception.Path.Substring(Root.Length + 1 + wrapped.Length);
                throw new AgentValueException(given, exception.Message.Substring(exception.Path.Length + 2));
            }

            key.Frame = localFrame;
            if (key is IKeyframe withEase) withEase.Ease = ease;
            return key;
        }

        private const string Root = "value";

        private static bool IsUnder(string path, string prefix)
            => path != null && path.StartsWith(prefix, StringComparison.Ordinal)
                            && (path.Length == prefix.Length || path[prefix.Length] is '.' or '[');

        // A number, or a float value with its kind: the one-size shorthand for a font size key.
        private static bool IsPlainNumber(JToken value)
            => value.Type is JTokenType.Integer or JTokenType.Float
               || (value is JObject obj && obj[AgentValueCodec.KindKey]?.Type == JTokenType.String
                                        && obj[AgentValueCodec.KindKey].Value<string>() != nameof(FontSizeKey)
                                        && obj[AgentValueCodec.KindKey].Value<string>() != nameof(AutoFontSizeKey));

        // A hex string or a theme reference on its own: the one-colour shorthand for a shape colour key.
        private static bool IsPlainColor(JToken value)
            => value.Type == JTokenType.String
               || (value is JObject obj && obj[AgentValueCodec.KindKey] == null
                                        && obj[AgentValueCodec.ThemeKey] != null);
    }
}