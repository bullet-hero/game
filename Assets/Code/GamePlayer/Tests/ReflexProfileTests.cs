using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using NUnit.Framework;
using UnityEngine;

namespace BH.GamePlayer.Tests
{
    // The first case is load-bearing: the menu profile must not move the game's own numbers, so Game is
    // compared against the object under test (ToRuntime). Settings use CreateInstance (field defaults), not
    // the shipped asset, so a retune stays green.

    public class ReflexProfileTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GameProfile_KeepsTheAuthoredHorizon()
        {
            var settings = ScriptableObject.CreateInstance<ReflexBotSettings>();
            try
            {
                var game = settings.ToRuntime(ReflexProfile.Game);

                Assert.AreEqual(settings.RingSlots, game.RingSlots,
                    "the shipped runtime must keep every slot the asset authored");
                Assert.AreEqual(settings.HorizonSeconds, game.HorizonSeconds,
                    "and the horizon it authored");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GameProfile_IsWhatAnUnspecifiedCallGets()
        {
            var settings = ScriptableObject.CreateInstance<ReflexBotSettings>();
            try
            {
                Assert.AreEqual(settings.ToRuntime(ReflexProfile.Game).RingSlots,
                    settings.ToRuntime().RingSlots,
                    "the default argument is what every existing call site passes implicitly");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EditorProfile_KeepsOnlyPartOfTheRing()
        {
            var settings = ScriptableObject.CreateInstance<ReflexBotSettings>();
            try
            {
                var editor = settings.ToRuntime(ReflexProfile.EditorPreview);

                Assert.Less(editor.RingSlots, settings.RingSlots);
                Assert.GreaterOrEqual(editor.RingSlots, 1, "a ring is never empty");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        // At one slot BuildTail's target is already met by the head slot (rasterized from the LIVE frame): no
        // future frame is built, and the ring is one grid, not RingSlots of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MenuProfile_HoldsOneSlotAndBuildsNoFuture()
        {
            var settings = ScriptableObject.CreateInstance<ReflexBotSettings>();
            try
            {
                var menu = settings.ToRuntime(ReflexProfile.MenuArena);

                Assert.AreEqual(1, menu.RingSlots);
                Assert.AreEqual(menu.CellCount, menu.RingCellCount);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        // The three that exist because the menu is WATCHED rather than played: a wide deadband so a
        // stationary avatar stops playing its move trail, a slower mid-dash turn so it stops spinning,
        // and no idle drift. None of them may reach a run - that is what the second half asserts.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MenuProfile_CalmsTheAvatarWithoutTouchingTheRun()
        {
            var settings = ScriptableObject.CreateInstance<ReflexBotSettings>();
            try
            {
                var menu = settings.ToRuntime(ReflexProfile.MenuArena);
                var game = settings.ToRuntime(ReflexProfile.Game);

                Assert.Greater(menu.TargetDeadband, game.TargetDeadband,
                    "a watched avatar needs a wider deadband than a played one");
                Assert.Greater(menu.DashSteeringResponse, game.DashSteeringResponse,
                    "a near-zero dash response is what reads as spinning");
                Assert.AreEqual(0f, menu.WanderWeight, "the arena's bot should stand still when it is safe");

                Assert.Greater(game.DashSteeringResponse, 0f, "the run keeps a steerable dash");
                Assert.AreEqual(settings.HorizonSeconds, game.HorizonSeconds);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MenuProfile_LeavesEveryOtherProfileAlone()
        {
            var settings = ScriptableObject.CreateInstance<ReflexBotSettings>();
            try
            {
                settings.ToRuntime(ReflexProfile.MenuArena);

                var game = settings.ToRuntime(ReflexProfile.Game);
                Assert.AreEqual(settings.RingSlots, game.RingSlots,
                    "resolving the menu profile must not leave state behind on the asset");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}