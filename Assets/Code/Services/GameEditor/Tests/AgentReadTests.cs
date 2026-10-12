using System.Collections.Generic;
using BH.Core;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Agent.Read;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The read handlers over a level built in code, through the same JSON-in, JSON-out entry a client uses.
    public class AgentReadTests
    {
        private sealed class Fixture
        {
            public readonly GameData GameData = new();
            public readonly Level Level = new();
            public readonly AgentLevelReader Reader;

            public Fixture()
            {
                Level.Settings.Fps = 60;
                Level.Settings.FrameDuration = 600;
                GameData.SetLevel(Level);
                Reader = new AgentLevelReader(GameData, new EditorAgentSession(null, null, null));
            }

            public T Add<T>(int id, int parent, string name, int layer, int start, int duration) where T : RectObject, new()
            {
                var obj = new T
                {
                    ObjectId = new ObjectId(id),
                    ParentObjectId = new ObjectId(parent),
                    Name = name,
                    Layer = layer,
                    Span = new FrameSpan(start, duration),
                };

                Level.Game.Objects.Add(obj.ObjectId, obj);
                return obj;
            }

            public string Call(string method, string json) => Reader.CallJson(method, json);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Paging_ClampsOffsetAndLimit()
        {
            AgentPaging.Resolve(new BH.SDK.Agent.Messages.AgentPagedRequest { Offset = -4, Limit = 99999 },
                out var offset, out var limit);
            Assert.AreEqual(0, offset);
            Assert.AreEqual(AgentRules.MaxPageSize, limit);

            AgentPaging.Resolve(null, out offset, out limit);
            Assert.AreEqual(AgentRules.DefaultPageSize, limit);

            AgentPaging.Resolve(new BH.SDK.Agent.Messages.AgentPagedRequest { Limit = 0 }, out _, out limit);
            Assert.AreEqual(1, limit);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Outline_Pages_AndReportsTheTotalBeforeThePage()
        {
            var f = new Fixture();
            for (var id = 1; id <= 5; id++) f.Add<RectObject>(id, 0, "r" + id, 0, 1, 10);

            var json = f.Call(AgentProtocol.Methods.LevelOutline, "{\"offset\":1,\"limit\":2}");

            StringAssert.Contains("\"total\":5", json);
            StringAssert.Contains("\"offset\":1", json);
            StringAssert.Contains("#2 Rect", json);
            StringAssert.Contains("#3 Rect", json);
            StringAssert.DoesNotContain("#1 Rect", json);
            StringAssert.DoesNotContain("#4 Rect", json);
            StringAssert.Contains("\"scope\":\"level\"", json);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Outline_PrintsTheEffectiveLayer_TheOwnOne_AndTheAuthoredSpan()
        {
            var f = new Fixture();
            f.Add<RectObject>(1, 0, "root", 3, 100, 400);
            f.Add<ShapeObject>(2, 1, "boss-ring", 2, 120, 60);
            f.Add<RectObject>(3, 1, "late", 0, 600, 10);

            var json = f.Call(AgentProtocol.Methods.LevelOutline, "{}");

            StringAssert.Contains("#1 Rect \\\"root\\\" L3 f100+400 kids:2", json);
            StringAssert.Contains("  #2 Shape \\\"boss-ring\\\" L5(+2) f120+60 shape:Square", json);
            StringAssert.Contains("  #3 Rect \\\"late\\\" L3(+0) f600+10 [not playing]", json);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Outline_FiltersByTypeNameAndTime_AndLimitsDepth()
        {
            var f = new Fixture();
            f.Add<RectObject>(1, 0, "root", 0, 1, 600);
            f.Add<ShapeObject>(2, 1, "ring", 0, 100, 50);
            f.Add<ShapeObject>(3, 2, "deep", 0, 110, 10);

            var shapes = f.Call(AgentProtocol.Methods.LevelOutline, "{\"type\":\"shape\"}");
            StringAssert.Contains("\"total\":2", shapes);

            var named = f.Call(AgentProtocol.Methods.ObjectQuery, "{\"name\":\"DEE\"}");
            StringAssert.Contains("\"total\":1", named);
            StringAssert.Contains("#3 Shape", named);

            var late = f.Call(AgentProtocol.Methods.ObjectQuery, "{\"from\":155}");
            StringAssert.Contains("#1 Rect", late);
            StringAssert.DoesNotContain("#3 Shape", late);

            var shallow = f.Call(AgentProtocol.Methods.LevelOutline, "{\"depth\":2}");
            StringAssert.Contains("\"total\":2", shallow);

            var below = f.Call(AgentProtocol.Methods.ObjectQuery, "{\"parent\":2}");
            StringAssert.Contains("\"total\":1", below);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Keys_AreGlobalFrames_UnderAnOffsetParent_AndSummarisedTheSameWay()
        {
            var f = new Fixture();
            f.Add<RectObject>(1, 0, "parent", 0, 1, 600);
            var child = f.Add<RectObject>(7, 1, "child", 0, 100, 50);
            child.Positions.Add(new PosKey(new Vector2Value(3, 4), 11));
            child.Positions.Add(new PosKey(new Vector2Value(5, 6), 31));

            var keys = f.Call(AgentProtocol.Methods.KeysGet, "{\"id\":7,\"tracks\":[\"position\"]}");
            StringAssert.Contains("\"frame\":110", keys);
            StringAssert.Contains("\"frame\":130", keys);
            StringAssert.Contains("\"kind\":\"Vector2Value\"", keys);
            StringAssert.Contains("\"position\":2", keys);

            var window = f.Call(AgentProtocol.Methods.KeysGet, "{\"id\":7,\"tracks\":[\"position\"],\"from\":120}");
            StringAssert.Contains("\"frame\":130", window);
            StringAssert.DoesNotContain("\"frame\":110", window);

            var get = f.Call(AgentProtocol.Methods.ObjectGet, "{\"ids\":[7,99]}");
            StringAssert.Contains("\"first\":110", get);
            StringAssert.Contains("\"last\":130", get);
            StringAssert.Contains("\"missing\":[99]", get);
            StringAssert.Contains("\"effectiveLayer\":0", get);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BadRequests_AreInvalidParamsOrNotFound()
        {
            var f = new Fixture();
            f.Add<RectObject>(1, 0, "r", 0, 1, 10);

            Assert.AreEqual(AgentErrorCode.InvalidParams,
                Assert.Throws<AgentException>(() => f.Call(AgentProtocol.Methods.LevelOutline, "{\"type\":\"blob\"}")).Code);
            Assert.AreEqual(AgentErrorCode.NotFound,
                Assert.Throws<AgentException>(() => f.Call(AgentProtocol.Methods.KeysGet, "{\"id\":42}")).Code);
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                Assert.Throws<AgentException>(() => f.Call(AgentProtocol.Methods.KeysGet,
                    "{\"id\":1,\"tracks\":[\"uv\"]}")).Code);
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                Assert.Throws<AgentException>(() => f.Call(AgentProtocol.Methods.ResourcesList, "{\"kind\":\"x\"}")).Code);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShapesFind_FiltersTheCatalog_AndPages()
        {
            var f = new Fixture();

            var rings = f.Call(AgentProtocol.Methods.ShapesFind,
                "{\"form\":\"circle\",\"sector\":\"half\",\"thickness\":\"T8\"}");
            StringAssert.Contains("Circle_S2_T8", rings);
            StringAssert.Contains("\"total\":", rings);

            var page = f.Call(AgentProtocol.Methods.ShapesFind, "{\"limit\":3}");
            StringAssert.Contains("\"offset\":0", page);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResourcesAndEvents_ListWhatTheLevelHolds()
        {
            var f = new Fixture();
            f.Level.Game.Events.Markers.Add(new Marker { Frame = 50, Name = "drop" });

            var events = f.Call(AgentProtocol.Methods.EventsGet, "{\"kinds\":[\"markers\"]}");
            StringAssert.Contains("f50 \\\"drop\\\"", events);

            var resources = f.Call(AgentProtocol.Methods.ResourcesList, "{\"kind\":\"textures\"}");
            StringAssert.Contains("\"total\":0", resources);
        }

        // A Raw edit or a rule fix replaces Level.Game; a scope held from before would read (and write) the copy
        // the level no longer has.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheActiveScope_FollowsAReplacedGame()
        {
            var f = new Fixture();
            f.Add<ShapeObject>(1, 0, "old", 0, 1, 60);

            var replaced = f.Level.Game.Copy();
            replaced.Objects[new ObjectId(1)].Name = "new";
            f.Level.Game = replaced;

            Assert.AreSame(replaced, f.GameData.ActiveObjectScope);
            StringAssert.Contains("\\\"new\\\"", f.Call(AgentProtocol.Methods.LevelOutline, null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LevelKeys_ListATrack_WithTheFormItsValueTakes()
        {
            var f = new Fixture();

            var answer = f.Call(AgentProtocol.Methods.LevelKeysGet, "{\"owner\":\"camera\",\"tracks\":[\"zoom\"]}");

            StringAssert.Contains("\"zoom\":[]", answer);
            StringAssert.Contains("\"forms\":{\"zoom\":", answer);
            StringAssert.Contains("FloatValue", answer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LevelKeys_RefuseAnUnknownOwnerOrTrack_NamingTheChoices()
        {
            var f = new Fixture();

            var owner = Assert.Throws<AgentException>(() =>
                f.Call(AgentProtocol.Methods.LevelKeysGet, "{\"owner\":\"sky\"}"));
            StringAssert.Contains("camera", owner.Message);

            var track = Assert.Throws<AgentException>(() =>
                f.Call(AgentProtocol.Methods.LevelKeysGet, "{\"owner\":\"post\",\"tracks\":[\"fog\"]}"));
            StringAssert.Contains("bloom", track.Message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ShapesFind_ListsTheCatalog_WithNoLevelOpen()
        {
            var reader = new AgentLevelReader(new GameData(), new EditorAgentSession(null, null, null));

            StringAssert.Contains("Circle_S2_T8",
                reader.CallJson(AgentProtocol.Methods.ShapesFind, "{\"name\":\"Circle_S2_T8\"}"));
        }
    }
}
