using System.Collections;
using System.IO;
using System.Text;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Content;
using BH.SDK.Services.LevelArchive;
using BH.Services.GameEditor.Services;
using BH.Services.Shared.Storage;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Services.GameEditor.Tests
{
    // CopyResourcesAsync keeps subfolders, so a packed ai/ lands where the context tools look for it.
    public class LevelArchiveImportAiTests
    {
        private const string Context = "# Brief\nA volcano.\n";

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Import_WithResources_PutsTheAiContextIntoTheNewLevel() => Import().ToCoroutine();

        private static async UniTask Import()
        {
            var store = new MemoryContentStore("level");
            store.Write(FileNames.LogoFileNamePng, new byte[] { 1, 2, 3 });
            store.Write("ai/" + FileNames.AiContextFile, Encoding.UTF8.GetBytes(Context));
            store.Write("ai/" + FileNames.AiManifestFile, Encoding.UTF8.GetBytes("{ \"format\": 1, \"share\": true }"));

            var serialization = new SerializationService();
            var plan = await LevelArchiveBuilder.BuildAsync(new Level(), new LevelMeta(), store);

            byte[] archive;
            using (var buffer = new MemoryStream())
            {
                await LevelArchiveWriter.WriteArchiveAsync(plan, store, buffer, serialization,
                    new LevelArchiveOptions { Format = ArchiveFormat.Zip }, null, default);
                archive = buffer.ToArray();
            }

            var content = await LevelArchiveReader.ReadAsync(new MemoryStream(archive, false), null, token: default);
            Assert.AreEqual(LevelArchiveOpenResult.Ok, content.Result);

            var meta = new LevelMeta { LevelId = LevelId.NewId() };
            var service = new LevelArchiveService(new FileSystemService(null), serialization, new FakeLocalizedText());
            var target = PathUtils.GetLevelDirectoryInfo(meta.LevelId);

            try
            {
                await service.CopyResourcesAsync(LevelImportOutcome.Read("test.zip", content), meta);

                var imported = Path.Combine(target.FullName, FileNames.AiDirectory, FileNames.AiContextFile);
                Assert.IsTrue(File.Exists(imported), "ai/CONTEXT.md keeps its folder");
                Assert.AreEqual(Context, File.ReadAllText(imported));
            }
            finally
            {
                target.Refresh();
                if (target.Exists) target.Delete(recursive: true);
            }
        }
    }
}
