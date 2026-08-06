using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;

namespace BH.GamePlayer.Tests
{
    // Two numbers in two assemblies have to agree and nothing else makes them: the format says how
    // deep authored content may nest (LevelRules.MaxObjectDepth), the player says how deep it can
    // actually walk (LevelPlayerSettings.MaxChildInherit, the size of BuildInstancesParentingJob's
    // stackalloc). Raising the format's number past the player's does not fail to compile, does not
    // fail validation and does not throw - the object simply composes against a mid-chain ancestor
    // and renders in the wrong place.
    //
    // The gap between them is not slack, it is reserved: the editor parents its own overlays (the
    // selection outline's marching-ants segments, the gizmo handles) one level under the selected
    // object, so authored content at the player's cap would push its own overlay past it.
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
