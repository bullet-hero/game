using BH.Core.Models;
using BH.Core.Models.Levels;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // TWO SMALL THINGS THAT EVERYTHING ELSE LEANS ON. `TimeData` is the clock every simulated frame
    // is stepped by, and `LevelSourceIds` names the places a level can come from - neither is
    // complicated and both are the kind of thing that gets changed by someone fixing something
    // nearby.
    //
    // `Update` ACCUMULATES rather than assigns, which is the one thing about `TimeData` that can be
    // got wrong silently: an assignment would leave `Time` holding the last frame's delta, so a
    // level would run at a constant near-zero clock and simply never advance - no exception, no log,
    // a frozen level that still ticks.
    //
    // The source ids double as localization key suffixes (`level-source_<id>`), so their VALUES are
    // part of the text contract and not merely internal names - which is why they are asserted as
    // literals here rather than compared to themselves.

    /// <summary> TimeData's accumulating clock, and the level source ids that double as text keys. </summary>
    public class TimeDataTests
    {
        private const float Tolerance = 1e-5f;

        #region TimeData

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Update_AccumulatesTimeAndKeepsTheLastDelta()
        {
            var time = TimeData.Default;

            time.Update(0.25f);
            Assert.AreEqual(0.25f, time.Time, Tolerance);
            Assert.AreEqual(0.25f, time.DeltaTime, Tolerance);

            time.Update(0.5f);
            Assert.AreEqual(0.75f, time.Time, Tolerance, "Update assigned the clock instead of advancing it");
            Assert.AreEqual(0.5f, time.DeltaTime, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Default_IsAZeroedClock()
        {
            var time = TimeData.Default;

            Assert.AreEqual(0f, time.Time, Tolerance);
            Assert.AreEqual(0f, time.DeltaTime, Tolerance);
            Assert.AreEqual(default(TimeData), time, "Default must be the same as default(TimeData)");
        }

        // Reset puts BOTH back, not only the accumulator - a restart that kept the last delta would
        // step the first frame of the new run by the last frame of the old one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_ClearsBothFields()
        {
            var time = new TimeData(10f, 0.016f);

            time.Reset();

            Assert.AreEqual(0f, time.Time, Tolerance);
            Assert.AreEqual(0f, time.DeltaTime, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Equality_ComparesBothFieldsAndAgreesWithGetHashCode()
        {
            var left = new TimeData(1f, 0.5f);
            var right = new TimeData(1f, 0.5f);

            Assert.AreEqual(left, right);
            Assert.AreEqual(left.GetHashCode(), right.GetHashCode());
            Assert.IsTrue(left.Equals((object)right));

            Assert.AreNotEqual(left, new TimeData(2f, 0.5f), "Time is ignored by Equals");
            Assert.AreNotEqual(left, new TimeData(1f, 0.25f), "DeltaTime is ignored by Equals");
        }

        // A struct is copied by assignment, and the whole reason this one is a struct is that a
        // caller holding a snapshot must not see the live clock move under it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACopy_DoesNotFollowTheOriginal()
        {
            var live = new TimeData(1f, 0.1f);
            var snapshot = live;

            live.Update(1f);

            Assert.AreEqual(1f, snapshot.Time, Tolerance);
            Assert.AreEqual(2f, live.Time, Tolerance);
        }

        #endregion

        #region LevelSourceIds

        // The values ARE the text keys, so they are spelled out rather than compared to themselves -
        // renaming one has to fail here and send whoever did it to DocsPublic/game.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SourceIds_AreTheKeySuffixesTheBrowserDrawsChipsFrom()
        {
            Assert.AreEqual("local", LevelSourceIds.Local);
            Assert.AreEqual("workshop", LevelSourceIds.Workshop);
            Assert.AreEqual("builtin", LevelSourceIds.Builtin);
        }

        // A source is identified by this string across the whole cache ("first source wins"), so two
        // of them sharing a value would silently merge two stores into one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SourceIds_AreDistinctAndLowercase()
        {
            var ids = new[] { LevelSourceIds.Local, LevelSourceIds.Workshop, LevelSourceIds.Builtin };
            var distinct = new System.Collections.Generic.HashSet<string>(ids);

            Assert.AreEqual(ids.Length, distinct.Count, "two level sources share an id");

            foreach (var id in ids)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(id));
                Assert.AreEqual(id.ToLowerInvariant(), id, $"'{id}' is not lowercase, so its key suffix is not either");
            }
        }

        #endregion
    }
}