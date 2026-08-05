namespace BH.Services.GameEditor.Models
{
    // What a repair actually did, captured while it happens. It cannot be reconstructed afterwards:
    // once a fix lands, the issue that described it is gone from the next analysis pass, and the old
    // value exists nowhere but in whatever read it before the write.

    /// <summary> One applied repair: which rule, where, and what the value became. </summary>
    public readonly struct RuleFixRecord
    {
        public readonly string NameKey;
        public readonly RuleRoot Root;
        public readonly string Path;
        public readonly string ValueBefore;
        public readonly string ValueAfter;

        public RuleFixRecord(string nameKey, RuleRoot root, string path, string valueBefore, string valueAfter)
        {
            NameKey = nameKey;
            Root = root;
            Path = path;
            ValueBefore = valueBefore;
            ValueAfter = valueAfter;
        }
    }
}
