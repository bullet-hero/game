using BH.SDK.Models.Clipboard;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // ClipboardService itself is out of reach in EditMode (it takes a KeybindingsService, which
    // resolves InputSystem.actions in its field initializers - same limitation
    // MultiSelectModeServiceTests documents), so its routing table lives here instead.
    public class ClipboardDomainPolicyTests
    {
        [Test]
        [TestCase(BottomPanelTab.Level, ClipboardDomain.Objects)]
        [TestCase(BottomPanelTab.Local, ClipboardDomain.LocalKeys)]
        [TestCase(BottomPanelTab.Audio, ClipboardDomain.AudioTracks)]
        [TestCase(BottomPanelTab.Events, ClipboardDomain.EventKeys)]
        [TestCase(BottomPanelTab.Prefab, ClipboardDomain.PrefabObjects)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_MapsEveryTabToItsOwnDomain(BottomPanelTab tab, ClipboardDomain expected)
        {
            Assert.AreEqual(expected, ClipboardDomainPolicy.Resolve(tab));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContentOf_LocalKeys_CoversBothObjectAndAudioKeys()
        {
            // One timeline, two shapes of track - LocalTimelineView binds either an object or an
            // audio track, so a buffer filled from it can hold either.
            var content = ClipboardDomainPolicy.ContentOf(ClipboardDomain.LocalKeys);

            Assert.IsTrue((content & ClipboardContent.ObjectKeys) != 0);
            Assert.IsTrue((content & ClipboardContent.AudioKeys) != 0);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HasContent_IsPerDomain_NotPerBuffer()
        {
            var data = new ClipboardData { Content = ClipboardContent.Objects };

            Assert.IsTrue(ClipboardDomainPolicy.HasContent(data, ClipboardDomain.Objects));
            Assert.IsFalse(ClipboardDomainPolicy.HasContent(data, ClipboardDomain.AudioTracks));
            Assert.IsFalse(ClipboardDomainPolicy.HasContent(data, ClipboardDomain.LocalKeys));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HasContent_NullBuffer_IsFalse()
        {
            Assert.IsFalse(ClipboardDomainPolicy.HasContent(null, ClipboardDomain.Objects));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CountOf_CountsWhatIsActuallyThere()
        {
            var data = new ClipboardData();
            data.Objects.Add(new ObjectId(1), new RectObject { ObjectId = new ObjectId(1) });
            data.Objects.Add(new ObjectId(2), new RectObject { ObjectId = new ObjectId(2) });

            Assert.AreEqual(2, ClipboardDomainPolicy.CountOf(data, ClipboardDomain.Objects));
            Assert.AreEqual(0, ClipboardDomainPolicy.CountOf(data, ClipboardDomain.PrefabObjects));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CountOf_LocalKeys_CountsKeyframesNotCarriers()
        {
            var carrier = new RectObject { ObjectId = new ObjectId(1) };
            carrier.Positions.Add(new PosKey());
            carrier.Positions.Add(new PosKey());
            carrier.Rotations.Add(new AngleKey());

            var data = new ClipboardData();
            data.KeyObjects.Add(carrier.ObjectId, carrier);

            Assert.AreEqual(3, ClipboardDomainPolicy.CountOf(data, ClipboardDomain.LocalKeys));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Describe_EmptyBuffer_ReadsEmpty()
        {
            Assert.AreEqual("empty",
                ClipboardDomainPolicy.Describe(new ClipboardData(), ClipboardDomain.Objects));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Describe_SingularAndPlural()
        {
            var data = new ClipboardData();
            data.Objects.Add(new ObjectId(1), new RectObject { ObjectId = new ObjectId(1) });
            Assert.AreEqual("1 object", ClipboardDomainPolicy.Describe(data, ClipboardDomain.Objects));

            data.Objects.Add(new ObjectId(2), new RectObject { ObjectId = new ObjectId(2) });
            Assert.AreEqual("2 objects", ClipboardDomainPolicy.Describe(data, ClipboardDomain.Objects));
        }
    }
}
