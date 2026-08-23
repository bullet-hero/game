using BH.Shared.Utils;

namespace BH.Services.GameEditor.Models
{
    // An article is addressed by ONE key and everything else is derived from it - the row's title,
    // the row's summary, the window's own header and body. A struct carrying four separate key
    // strings would let three of them be right and the fourth point at nothing, and nothing in the
    // project would notice until someone opened that row.

    /// <summary> One entry of the author's guide: a row in the list and the window it opens. </summary>
    public readonly struct GuideArticle
    {
        /// <summary> The article's own key, `guide_&lt;section&gt;_&lt;name&gt;`. </summary>
        public readonly string Key;

        public GuideArticle(string key)
        {
            Key = key;
        }

        /// <summary> The row's title, and the window's title too. </summary>
        public string HeaderKey => LocalizationKeyFormat.Header(Key);

        /// <summary> The one line under the title, shown only in the list. </summary>
        public string SummaryKey => LocalizationKeyFormat.Summary(Key);
    }
}
