namespace BH.Services.Root.Models
{
    /// <summary> One row of the Guidelines index: a window hint, ready to list and to open. </summary>
    public readonly struct HintIndexEntry
    {
        /// <summary> The hint's BASE key - what <c>HintWindowView.Open</c> takes. </summary>
        public readonly string Key;

        /// <summary> The key's second segment, which is what the index groups by. </summary>
        public readonly string Area;

        /// <summary> The hint's own header, already localized. </summary>
        public readonly string Header;

        public HintIndexEntry(string key, string area, string header)
        {
            Key = key;
            Area = area;
            Header = header;
        }
    }
}
