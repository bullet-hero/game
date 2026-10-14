using System.IO;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Validations;
using BH.Services.Editor.AvatarKit;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> The shipped presets: present, drawable, classic first, and packed from exactly the preset
    /// table - a table edit with no re-pack fails here. </summary>
    public class AvatarSkinPackTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ThePresets_MatchTheTableAndAreDrawable()
        {
            Assert.IsTrue(File.Exists(AvatarKitMenu.PresetsPath), "run Tools/Avatar Kit/Pack Presets");

            var pack = new SerializationService().DeserializeEnvelope<AvatarSkinPack>(
                File.ReadAllBytes(AvatarKitMenu.PresetsPath), SerializationType.Blob);

            Assert.IsNotNull(pack);
            var expected = AvatarKitMenu.BuildPack(out _);
            Assert.AreEqual(expected.Skins.Count, pack.Skins.Count,
                "the table and the pack disagree - run Tools/Avatar Kit/Pack Presets");
            Assert.AreEqual(AvatarSkinId.Classic, pack.Skins[0].Id, "the classic skin comes first");
            for (var i = 0; i < pack.Skins.Count; i++)
            {
                CollectionAssert.IsEmpty(AvatarSkinValidation.Validate(pack.Skins[i]), $"preset {i}");
                Assert.IsTrue(pack.Skins[i].Id.IsBuiltin(), $"preset {i}: a preset id is never a file's");
                Assert.AreEqual(expected.Skins[i], pack.Skins[i], $"preset {i}: re-pack the presets");
            }
        }
    }
}
