namespace BH.Services.GameEditor.Models
{
    // THE GUIDE IS A HAND-WRITTEN LIST, and that is the whole difference between it and what this
    // screen used to show. It used to derive its rows from the string table - every `hint_*_header`
    // entry, sorted by area and then alphabetically - which made it an index of the CONTEXTUAL
    // hints. Those hints answer "what is this panel I am looking at", so away from that panel most
    // of them say nothing: `hint_gen_test_odd` and `hint_editor_inspector_ease` are correct text in
    // the wrong place, and a list of seventy-six of them sorted alphabetically is not a guide.
    //
    // What an author actually needs is the opposite kind of text: what a level IS, what resources it
    // needs, what the licensing policy asks of them, how to work faster - none of which belongs to
    // any one panel, and therefore none of which any `?` button can ever hold.
    //
    // So the ORDER is editorial and has to be written down. Reading order is half the value of a
    // guide, and no rule derivable from a key can produce it: `first-level` must come after
    // `what-is-level` because one is read before the other, and alphabetically it comes before it.
    // A catalog in code also means every key here is a key DECLARED in code, so `Audit Keys` and
    // `LocalizationTableTests` fail the build on an article whose text was never written - the same
    // lock every other code-declared key already has.
    //
    // Sections are added in waves as their text is written. An article listed here without its
    // entries is a red test, never a blank window.

    /// <summary> Every guide article, in the order an author should meet them. </summary>
    public static class GuideCatalog
    {
        /// <summary> The scope every guide key carries. </summary>
        public const string KeyPrefix = "guide_";

        /// <summary> The section headings, in reading order, with their articles. </summary>
        public static readonly GuideSection[] Sections =
        {
            new("guide_section_start",
                new GuideArticle("guide_start_what-is-level"),
                new GuideArticle("guide_start_first-level"),
                new GuideArticle("guide_start_mental-model"),
                new GuideArticle("guide_start_frames-and-time")),

            new("guide_section_resources",
                new GuideArticle("guide_resources_what-you-need"),
                new GuideArticle("guide_resources_audio"),
                new GuideArticle("guide_resources_images-fonts"),
                new GuideArticle("guide_resources_folder-and-backups")),

            new("guide_section_licensing",
                new GuideArticle("guide_licensing_overview"),
                new GuideArticle("guide_licensing_two-options"),
                new GuideArticle("guide_licensing_where-to-take"),
                new GuideArticle("guide_licensing_resource-meta"),
                new GuideArticle("guide_licensing_publish-readiness"),
                new GuideArticle("guide_licensing_permission-letter")),

            new("guide_section_craft",
                new GuideArticle("guide_craft_readability"),
                new GuideArticle("guide_craft_rhythm"),
                new GuideArticle("guide_craft_difficulty"),
                new GuideArticle("guide_craft_composition"),
                new GuideArticle("guide_craft_color-themes")),

            new("guide_section_workflow",
                new GuideArticle("guide_workflow_pipeline"),
                new GuideArticle("guide_workflow_reuse"),
                new GuideArticle("guide_workflow_speed"),
                new GuideArticle("guide_workflow_safety"),

                // After safety and before sharing: letting a bot play is how an author checks the
                // work, and what it is worth checking FOR only makes sense once the level is
                // something you would mind losing.
                new GuideArticle("guide_workflow_bot"),

                // Last in the section on purpose: handing a level to somebody else is what an
                // author does once the work is worth keeping, and the article leans on the two
                // before it - the level folder is what an archive is made of, and a password is one
                // more way to lose work if it is treated casually.
                new GuideArticle("guide_workflow_sharing")),

            new("guide_section_performance",
                new GuideArticle("guide_performance_budget"),
                new GuideArticle("guide_performance_mobile"),
                new GuideArticle("guide_performance_afterbeat-import")),

            new("guide_section_reference",
                // This one's header and body are GENERATED from Terms.tsv by
                // `Tools/Localization/Rebuild Glossary` (`Services.Editor`'s GlossaryTool owns the
                // key), so the terms a reader sees can never drift from the file that defines them.
                // Only its summary is written by hand.
                new GuideArticle("guide_reference_glossary"),
                new GuideArticle("guide_reference_metadata")),
        };
    }
}