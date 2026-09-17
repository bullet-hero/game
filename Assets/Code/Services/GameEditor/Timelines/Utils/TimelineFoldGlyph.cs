using System.Collections.Generic;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // THE FOLD ARROW IS PART OF THE LABEL'S TEXT, not an element beside it, and that is the whole
    // reason this file is three lines of logic: a clip's label is one pooled `Label` whose text the
    // drawer rewrites only when the data version moved (TimelineItemsDrawer's `TextStale`), and
    // whose horizontal position slides so that a clip scrolled half off screen keeps its caption
    // readable (TimelineItemGeometry.ResolveLabelOffsetPx). A second element would need its own
    // pooling, its own visibility rule and its own copy of that offset; a prefix needs none of the
    // three and cannot fall out of step with the caption it belongs to.
    //
    // A LEAF GETS NOTHING AT ALL, not a blank of the same width. A timeline row is not indented -
    // there is no column of arrows for an empty slot to keep - so reserving one would only move
    // every leaf's name one glyph right of every parent's for no reader's benefit. That is the
    // opposite call from the frame hierarchy's rows, where the arrow's slot IS the indent column
    // (see FrameHierarchyView.UpdateNesting).
    public static class TimelineFoldGlyph
    {
        // Kept here rather than inline at the two call sites so the pair can be swapped in one
        // place: the editor's UI Toolkit font decides whether a glyph draws at all, and U+25B8 /
        // U+25BE are the small triangles rather than the ubiquitous large ones. If either comes out
        // as a missing-glyph box, "▶"/"▼" (U+25B6/U+25BC) are the wide-coverage fallback and
        // nothing else has to change.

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
