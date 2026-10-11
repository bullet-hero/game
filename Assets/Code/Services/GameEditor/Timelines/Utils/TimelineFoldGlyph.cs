using System.Collections.Generic;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // The arrow is a PREFIX in the label's text, not an element (Docs/Editor/TIMELINES.md, "The arrow is a
    // PREFIX"). A leaf gets nothing, not a blank: a timeline row is not indented, unlike the hierarchy's
    // arrow slot (FrameHierarchyView .UpdateNesting).
    public static class TimelineFoldGlyph
    {
        // One place to swap the pair: the UI Toolkit font decides whether a glyph draws. U+25B8/U+25BE are
        // the small triangles; U+25B6/U+25BC are the wide-coverage fallback.

        /// <summary> Prefix of a row whose subtree is folded away. </summary>
        public const string Collapsed = "▸ ";

        /// <summary> Prefix of a row whose subtree is drawn. </summary>
        public const string Expanded = "▾ ";

        /// <summary> Prefix of a row that folds nothing. </summary>
        public const string None = "";

        /// <summary> The arrow this row's label starts with, given the ids something hangs off and
        /// the fold state the timeline draws by. The scope is what answers the row's KIND, which
        /// is what the fold state is resolved against. </summary>
        public static string For(HashSet<ObjectId> parentIds, IObjectScope scope,
            HierarchyExpansion expansion, ObjectId objectId)
        {
            if (parentIds == null || !parentIds.Contains(objectId)) return None;
            return TimelineCollapseRules.IsExpandedRow(scope, expansion, objectId) ? Expanded : Collapsed;
        }
    }
}
