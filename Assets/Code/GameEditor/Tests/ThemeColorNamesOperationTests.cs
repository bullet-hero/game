using System.Collections.Generic;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GameEditor.Operations.Resources;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // Slot names ride in the SAME operation as the palette's colours, deliberately: naming a slot is
    // part of editing the theme, and a separate operation would put two entries in the history for
    // one save of one modal. What that buys has to be checked on the Undo side - a member the
    // operation writes but never caches is one the author cannot take back, and nothing above it
    // would report that: the level still loads, the names are simply wrong.
    //
    // The other half is the empty case. An unnamed palette has to reach the model as NULL rather
    // than as 64 empty strings, because null is the only state the writer skips - that is what keeps
    // naming free for every level that never uses it.

    /// <summary> OpLevelUpdateThemeResource over ThemeData.ColorNames: written, undone, and absent
    /// when nothing was named. </summary>
    [TestFixture]
    public class ThemeColorNamesOperationTests
    {
        private static List<string> Names(params (int index, string name)[] named)
        {
            var names = new List<string>(ValueRules.ThemeCount);
            for (var i = 0; i < ValueRules.ThemeCount; i++) names.Add(string.Empty);
            foreach (var (index, name) in named) names[index] = name;
            return names;
        }

        private static Level LevelWithTheme(out ThemeId themeId, List<string> colorNames = null)
        {
            var level = new Level();
            themeId = ThemeId.NewGuid();

            var matrix = new Color4Value[ValueRules.ThemeCount];
            for (var i = 0; i < matrix.Length; i++) matrix[i] = Color4Value.white;
            level.Resources.Themes.Add(themeId, new ThemeData(themeId, "Theme", matrix, colorNames));

            return level;
        }

        // The operation writes into Themes.Matrices, so the native half has to be real - an
        // uncreated NativeHashMap throws rather than reporting anything useful.
        private static LevelState StateFor(Level level)
        {
            var state = default(LevelState);
            state.Themes = new ThemesGroup(level.Resources.Themes.Count + 1, 1);
            foreach (var theme in level.Resources.Themes.Values)
                state.Themes.Matrices.Add(theme.ThemeId, new ThemeMatrix(theme));
            return state;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_WritesTheSlotNames()
        {
            var level = LevelWithTheme(out var themeId);
            var state = StateFor(level);
            try
            {
                var operation = new OpLevelUpdateThemeResource();
                operation.Init(themeId, "Theme", level.Resources.Themes[themeId].Matrix,
                    Names((0, "fallback"), (2, "background")));

                operation.Redo(level, null, ref state);

                var names = level.Resources.Themes[themeId].ColorNames;
                Assert.IsNotNull(names);
                Assert.AreEqual(ValueRules.ThemeCount, names.Count);
                Assert.AreEqual("fallback", names[0]);
                Assert.AreEqual("background", names[2]);
            }
            finally { state.Themes.Dispose(); }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_PutsTheOldSlotNamesBack()
        {
            var level = LevelWithTheme(out var themeId, Names((0, "before")));
            var state = StateFor(level);
            try
            {
                var operation = new OpLevelUpdateThemeResource();
                operation.Init(themeId, "Theme", level.Resources.Themes[themeId].Matrix,
                    Names((0, "after")));

                operation.Redo(level, null, ref state);
                Assert.AreEqual("after", level.Resources.Themes[themeId].ColorNames[0]);

                operation.Undo(level, null, ref state);
                Assert.AreEqual("before", level.Resources.Themes[themeId].ColorNames[0]);
            }
            finally { state.Themes.Dispose(); }
        }

        /// <summary> Clearing the last name must reach the model as null, not as 64 empty strings -
        /// otherwise an unnamed palette starts costing bytes it never did before. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_NullSlotNames_LeavesThePaletteUnnamed()
        {
            var level = LevelWithTheme(out var themeId, Names((0, "before")));
            var state = StateFor(level);
            try
            {
                var operation = new OpLevelUpdateThemeResource();
                operation.Init(themeId, "Theme", level.Resources.Themes[themeId].Matrix, null);

                operation.Redo(level, null, ref state);
                Assert.IsNull(level.Resources.Themes[themeId].ColorNames);

                operation.Undo(level, null, ref state);
                Assert.AreEqual("before", level.Resources.Themes[themeId].ColorNames[0]);
            }
            finally { state.Themes.Dispose(); }
        }
    }
}
