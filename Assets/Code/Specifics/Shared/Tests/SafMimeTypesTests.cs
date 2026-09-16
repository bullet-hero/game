using BH.Specifics.Shared.Storage;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    // The table exists so a document provider does not rename what it creates - `level.json.txt` is
    // what an unlucky MIME type produces, and a level folder's file names are content this project
    // promises other tools can read. So the two cases that matter are "a known extension keeps its
    // own type" and "an unknown one lands on the type providers leave alone".

    [TestFixture]
    public class SafMimeTypesTests
    {
        [TestCase("level.json", "application/json")]
        [TestCase("logo.PNG", "image/png")]
        [TestCase("song.ogg", "audio/ogg")]
        [TestCase("font.ttf", "font/ttf")]
        [TestCase("archive.tar.gz", "application/gzip")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForFileName_KnownExtension(string fileName, string expected)
            => Assert.That(SafMimeTypes.ForFileName(fileName), Is.EqualTo(expected));

        [TestCase("level.blob")]
        [TestCase("level.qqq")]
        [TestCase("noextension")]
        [TestCase("trailing.")]
        [TestCase("")]
        [TestCase(null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForFileName_UnknownOrAbsent_IsTheFallback(string fileName)
            => Assert.That(SafMimeTypes.ForFileName(fileName), Is.EqualTo(SafMimeTypes.Fallback));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForExtension_TakesADotOrNot()
        {
            Assert.That(SafMimeTypes.ForExtension(".png"), Is.EqualTo("image/png"));
            Assert.That(SafMimeTypes.ForExtension("png"), Is.EqualTo("image/png"));
        }

        // `FileSystemService.OpenFile` takes "png,jpg,jpeg", and jpg and jpeg are one MIME type - a
        // picker handed the same type twice offers a duplicate row.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForExtensionsCsv_Dedupes()
        {
            var types = SafMimeTypes.ForExtensionsCsv("png,jpg,jpeg");
            Assert.That(types, Is.EqualTo(new[] { "image/png", "image/jpeg" }));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        [TestCase(",,")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForExtensionsCsv_NothingToFilterBy_OffersEverything(string csv)
            => Assert.That(SafMimeTypes.ForExtensionsCsv(csv), Is.EqualTo(new[] { "*/*" }));
    }
}
