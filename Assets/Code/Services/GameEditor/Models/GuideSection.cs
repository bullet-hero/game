namespace BH.Services.GameEditor.Models
{
    /// <summary> One heading in the guide, and the articles printed under it. </summary>
    public readonly struct GuideSection
    {
        /// <summary> The heading's key, `guide_section_&lt;name&gt;`. </summary>
        public readonly string TitleKey;

        public readonly GuideArticle[] Articles;

        public GuideSection(string titleKey, params GuideArticle[] articles)
        {
            TitleKey = titleKey;
            Articles = articles;
        }
    }
}
