using Newtonsoft.Json;

namespace BH.GameEditor.Raw
{
    // The single place a Raw edit lands (as GeneratorForm.Write): UIElements dispatches ChangeEvent only on a
    // live panel, so a write inside a VisualElement is untestable. Reporting is the caller's. Only a parse
    // failure refuses: Raw checks no rule and clamps no range.

    /// <summary> Parses text into a Raw slot's declared type and writes it. </summary>
    public static class RawWriter
    {
        public static bool TryWrite(RawNode node, string text, JsonSerializer serializer, out string error)
        {
            error = null;
            if (node == null)
            {
                error = "no slot";
                return false;
            }
            if (!node.IsEditable)
            {
                error = "a collection is edited with + and -";
                return false;
            }

            if (!RawValueCodec.TryParse(text, node.DeclaredType, serializer, out var value, out error))
                return false;

            if (!node.Write(value))
            {
                error = "this slot cannot be written";
                return false;
            }
            return true;
        }
    }
}
