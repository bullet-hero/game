using BH.Services.Shared.Avatars;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    // Exact at wholeness 1 and 0; alpha never rises as wholeness falls; several cells are part-way at once.

    /// <summary>
    /// <see cref="ShatterGridMath"/>: the body's 5x5 grid and how wholeness takes it apart.
    /// </summary>
    public class ShatterGridMathTests
    {
        private const float Tolerance = 0.0001f;
        private const uint Seed = 12345u;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellPositions_FillTheBody_WithoutLeavingIt()
        {
            var half = ShatterGridMath.CellSize * 0.5f;

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            {
                var position = ShatterGridMath.CellPosition(i);
                Assert.LessOrEqual(math.abs(position.x) + half, 0.51f, $"cell {i} x");
                Assert.LessOrEqual(math.abs(position.y) + half, 0.51f, $"cell {i} y");
            }
        }

        // Two translucent cells must not overlap: the shared strip is blended twice and draws a grid.

        [TestCase(0.5f)]
        [TestCase(0.999f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TranslucentCells_TileExactly(float alpha)
        {
            var size = ShatterGridMath.CellSizeFor(alpha);
            var step = ShatterGridMath.CellPosition(1).x - ShatterGridMath.CellPosition(0).x;

            Assert.AreEqual(step, size, Tolerance);
            Assert.Greater(ShatterGridMath.CellSizeFor(1f), step, "an opaque cell still overlaps its seam");
        }

        // The grid has to be centred, or a body that loses its rim drifts instead of thinning.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellPositions_AreCentredOnTheBody()
        {
            var sum = float2.zero;
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                sum += ShatterGridMath.CellPosition(i);

            Assert.AreEqual(0f, sum.x, Tolerance);
            Assert.AreEqual(0f, sum.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellsAreDistinct()
        {
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            for (var j = i + 1; j < ShatterGridMath.CellCount; j++)
                Assert.Greater(math.length(ShatterGridMath.CellPosition(i) - ShatterGridMath.CellPosition(j)),
                    Tolerance, $"cells {i} and {j} share a place");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FullWholeness_KeepsEveryCell()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                Assert.AreEqual(1f, ShatterGridMath.CellAlpha(ranks[i], 1f), Tolerance, $"cell {i}");
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoWholeness_KeepsNothing(float wholeness)
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                Assert.AreEqual(0f, ShatterGridMath.CellAlpha(ranks[i], wholeness), Tolerance, $"cell {i}");
        }

        // The rank is a permutation or it is nothing: a repeated rank means two cells claim one
        // place in the order and a missing one means a cell that never leaves.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RanksAreAPermutation()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);
            var seen = new bool[ShatterGridMath.CellCount];

            Assert.AreEqual(ShatterGridMath.CellCount, ranks.Length);
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            {
                Assert.IsFalse(seen[ranks[i]], $"rank {ranks[i]} used twice");
                seen[ranks[i]] = true;
            }
        }

        // The order has to follow the score, or the weights above tune nothing.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ALowerRankScoredHigher()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            for (var j = 0; j < ShatterGridMath.CellCount; j++)
            {
                if (ranks[i] >= ranks[j]) continue;
                Assert.GreaterOrEqual(ShatterGridMath.CellScore(i, Seed),
                    ShatterGridMath.CellScore(j, Seed), $"cells {i} and {j}");
            }
        }

        // A cell that came back as wholeness fell would read as the body repairing itself while it
        // is being hit.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FallingWholeness_NeverBrightensACell()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            {
                var previous = float.MaxValue;
                for (var step = 40; step >= 0; step--)
                {
                    var alpha = ShatterGridMath.CellAlpha(ranks[i], step / 40f);
                    Assert.LessOrEqual(alpha, previous + Tolerance,
                        $"cell {i} brightened at wholeness {step / 40f}");
                    previous = alpha;
                }
            }
        }

        // The order has to be VISIBLE, not merely stored: a lower rank is gone while a higher one is
        // still solid, at some wholeness in between.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ALowerRankFadesFirst()
        {
            for (var step = 0; step <= 40; step++)
            {
                var wholeness = step / 40f;
                for (var rank = 1; rank < ShatterGridMath.CellCount; rank++)
                    Assert.LessOrEqual(ShatterGridMath.CellAlpha(rank - 1, wholeness),
                        ShatterGridMath.CellAlpha(rank, wholeness) + Tolerance,
                        $"rank {rank - 1} outlived rank {rank} at wholeness {wholeness}");
            }
        }

        // The whole point of the fade width: a hard cutoff moves exactly one cell per 1/25 of
        // wholeness, which at any real speed is a row of squares popping.

        [TestCase(0.3f)]
        [TestCase(0.5f)]
        [TestCase(0.8f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SeveralCellsAreMidFadeAtOnce(float wholeness)
        {
            var fading = 0;
            for (var rank = 0; rank < ShatterGridMath.CellCount; rank++)
            {
                var alpha = ShatterGridMath.CellAlpha(rank, wholeness);
                if (alpha > 0.01f && alpha < 0.99f) fading++;
            }

            Assert.Greater(fading, 1, $"wholeness {wholeness}");
        }

        // The direction the author asked for: further out means likelier to be taken.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheRimLeavesBeforeTheMiddle()
        {
            var rim = 0f;
            var rimCount = 0;
            var middle = 0f;
            var middleCount = 0;

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            {
                var x = i % ShatterGridMath.Side;
                var y = i / ShatterGridMath.Side;
                var onRim = x == 0 || y == 0
                                   || x == ShatterGridMath.Side - 1 || y == ShatterGridMath.Side - 1;

                if (onRim)
                {
                    rim += ShatterGridMath.CellScore(i, Seed);
                    rimCount++;
                }
                else if (x >= 3 && x <= 4 && y >= 3 && y <= 4)
                {
                    middle += ShatterGridMath.CellScore(i, Seed);
                    middleCount++;
                }
            }

            Assert.Greater(rim / rimCount, middle / middleCount);
        }

        // Two runs of one level must come apart identically - the seed is the whole key, and nothing
        // here keeps state between calls.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OneSeed_AlwaysTearsTheSameWay()
        {
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                Assert.AreEqual(ShatterGridMath.CellScore(i, Seed),
                    ShatterGridMath.CellScore(i, Seed), Tolerance, $"cell {i}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnotherSeed_TearsDifferently()
        {
            var same = 0;
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                if (math.abs(ShatterGridMath.CellScore(i, Seed) - ShatterGridMath.CellScore(i, Seed + 1)) < 0.01f)
                    same++;

            Assert.Less(same, ShatterGridMath.CellCount / 2);
        }

        // TRACKS wholeness rather than equalling it, now that cells fade: the count of cells still
        // drawing at all runs ahead of the fraction, since a cell part-way out is still drawn. What
        // is pinned is the direction and the two ends.

        [TestCase(0f, 0, 0)]
        [TestCase(0.25f, 4, 14)]
        [TestCase(0.5f, 11, 22)]
        [TestCase(0.75f, 18, 25)]
        [TestCase(1f, 25, 25)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CellsLeft_TrackWholeness(float wholeness, int atLeast, int atMost)
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);

            var alive = 0;
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                if (ShatterGridMath.CellAlpha(ranks[i], wholeness) > 0f)
                    alive++;

            Assert.GreaterOrEqual(alive, atLeast);
            Assert.LessOrEqual(alive, atMost);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DistanceToSegment_MeasuresFromTheSegment_NotTheLine()
        {
            var a = new float2(0f, 0f);
            var b = new float2(1f, 0f);

            Assert.AreEqual(0f, ShatterGridMath.DistanceToSegment(new float2(0.5f, 0f), a, b), Tolerance);
            Assert.AreEqual(1f, ShatterGridMath.DistanceToSegment(new float2(0.5f, 1f), a, b), Tolerance);
            Assert.AreEqual(1f, ShatterGridMath.DistanceToSegment(new float2(2f, 0f), a, b), Tolerance);
            Assert.AreEqual(1f, ShatterGridMath.DistanceToSegment(new float2(-1f, 0f), a, b), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DistanceToSegment_SurvivesADegenerateSegment()
        {
            var a = new float2(1f, 1f);
            Assert.AreEqual(1f, ShatterGridMath.DistanceToSegment(new float2(1f, 2f), a, a), Tolerance);
        }

        // A tear has to actually reach the shell - an influence that is zero everywhere would make
        // the body dissolve evenly, which is the look this exists to avoid.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SomeCellsSitInAWound()
        {
            var touched = 0;
            for (var i = 0; i < ShatterGridMath.CellCount; i++)
                if (ShatterGridMath.WoundInfluence(ShatterGridMath.CellPosition(i), Seed) > 0.5f)
                    touched++;

            Assert.Greater(touched, 0);
            Assert.Less(touched, ShatterGridMath.CellCount);
        }

        // ZERO HEALTH IS ONE CLEAR CELL. The soft front never lights a cell fully at one cell's worth
        // of wholeness, so the last cell in the order holds by rule - and it is the only one lit.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OneCellsWorth_LeavesExactlyTheLastCellLit()
        {
            var wholeness = AvatarController.MinWholeness;
            var ranks = ShatterGridMath.BuildRanks(Seed);
            var full = 0;
            var rest = 0f;

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            {
                var alpha = ShatterGridMath.CellAlpha(ranks[i], wholeness);
                if (ranks[i] == ShatterGridMath.CellCount - 1) Assert.AreEqual(1f, alpha, Tolerance);
                if (alpha >= 1f - Tolerance) full++;
                else rest += alpha;
            }

            Assert.AreEqual(1, full, "exactly one cell is fully lit");
            Assert.Less(rest, 0.25f, "and the rest is well under a second cell");
        }

        // A LOST CELL IS A GHOST: dark and see-through, but THERE. The two ends are what the health
        // reading rests on - a lit cell is exactly the body, a spent one is plainly not it - and the
        // ghost must stay translucent, or it hides the hitbox ring it is meant to reveal.

        private static readonly float4 Body = new(0.514f, 0.761f, 0.957f, 1f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALitCell_IsTheBodysOwnColour()
        {
            var lit = ShatterGridMath.GhostedCellColor(Body, 1f);
            for (var c = 0; c < 4; c++) Assert.AreEqual(Body[c], lit[c], Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALostCell_IsDarkerAndTranslucentButNotGone()
        {
            var ghost = ShatterGridMath.GhostedCellColor(Body, 0f);

            Assert.Less(math.csum(ghost.xyz), math.csum(Body.xyz), "a ghost is darker than the body");
            Assert.Greater(ghost.w, 0f, "a ghost is still drawn");
            Assert.Less(ghost.w, Body.w, "a ghost lets the hitbox ring show through");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FallingWholeness_NeverBrightensAGhostedCell()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed);

            for (var i = 0; i < ShatterGridMath.CellCount; i++)
            {
                var previous = float.MaxValue;
                for (var step = 40; step >= 0; step--)
                {
                    var color = ShatterGridMath.GhostedCellColor(Body,
                        ShatterGridMath.CellAlpha(ranks[i], step / 40f));
                    var brightness = math.csum(color.xyz) * color.w;
                    Assert.LessOrEqual(brightness, previous + Tolerance, $"cell {i} at step {step}");
                    previous = brightness;
                }
            }
        }
    }
}