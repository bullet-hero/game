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
    // ResourceUriType lost a member when AddressableKey was removed, and a level authored against a
    // build that had it decodes to a value this one does not know. That is a MISSING RESOURCE, not
    // an exception thrown across a loading screen - ResourceKey.UriType is checked by a rule that
    // reports rather than refuses, so authored data alone reaches the default branch.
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