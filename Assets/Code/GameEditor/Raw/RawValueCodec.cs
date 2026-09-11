using System;
using System.Collections;
using BH.SDK.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BH.GameEditor.Raw
{
    // Every value in the format is reachable as text, and that is the whole trick that keeps Raw from
    // needing a "type -> editor" table it would forever be behind on: the four shapes a control can
    // meaningfully offer (bool, number, string, enum) get one, and EVERYTHING else round-trips through
    // the SDK's own JsonSerializer - the same converters, the same wire form the file holds. A struct
    // nobody wrote a control for, a polymorphic IFloat, an id wrapper: all of them are already
    // serializable by construction, or they could not be saved.
    //
    // Editing a polymorphic value's VARIANT falls out of this for free. The custom converters write
    // [typeEnum, payload], so swapping RandomMinMax for a plain Value is editing the number at the
    // head of that array - no variant picker, no per-family switch on this side.
    //
    // Nothing here clamps, rounds or rule-checks. A parse failure is the only refusal in the whole of
    // Raw, and it is refused because there is physically no value to write, not because the value is
    // wrong - see this feature's own note on why Raw judges nothing.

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

        // Through SurrogateUtils like every other cut in this project: a preview ending between the
        // halves of an astral character shows a replacement box where the ellipsis should start.
        // Nothing is written from here - this is a row's summary text - so the damage is cosmetic,
        // which is exactly why it would never be reported.

        private static string Truncate(string text, int maxLength)
        {
            if (text == null) return string.Empty;
            if (maxLength <= 0 || text.Length <= maxLength) return text;
            return SurrogateUtils.Truncate(text, maxLength) + "…";
        }
    }
}
