using BH.Core.Models.Groups;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // LevelState is a STRUCT held by value on GameData, so a session that never loads a level still
    // holds one with every field at its default - and LevelState.Dispose runs unconditionally when
    // the scope is torn down. The unmanaged groups survive that on their own; the two MANAGED ones
    // hold a Dictionary, which is null until a constructor runs.
    //
    // This shipped as two real crashes, both NullReferenceException, both on a first launch where the
    // stored language differed from the device's own - that is what makes the session's FIRST
    // LocalizationService.Apply return true, inside RootEntryPoint.LoadSettings, long before any
    // level exists:
    //   TextsGroup.RefreshLanguage, reached from SettingsApplier.UpdateLanguage
    //   TextsGroup.Clear, reached from LevelState.Dispose on leaving Play mode
    // and CurvesGroup was next in the same Dispose, one line below, with the identical shape.
    //
    // Only the members reached WITHOUT a loaded level are null-tolerant. Everything else here is
    // reached through a level that exists, and making all of it silently no-op would hide real bugs.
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
