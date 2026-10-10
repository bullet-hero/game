using System.Collections;
using BH.Core.Models.Primitives;
using BH.Core.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // A uri type this build lacks (AddressableKey was removed) is a MISSING RESOURCE, not an exception.
    public class ResourceManagerUnknownUriTypeTests
    {
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator Load_UnknownUriType_ReturnsNullWithoutThrowing()
            => UnknownUriType().ToCoroutine();

        private async UniTask UnknownUriType()
        {
            var settings = ScriptableObject.CreateInstance<ResourceSettings>();
            using var manager = new ResourceManager(settings, new GeneralSettings());

            var id = await manager.Load("logo.png", (ResourceUriType)9, ResourceType.Texture);

            Assert.AreEqual(ResourceId.Null, id);

            Object.DestroyImmediate(settings);
        }
    }
}