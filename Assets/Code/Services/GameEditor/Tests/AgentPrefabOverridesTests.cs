using BH.SDK.Models.Values;
using BH.SDK.Models.Keyframes;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentPrefabOverridesTests
    {
        private static Prefab HostWithPlacement(out PrefabObject placement)
        {
            var host = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 10 };
            placement = new PrefabObject { ObjectId = new ObjectId(1), PrefabId = PrefabId.NewGuid() };

            var root = new ModificationKey(ObjectId.PrefabRoot, ModificationFields.Name);
            placement.Modifications[root] = new Modification(root, "boss");

            var inner = new ModificationKey(new ObjectId(5), ModificationFields.Layer);
            placement.Modifications[inner] = new Modification(inner, 7);
            placement.ObjectIds[new ObjectId(5)] = new ObjectId(2);

            host.Objects.Add(placement.ObjectId, placement);
            host.Objects.Add(new ObjectId(2), new RectObject { ObjectId = new ObjectId(2) });
            host.Objects.Add(new ObjectId(3), new RectObject { ObjectId = new ObjectId(3) });
            return host;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForAPlacement_ListsEveryOverride_NamingTheField()
        {
            var host = HostWithPlacement(out var placement);

            Assert.IsTrue(AgentOverrideLines.TryBuild(host, placement.ObjectId, out var lines, out _));

            Assert.AreEqual(2, lines.Count);
            Assert.Contains("root Name = \"boss\"", lines);
            Assert.Contains("#5 (copy #2) Layer = 7", lines);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForAMaterializedCopy_ListsOnlyItsOwn()
        {
            var host = HostWithPlacement(out _);

            Assert.IsTrue(AgentOverrideLines.TryBuild(host, new ObjectId(2), out var lines, out _));

            Assert.AreEqual(new[] { "#5 (copy #2) Layer = 7" }, lines.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForAnOrdinaryObjectOrAMissingOne_Explains()
        {
            var host = HostWithPlacement(out _);

            Assert.IsFalse(AgentOverrideLines.TryBuild(host, new ObjectId(3), out _, out var plain));
            StringAssert.Contains("neither a prefab placement", plain);

            Assert.IsFalse(AgentOverrideLines.TryBuild(host, new ObjectId(99), out _, out var missing));
            StringAssert.Contains("#99", missing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheScope_IsTheLevelUntilATemplateIsActive_ThenNamesIt()
        {
            var gameData = new GameData();
            Assert.AreEqual("level", AgentScope.Of(gameData));

            var template = new Prefab { PrefabId = PrefabId.NewGuid() };
            gameData.SetActiveScope(template);
            Assert.AreEqual("prefab:" + template.PrefabId.value, AgentScope.Of(gameData));

            gameData.ResetActiveScope();
            Assert.AreEqual("level", AgentScope.Of(gameData));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AKeyframeOverride_ReadsLikeKeysGet_WithItsLocalFrame()
        {
            var host = HostWithPlacement(out var placement);
            var key = new ModificationKey(ObjectId.PrefabRoot, ModificationFields.Positions);
            var keys = new List<PosKey> { new(new Vector2Value(-4f, 2f), 1) };
            placement.Modifications[key] = new Modification(key, keys);

            Assert.IsTrue(AgentOverrideLines.TryBuild(host, placement.ObjectId, out var lines, out _));

            var line = lines.Find(l => l.StartsWith("root Positions"));
            StringAssert.Contains("\"localFrame\":1", line);
            StringAssert.Contains("Vector2Value", line);
        }
    }
}
