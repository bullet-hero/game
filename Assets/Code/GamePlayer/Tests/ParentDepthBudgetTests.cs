using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;

namespace BH.GamePlayer.Tests
{
    // LevelRules.MaxObjectDepth (format) must not exceed LevelPlayerSettings.MaxChildInherit (player, the
    // stackalloc size), or deep content composes against a mid-chain ancestor silently. The gap is reserved:
    // the editor parents overlays under the selection.
    public class ParentDepthBudgetTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AuthoredDepth_LeavesTheEditorOverlayOneLevelUnderThePlayersCap()
        {
            var settings = ScriptableObject.CreateInstance<LevelPlayerSettings>();
            try
            {
                Assert.AreEqual(settings.MaxChildInherit - 1, LevelRules.MaxObjectDepth,
                    "authored depth must be exactly one below what the player can walk - the spare " +
                    "level belongs to the editor's selection/gizmo overlays");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
