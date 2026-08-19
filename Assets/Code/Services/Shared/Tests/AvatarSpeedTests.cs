using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The scale AvatarController multiplies EVERY speed by - walking, dashing, the knockback a hit
    // gives it - which is the whole reason it is one number rather than three settings: a dash that
    // kept its own speed while the walk was halved would cover a distance the dashSpeed/dashTime
    // balance was never tuned for.
    //
    // The rest of UpdateAvatar is not covered here for the reason ControlInputTests already records
    // (it needs a live LevelPlayer); this is the half that can be split off and pinned down.

    /// <summary>
    /// <see cref="AvatarController.GetSpeedScale"/>: how the player's size and the level's Speed
    /// track combine into one multiplier.
    /// </summary>
    public class AvatarSpeedTests
    {
        private const float Tolerance = 0.0001f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeutralInputs_LeaveTheSpeedAlone()
            => Assert.AreEqual(1f, AvatarController.GetSpeedScale(1f, 1f, 1f), Tolerance);

        [TestCase(2f, 2f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(0f, 0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AtFullInfluence_SpeedIsProportionalToSize(float size, float expected)
            => Assert.AreEqual(expected, AvatarController.GetSpeedScale(size, 1f, 1f), Tolerance);

        // Influence 0 is what an author sets to get the old behaviour back - a giant and a dot moving
        // at the same pace - so it has to ignore the size completely rather than merely damp it.
        [TestCase(4f)]
        [TestCase(0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AtZeroInfluence_SizeIsIgnored(float size)
            => Assert.AreEqual(1f, AvatarController.GetSpeedScale(size, 1f, 0f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PartialInfluence_SitsBetweenTheTwo()
        {
            var half = AvatarController.GetSpeedScale(3f, 1f, 0.5f);

            Assert.AreEqual(2f, half, Tolerance);
            Assert.Greater(half, AvatarController.GetSpeedScale(3f, 1f, 0f));
            Assert.Less(half, AvatarController.GetSpeedScale(3f, 1f, 1f));
        }

        // The two are independent multipliers, not alternatives: a level slowing a section down while
        // the player happens to be large must get both effects at once.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SizeAndSpeed_Multiply()
        {
            Assert.AreEqual(1f, AvatarController.GetSpeedScale(2f, 0.5f, 1f), Tolerance);
            Assert.AreEqual(4f, AvatarController.GetSpeedScale(2f, 2f, 1f), Tolerance);
            Assert.AreEqual(0.5f, AvatarController.GetSpeedScale(2f, 0.5f, 0f), Tolerance);
        }

        // The influence is a feel setting on a serialized asset, so an out-of-range value is an edit
        // away at all times - saturating it here keeps that from inverting or overshooting the size.
        [TestCase(2f)]
        [TestCase(-1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnOutOfRangeInfluence_IsSaturated(float influence)
        {
            var expected = influence > 0f
                ? AvatarController.GetSpeedScale(3f, 1f, 1f)
                : AvatarController.GetSpeedScale(3f, 1f, 0f);

            Assert.AreEqual(expected, AvatarController.GetSpeedScale(3f, 1f, influence), Tolerance);
        }
    }
}
