using BH.Core.Models.Groups;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // LevelState is a struct on GameData, so Dispose and RefreshLanguage run on default groups with no level:
    // the two MANAGED groups (TextsGroup, CurvesGroup) hold a null Dictionary until constructed. Only members
    // reached WITHOUT a level are null-tolerant; making all of it no-op would hide real bugs.
    public class ManagedGroupDefaultStateTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TextsGroup_Default_RefreshesAndClearsWithoutThrowing()
        {
            var group = default(TextsGroup);

            Assert.DoesNotThrow(() => group.RefreshLanguage());
            Assert.DoesNotThrow(() => group.Clear());
            Assert.DoesNotThrow(() => group.Dispose());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CurvesGroup_Default_ClearsWithoutThrowing()
        {
            var group = default(CurvesGroup);

            Assert.DoesNotThrow(() => group.Clear());
            Assert.DoesNotThrow(() => group.Dispose());
        }

        // The whole teardown path, in the order LevelState.Dispose runs it - which is what actually
        // broke, since fixing one group only moved the crash to the one disposed after it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ANeverLoadedLevelState_DisposesWithoutThrowing()
        {
            var state = default(LevelState);

            Assert.DoesNotThrow(() => state.Dispose());
        }
    }
}
