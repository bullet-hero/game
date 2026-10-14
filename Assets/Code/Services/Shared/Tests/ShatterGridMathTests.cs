using BH.Services.Shared.Avatars;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    // Exact at wholeness 1 and 0; alpha never rises as wholeness falls; several cells are part-way at once.

    /// <summary>
    /// <see cref="ShatterGridMath"/>: the body's grid - the classic 5x5 and a skin's - and how wholeness
    /// takes it apart.
    /// </summary>
    public class ShatterGridMathTests
    {
        private const float Tolerance = 0.0001f;
        private const uint Seed = 12345u;
        private const int Side = 5;
        private const int CellCount = Side * Side;

        private static FixedList128Bytes<byte> Full(int count = CellCount)
        {
            var mask = new FixedList128Bytes<byte>();
            for (var i = 0; i < count; i++) mask.Add(1);
            return mask;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellPositions_FillTheBody_WithoutLeavingIt()
        {
            var half = ShatterGridMath.CellSize(Side, Side).x * 0.5f;

            for (var i = 0; i < CellCount; i++)
            {
                var position = ShatterGridMath.CellPosition(i, Side, Side);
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
            var size = ShatterGridMath.CellSizeFor(alpha, Side, Side).x;
            var step = ShatterGridMath.CellPosition(1, Side, Side).x - ShatterGridMath.CellPosition(0, Side, Side).x;

            Assert.AreEqual(step, size, Tolerance);
            Assert.Greater(ShatterGridMath.CellSizeFor(1f, Side, Side).x, step,
                "an opaque cell still overlaps its seam");
        }

        // The grid has to be centred, or a body that loses its rim drifts instead of thinning.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellPositions_AreCentredOnTheBody()
        {
            var sum = float2.zero;
            for (var i = 0; i < CellCount; i++)
                sum += ShatterGridMath.CellPosition(i, Side, Side);

            Assert.AreEqual(0f, sum.x, Tolerance);
            Assert.AreEqual(0f, sum.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellsAreDistinct()
        {
            for (var i = 0; i < CellCount; i++)
            for (var j = i + 1; j < CellCount; j++)
                Assert.Greater(
                    math.length(ShatterGridMath.CellPosition(i, Side, Side) -
                                ShatterGridMath.CellPosition(j, Side, Side)),
                    Tolerance, $"cells {i} and {j} share a place");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FullWholeness_KeepsEveryCell()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());

            for (var i = 0; i < CellCount; i++)
                Assert.AreEqual(1f, ShatterGridMath.CellAlpha(ranks[i], 1f, CellCount), Tolerance, $"cell {i}");
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoWholeness_KeepsNothing(float wholeness)
        {
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());

            for (var i = 0; i < CellCount; i++)
                Assert.AreEqual(0f, ShatterGridMath.CellAlpha(ranks[i], wholeness, CellCount), Tolerance, $"cell {i}");
        }

        // The rank is a permutation or it is nothing: a repeated rank means two cells claim one
        // place in the order and a missing one means a cell that never leaves.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RanksAreAPermutation()
        {
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());
            var seen = new bool[CellCount];

            Assert.AreEqual(CellCount, ranks.Length);
            for (var i = 0; i < CellCount; i++)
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
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());

            for (var i = 0; i < CellCount; i++)
            for (var j = 0; j < CellCount; j++)
            {
                if (ranks[i] >= ranks[j]) continue;
                Assert.GreaterOrEqual(ShatterGridMath.CellScore(i, Seed, Side, Side),
                    ShatterGridMath.CellScore(j, Seed, Side, Side), $"cells {i} and {j}");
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
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());

            for (var i = 0; i < CellCount; i++)
            {
                var previous = float.MaxValue;
                for (var step = 40; step >= 0; step--)
                {
                    var alpha = ShatterGridMath.CellAlpha(ranks[i], step / 40f, CellCount);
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
                for (var rank = 1; rank < CellCount; rank++)
                    Assert.LessOrEqual(ShatterGridMath.CellAlpha(rank - 1, wholeness, CellCount),
                        ShatterGridMath.CellAlpha(rank, wholeness, CellCount) + Tolerance,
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
            for (var rank = 0; rank < CellCount; rank++)
            {
                var alpha = ShatterGridMath.CellAlpha(rank, wholeness, CellCount);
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

            for (var i = 0; i < CellCount; i++)
            {
                var x = i % Side;
                var y = i / Side;
                var onRim = x == 0 || y == 0
                                   || x == Side - 1 || y == Side - 1;

                if (onRim)
                {
                    rim += ShatterGridMath.CellScore(i, Seed, Side, Side);
                    rimCount++;
                }
                else if (x >= 3 && x <= 4 && y >= 3 && y <= 4)
                {
                    middle += ShatterGridMath.CellScore(i, Seed, Side, Side);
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
            for (var i = 0; i < CellCount; i++)
                Assert.AreEqual(ShatterGridMath.CellScore(i, Seed, Side, Side),
                    ShatterGridMath.CellScore(i, Seed, Side, Side), Tolerance, $"cell {i}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnotherSeed_TearsDifferently()
        {
            var same = 0;
            for (var i = 0; i < CellCount; i++)
                if (math.abs(ShatterGridMath.CellScore(i, Seed, Side, Side) -
                             ShatterGridMath.CellScore(i, Seed + 1, Side, Side)) < 0.01f)
                    same++;

            Assert.Less(same, CellCount / 2);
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
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());

            var alive = 0;
            for (var i = 0; i < CellCount; i++)
                if (ShatterGridMath.CellAlpha(ranks[i], wholeness, CellCount) > 0f)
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
            for (var i = 0; i < CellCount; i++)
                if (ShatterGridMath.WoundInfluence(ShatterGridMath.CellPosition(i, Side, Side), Seed, Side, Side) >
                    0.5f)
                    touched++;

            Assert.Greater(touched, 0);
            Assert.Less(touched, CellCount);
        }

        // ZERO HEALTH IS ONE CLEAR CELL. The soft front never lights a cell fully at one cell's worth
        // of wholeness, so the last cell in the order holds by rule - and it is the only one lit.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OneCellsWorth_LeavesExactlyTheLastCellLit()
        {
            var wholeness = ShatterGridMath.MinWholeness(CellCount);
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());
            var full = 0;
            var rest = 0f;

            for (var i = 0; i < CellCount; i++)
            {
                var alpha = ShatterGridMath.CellAlpha(ranks[i], wholeness, CellCount);
                if (ranks[i] == CellCount - 1) Assert.AreEqual(1f, alpha, Tolerance);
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
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());

            for (var i = 0; i < CellCount; i++)
            {
                var previous = float.MaxValue;
                for (var step = 40; step >= 0; step--)
                {
                    var color = ShatterGridMath.GhostedCellColor(Body,
                        ShatterGridMath.CellAlpha(ranks[i], step / 40f, CellCount));
                    var brightness = math.csum(color.xyz) * color.w;
                    Assert.LessOrEqual(brightness, previous + Tolerance, $"cell {i} at step {step}");
                    previous = brightness;
                }
            }
        }

        // Captured from the fixed 5x5 before the grid took a size: the classic body tears exactly as before.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheClassicGrid_TearsAsItDidBeforeSkins()
        {
            Assert.AreEqual(0.952608f, ShatterGridMath.CellScore(0, Seed, Side, Side), Tolerance);
            Assert.AreEqual(0.0809200853f, ShatterGridMath.CellScore(12, Seed, Side, Side), Tolerance);
            Assert.AreEqual(0.8124755f, ShatterGridMath.CellScore(24, Seed, Side, Side), Tolerance);

            var expected = new byte[]
            {
                0, 8, 15, 13, 1, 9, 16, 21, 17, 4, 6, 20, 24, 23, 12, 7, 19, 22, 18, 10, 2, 14, 11, 5, 3,
            };
            var ranks = ShatterGridMath.BuildRanks(Seed, Side, Side, Full());
            for (var i = 0; i < CellCount; i++) Assert.AreEqual(expected[i], ranks[i], $"cell {i}");
        }

        [TestCase(3, 3)]
        [TestCase(8, 8)]
        [TestCase(6, 3)]
        [TestCase(3, 8)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnyGrid_RanksItsFilledCellsAndStaysInsideTheBody(int columns, int rows)
        {
            var count = columns * rows;
            var mask = Full(count);
            mask[0] = 0;
            mask[count - 1] = 0;

            var ranks = ShatterGridMath.BuildRanks(Seed, columns, rows, mask);
            var seen = new bool[count - 2];
            var half = ShatterGridMath.CellSize(columns, rows) * 0.5f;

            Assert.AreEqual(count, ranks.Length);
            for (var i = 0; i < count; i++)
            {
                var position = ShatterGridMath.CellPosition(i, columns, rows);
                Assert.LessOrEqual(math.abs(position.x) + half.x, 0.51f, $"cell {i} x");
                Assert.LessOrEqual(math.abs(position.y) + half.y, 0.51f, $"cell {i} y");

                if (mask[i] == 0)
                {
                    Assert.AreEqual(ShatterGridMath.EmptyRank, ranks[i], $"empty cell {i}");
                    continue;
                }

                Assert.Less(ranks[i], count - 2, $"cell {i}");
                Assert.IsFalse(seen[ranks[i]], $"rank {ranks[i]} used twice");
                seen[ranks[i]] = true;
                Assert.AreEqual(1f, ShatterGridMath.CellAlpha(ranks[i], 1f, count - 2), Tolerance);
                Assert.AreEqual(0f, ShatterGridMath.CellAlpha(ranks[i], 0f, count - 2), Tolerance);
            }
        }

        // ZERO HEALTH IS ONE CLEAR CELL with holes too: the floor is one FILLED cell's worth.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AHoledBody_StillHoldsItsLastFilledCell()
        {
            const int columns = 6;
            const int rows = 5;
            var mask = Full(columns * rows);
            var filled = columns * rows;
            for (var i = 0; i < columns * rows; i += 4)
            {
                mask[i] = 0;
                filled--;
            }

            var ranks = ShatterGridMath.BuildRanks(Seed, columns, rows, mask);
            var wholeness = ShatterGridMath.MinWholeness(filled);
            var full = 0;

            for (var i = 0; i < columns * rows; i++)
            {
                if (mask[i] == 0) continue;
                if (ShatterGridMath.CellAlpha(ranks[i], wholeness, filled) >= 1f - Tolerance) full++;
            }

            Assert.AreEqual(1, full, "exactly one filled cell is fully lit");
        }
    }
}