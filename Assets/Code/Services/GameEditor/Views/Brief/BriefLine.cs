using System.Collections.Generic;

namespace BH.Services.GameEditor.Views.Brief
{
    // THE LINE IS KEYS, NEVER TEXT, and that is what makes the whole thing testable: BriefInfoFormatter
    // builds one of these out of the model alone - no ILocalizedText, no Unity - and BriefInfoView is
    // the only thing that resolves it. A test asserts which parts a selection produces without a
    // string table, and a language change re-renders the line the view is already holding.
    //
    // A part is either a KEY (a sentence, translated) or a LITERAL (an identifier the author reads as
    // a token - an id, a track name, a resource's own file name). Translating a literal would be a
    // lie: it names something that exists under that name and nowhere else.

    /// <summary> How loudly a brief line's status reads. </summary>
    public enum BriefSeverity : byte
    {
        None = 0,

        /// <summary> Authored data behaving as designed, but not as the author probably meant. </summary>
        Warning = 1,

        /// <summary> Something the level references does not exist. </summary>
        Error = 2,
    }

    /// <summary> One segment of a brief line: a localization key with arguments, or a literal token. </summary>
    public readonly struct BriefPart
    {
        public readonly string Key;
        public readonly string Text;
        public readonly object[] Args;

        private BriefPart(string key, string text, object[] args)
        {
            Key = key;
            Text = text;
            Args = args;
        }

        /// <summary> True when this part carries text of its own rather than a key to resolve. </summary>
        public bool IsLiteral => Key == null;

        public static BriefPart Localized(string key, params object[] args) => new(key, null, args);
        public static BriefPart Literal(string text) => new(null, text, null);
    }

    /// <summary> The optional second line under a brief line - what is wrong, and how badly. </summary>
    public readonly struct BriefStatus
    {
        public readonly BriefSeverity Severity;
        public readonly string Key;
        public readonly object[] Args;

        private BriefStatus(BriefSeverity severity, string key, object[] args)
        {
            Severity = severity;
            Key = key;
            Args = args;
        }

        public bool HasValue => Severity != BriefSeverity.None;

        public static BriefStatus None => default;
        public static BriefStatus Warning(string key, params object[] args)
            => new(BriefSeverity.Warning, key, args);
        public static BriefStatus Error(string key, params object[] args)
            => new(BriefSeverity.Error, key, args);
    }

    /// <summary> What the header line above an inspector tab says about the current selection. </summary>
    public readonly struct BriefLine
    {
        public readonly IReadOnlyList<BriefPart> Parts;
        public readonly BriefStatus Status;

        public BriefLine(IReadOnlyList<BriefPart> parts, BriefStatus status = default)
        {
            Parts = parts;
            Status = status;
        }

        /// <summary> Nothing selected - the line is blank and the status hidden. </summary>
        public static BriefLine Empty => default;

        public bool IsEmpty => Parts == null || Parts.Count == 0;
    }
}
