using System;
using System.Collections;
using BH.SDK.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.GameEditor.Raw
{
    // Four shapes get a control (bool, number, string, enum); EVERYTHING else round-trips through the SDK's
    // own JsonSerializer, so a polymorphic variant is the type number at the head of [typeEnum, payload].
    // Nothing clamps or rule-checks: a parse failure is the only refusal.

    /// <summary> Which control a Raw leaf is edited with. </summary>
    public enum RawEditorKind : byte
    {
        Json = 0,
        Bool = 1,
        Integer = 2,
        Float = 3,
        Text = 4,
        Enum = 5,
    }

    /// <summary> Converts one Raw slot's value to and from the text its row edits. </summary>
    public static class RawValueCodec
    {
        public static RawEditorKind ResolveEditor(Type declaredType)
        {
            if (declaredType == null) return RawEditorKind.Json;
            var type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;

            if (type == typeof(bool)) return RawEditorKind.Bool;
            if (type == typeof(string)) return RawEditorKind.Text;

            // A [Flags] enum has no single name to show, so it stays a raw number - the same call
            // the SDK's own validation makes by splitting RuleEnumValid from RuleEnumFlagsValid.
            if (type.IsEnum)
            {
                return type.IsDefined(typeof(FlagsAttribute), false)
                    ? RawEditorKind.Json
                    : RawEditorKind.Enum;
            }

            if (type == typeof(byte) || type == typeof(sbyte)
                                     || type == typeof(short) || type == typeof(ushort)
                                     || type == typeof(int) || type == typeof(uint)
                                     || type == typeof(long) || type == typeof(ulong))
                return RawEditorKind.Integer;

            if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
                return RawEditorKind.Float;

            return RawEditorKind.Json;
        }

        public static string ToText(object value, Type declaredType, JsonSerializer serializer)
        {
            switch (ResolveEditor(declaredType))
            {
                case RawEditorKind.Text:
                    return value as string ?? string.Empty;
                case RawEditorKind.Bool:
                case RawEditorKind.Enum:
                    return value?.ToString() ?? "null";
                default:
                    if (value == null) return "null";
                    try
                    {
                        return JToken.FromObject(value, serializer).ToString(Formatting.None);
                    }
                    catch (Exception)
                    {
                        // A value the serializer refuses is still worth showing - Raw exists to look
                        // at broken data, so falling back to ToString beats an empty row.
                        return value.ToString();
                    }
            }
        }

        public static bool TryParse(string text, Type declaredType, JsonSerializer serializer,
            out object value, out string error)
        {
            value = null;
            error = null;

            if (declaredType == null)
            {
                error = "no declared type";
                return false;
            }

            var type = Nullable.GetUnderlyingType(declaredType) ?? declaredType;

            try
            {
                switch (ResolveEditor(declaredType))
                {
                    case RawEditorKind.Text:
                        value = text;
                        return true;

                    case RawEditorKind.Bool:
                        if (!bool.TryParse(text, out var flag))
                        {
                            error = "expected true or false";
                            return false;
                        }

                        value = flag;
                        return true;

                    case RawEditorKind.Enum:
                        value = Enum.Parse(type, text, true);
                        return true;

                    default:
                        value = JToken.Parse(text).ToObject(declaredType, serializer);
                        return true;
                }
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        /// <summary> The one-line value a read-only row shows. Collections report their COUNT rather
        /// than their contents on purpose - serializing a dictionary of a hundred thousand objects to
        /// summarize it is the one way a read-only tree could still freeze the editor. </summary>
        public static string Summarize(RawNode node, JsonSerializer serializer, int maxLength)
        {
            var value = node.Read();
            switch (node.Kind)
            {
                case RawNodeKind.List:
                    return "[" + ((value as IList)?.Count ?? 0) + "]";
                case RawNodeKind.Dictionary:
                    return "{" + ((value as IDictionary)?.Count ?? 0) + "}";
                case RawNodeKind.Object:
                    return value == null ? "null" : value.GetType().Name;
                default:
                    return Truncate(ToText(value, node.DeclaredType, serializer), maxLength);
            }
        }

        // Cut through SurrogateUtils: a preview ending between the halves of an astral character shows a
        // replacement box. Cosmetic only (a row summary).

        private static string Truncate(string text, int maxLength)
        {
            if (text == null) return string.Empty;
            if (maxLength <= 0 || text.Length <= maxLength) return text;
            return SurrogateUtils.Truncate(text, maxLength) + "…";
        }
    }
}
