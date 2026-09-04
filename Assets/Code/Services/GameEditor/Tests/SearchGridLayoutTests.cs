using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The two numbers the search picker's grid is virtualized by. What they have to guarantee is a
    // pair: a row never asks for more width than it was given (the cells do not shrink - they are
    // `flex-shrink: 0` at a fixed 180px - so one column too many overflows the viewport instead of
    // wrapping), and the rows always cover every cell (one row too few silently drops the tail of
    // the catalogue, which reads as a shape simply not existing).

    /// <summary> Columns per viewport and rows per cell count. </summary>
    public class SearchGridLayoutTests
    {
        private const float Cell = 186f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Columns_FitsWholeCellsOnly()
        {
            Assert.AreEqual(3, SearchGridLayout.Columns(Cell * 3f, Cell));
            Assert.AreEqual(3, SearchGridLayout.Columns(Cell * 3.9f, Cell), "a partial cell is not a column");
            Assert.AreEqual(4, SearchGridLayout.Columns(Cell * 4f, Cell));
        }

        // Before the first layout pass the width is NaN or zero, and a hidden panel keeps it there.
        // One column is the answer the geometry callback then corrects - never zero, which is a
        // division by zero in the row count, and never a guess at what the panel will end up being.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Columns_UnknownWidth_IsOne()
        {
            Assert.AreEqual(1, SearchGridLayout.Columns(float.NaN, Cell));
            Assert.AreEqual(1, SearchGridLayout.Columns(0f, Cell));
            Assert.AreEqual(1, SearchGridLayout.Columns(-100f, Cell));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Columns_ViewportNarrowerThanOneCell_IsStillOne()
        {
            Assert.AreEqual(1, SearchGridLayout.Columns(Cell * 0.4f, Cell));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Columns_DegenerateCellWidth_IsOne()
        {
            Assert.AreEqual(1, SearchGridLayout.Columns(1000f, 0f));
            Assert.AreEqual(1, SearchGridLayout.Columns(1000f, float.NaN));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rows_LastRowIsShort()
        {
            Assert.AreEqual(0, SearchGridLayout.Rows(0, 5));
            Assert.AreEqual(1, SearchGridLayout.Rows(1, 5));
            Assert.AreEqual(1, SearchGridLayout.Rows(5, 5));
            Assert.AreEqual(2, SearchGridLayout.Rows(6, 5));
        }

        // The property that actually matters, over the real catalogue size: every cell is on a row,
        // and no row is empty.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rows_CoverEveryCellAndNoMore()
        {
            for (var columns = 1; columns <= 12; columns++)
            {
                for (var total = 0; total <= 500; total++)
                {
                    var rows = SearchGridLayout.Rows(total, columns);

                    Assert.GreaterOrEqual(rows * columns, total, $"{total} cells over {columns} columns");
                    Assert.Less((rows - 1) * columns, total, $"{total} cells over {columns} columns");
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Rows_DegenerateColumnCount_IsOnePerCell()
        {
            Assert.AreEqual(7, SearchGridLayout.Rows(7, 0));
            Assert.AreEqual(7, SearchGridLayout.Rows(7, -3));
        }
    }
}
