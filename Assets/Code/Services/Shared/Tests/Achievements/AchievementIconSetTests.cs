using System.Linq;
using BH.Services.Editor.Achievements;
using BH.Services.Shared.Achievements;
using NUnit.Framework;
using UnityEditor;

namespace BH.Services.Shared.Tests.Achievements
{
    public class AchievementIconSetTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheIconSet_MatchesTheCatalogOneToOne()
        {
            var set = AssetDatabase.LoadAssetAtPath<AchievementIconSet>(AchievementIconSetFiller.AssetPath);
            Assert.IsNotNull(set, $"No icon set at {AchievementIconSetFiller.AssetPath}.");

            var catalog = AchievementCatalog.All.Select(d => d.Id).OrderBy(id => id).ToList();
            var entries = set.Entries.Select(e => e.Id).OrderBy(id => id).ToList();

            CollectionAssert.AreEqual(catalog, entries, "Run Tools/Achievements/Fill Icon Set.");
            foreach (var entry in set.Entries) Assert.IsNotNull(entry.Icon, $"{entry.Id} has no sprite.");
            Assert.IsNotNull(set.Hidden, "The secret icon is not set.");
        }
    }
}
