using System.IO;
using BH.Core.Models;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.Root.Services;
using BH.Services.Shared;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // A builtin level has no DirectoryInfo, and the path from clicking its card to the scope swap
    // reads that field twice without the compiler seeing either: ResourceUtils.CreateContext takes
    // LevelDirectory.Name (reached from GameData.SetMeta, i.e. on the click itself) and
    // LevelsCache.Clear takes LevelDirectory.FullName (reached from LevelsView.HideImpl).
    //
    // The second one is guarded today only by IsNotValid() one line above it - and making a level
    // valid without a folder is exactly what removes that guard. So this fixture exists BEFORE the
    // change rather than after it: both failures are runtime NREs on a path with no other test.
    public class FolderlessLevelPathTests
    {
        private static LevelMetaInfo FolderlessMeta()
        {
            var meta = new LevelMeta
            {
                LevelId = LevelId.NewId(),
                LevelName = new StringValue { Value = "Volcano" },
            };
            return new LevelMetaInfo((DirectoryInfo)null, meta);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetMeta_LevelWithoutDirectory_DoesNotThrow()
        {
            var data = new GameData();
            Assert.DoesNotThrow(() => data.SetMeta(FolderlessMeta()));
        }

        // LevelsCache never touches its loader here: the list is empty, so nothing is unloaded.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_LevelWithoutDirectory_DoesNotThrow()
        {
            var cache = new LevelsCache(null);
            Assert.DoesNotThrow(() => cache.Clear(FolderlessMeta()));
        }
    }
}
