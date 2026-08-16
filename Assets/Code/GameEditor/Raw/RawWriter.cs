using Newtonsoft.Json;

namespace BH.GameEditor.Raw
{
    // The single place a Raw edit lands, for the reason GeneratorForm.Write exists next door: UI
    // Toolkit dispatches ChangeEvent only for a control attached to a live panel, so a write path
    // living inside a VisualElement is untestable in EditMode by construction. Parse and write are
    // here; reporting the failure and recording the path are the caller's, since only it knows which
    // row to put the message on.
    //
    // The only refusal is a parse failure, and it is not a judgement about the value - there is
    // physically nothing to write. Raw checks no rule, clamps no range and rejects no number.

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
