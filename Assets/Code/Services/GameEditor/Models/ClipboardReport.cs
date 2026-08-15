namespace BH.Services.GameEditor.Models
{
    /// <summary> The outcome of one clipboard operation, as the clipboard modal shows it. </summary>
    public readonly struct ClipboardReport
    {
        public readonly string Text;
        public readonly bool IsError;

        public ClipboardReport(string text, bool isError)
        {
            Text = text;
            IsError = isError;
        }
    }
}
