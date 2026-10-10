using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.Shared.Audio;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // Every role has an entry (Hover is deliberately Null) and every id is a shipped preset in 1..121.

    /// <summary> Every interface role names a clip the game actually ships, or says it plays none. </summary>
    public class UiSoundCatalogTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheCatalog_CoversEveryMember()
        {
            var members = Enum.GetValues(typeof(UiSound)).Length;

            Assert.AreEqual(members, UiSoundCatalog.All.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryAudibleRole_IsInsideTheShippedRange()
        {
            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
            {
                var entry = UiSoundCatalog.Resolve(sound);
                if (!entry.IsAudible) continue;

                Assert.GreaterOrEqual(entry.Id.value, UiSoundCatalog.MinPresetValue, $"{sound}");
                Assert.LessOrEqual(entry.Id.value, UiSoundCatalog.MaxPresetValue, $"{sound}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryGain_IsANormalizedLevel()
        {
            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
            {
                var gain = UiSoundCatalog.Resolve(sound).Gain;

                Assert.GreaterOrEqual(gain, 0f, $"{sound}");
                Assert.LessOrEqual(gain, 1f, $"{sound}");
            }
        }

        // HOVER IS THE ONE ROLE THAT SHIPS SILENT, and nothing raises it any more either - the
        // router stopped listening for the pointer. The entry stays as the record of that decision,
        // and as the answer for anything that asks the catalog directly.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Hover_PlaysNothing()
        {
            var entry = UiSoundCatalog.Resolve(UiSound.Hover);

            Assert.IsFalse(entry.IsAudible);
            Assert.AreEqual(AudioResourceId.NullValue, entry.Id.value);
            Assert.IsTrue(UiSoundCatalog.All.ContainsKey(UiSound.Hover), "the role must still exist");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryOtherRole_IsAudible()
        {
            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
            {
                if (sound == UiSound.Hover) continue;

                Assert.IsTrue(UiSoundCatalog.Resolve(sound).IsAudible, $"{sound} plays nothing");
            }
        }

        // TWO ROLES MAY SHARE A CLIP - Close and Confirm are the same glass - but they may not be
        // INDISTINGUISHABLE, or the interface says the same thing about two different outcomes and
        // the roles stop meaning anything. The gain is what separates them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoTwoAudibleRoles_SoundIdentical()
        {
            var seen = new Dictionary<(int, float), UiSound>();

            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
            {
                var entry = UiSoundCatalog.Resolve(sound);
                if (!entry.IsAudible) continue;

                var key = (entry.Id.value, entry.Gain);

                Assert.IsFalse(seen.ContainsKey(key),
                    $"{sound} is indistinguishable from {(seen.TryGetValue(key, out var other) ? other : default)}");

                seen[key] = sound;
            }
        }
    }
}