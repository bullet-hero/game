using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // THE TINT MEANS "STILL THE TEMPLATE'S", and it is drawn by three surfaces that used to decide
    // for themselves what that means. What is pinned here is the rule they now share, and above all
    // the direction of it: tinted while inherited, plain once overridden.
    //
    // A PREFAB INSIDE A PREFAB IS THE CASE WORTH TESTING, because it is the one where "the scope" is
    // not the level: a placement nested in a template materializes into that TEMPLATE's own Objects,
    // so every answer has to come from the scope actually being edited (ActiveObjectScope, which is
    // the template while Prefab Mode is up) rather than from level.Game.
    public class PrefabTintRulesTests
    {
        private static PrefabMaterializer Materializer()
            => new(new LevelStateBuilder(null, null, null, null),
                ScriptableObject.CreateInstance<ResourceSettings>());

        private static Level CreateLevel()
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;
            return level;
        }

        // A template holding one shape, registered in the level's resources so a placement can find it.
        private static Prefab CreateTemplate(Level level, string name)
        {
            var template = new Prefab
            {
                PrefabId = PrefabId.NewGuid(),
                ObjectIdCounter = 1,
                Root = { Span = new FrameSpan(FrameRules.MinFrame, 100) },
            };
            template.Root.Name = name;

            var inner = new ShapeObject
            {
                ObjectId = template.GetNextObjectId(),
                Name = $"{name}_inner",
                ParentObjectId = ObjectId.PrefabRoot,
                Span = new FrameSpan(FrameRules.MinFrame, 10),
            };
            template.Objects.Add(inner.ObjectId, inner);

            level.Resources.Prefabs.Add(template.PrefabId, template);
            return template;
        }

        // The placement goes into `host`, which is a TEMPLATE in every test below - that is the
        // nesting the fixture is about.
        private static PrefabObject Place(Level level, Prefab template, Prefab host)
        {
            var placement = new PrefabObject
            {
                ObjectId = host.GetNextObjectId(),
                PrefabId = template.PrefabId,
                Span = new FrameSpan(FrameRules.MinFrame, 20),
            };
            host.Objects.Add(placement.ObjectId, placement);

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, host, host, level, false, ref levelState);
            return placement;
        }

        private static ObjectId FirstMaterializedId(PrefabObject placement)
        {
            foreach (var outerId in placement.ObjectIds.Values) return outerId;
            return ObjectId.Null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectPrefabSourced_InsideATemplate_TagsTheNestedPlacementAndItsCopies()
        {
            var level = CreateLevel();
            var host = CreateTemplate(level, "host");
            var placement = Place(level, CreateTemplate(level, "nested"), host);
            var copyId = FirstMaterializedId(placement);

            var tagged = new HashSet<ObjectId>();
            PrefabTintRules.CollectPrefabSourced(host, tagged);

            Assert.IsTrue(tagged.Contains(placement.ObjectId), "the nested placement itself");
            Assert.IsTrue(tagged.Contains(copyId), "and everything it materialized into the template");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectPrefabSourced_LeavesTheTemplatesOwnContentAlone()
        {
            var level = CreateLevel();
            var host = CreateTemplate(level, "host");
            Place(level, CreateTemplate(level, "nested"), host);

            var tagged = new HashSet<ObjectId>();
            PrefabTintRules.CollectPrefabSourced(host, tagged);

            foreach (var obj in host.Objects.Values)
                if (obj.Name == "host_inner")
                    Assert.IsFalse(tagged.Contains(obj.ObjectId), "authored by hand, not by a template");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsTrackInherited_AMaterializedChildInsideATemplate_IsInheritedUntilOverridden()
        {
            var level = CreateLevel();
            var host = CreateTemplate(level, "host");
            var placement = Place(level, CreateTemplate(level, "nested"), host);
            var copyId = FirstMaterializedId(placement);
            var copy = host.Objects[copyId];

            Assert.IsTrue(PrefabTintRules.IsTrackInherited(host, copyId, copy, KeyTrack.Position));

            ModificationRecorder.Record(host, copyId, ModificationFields.Positions,
                null, out var owner, out _, out _);

            Assert.AreSame(placement, owner, "the nested placement is what owns the override");
            Assert.IsFalse(PrefabTintRules.IsTrackInherited(host, copyId, copy, KeyTrack.Position));
        }

        // THE CASE THAT WAS WRONG. A placement's own seven tracks are written from Prefab.Root on
        // every resync, so they ARE the template's - until the author drags or keyframes it, which
        // records an override. The view used to answer "it is a placement, therefore inherited" and
        // went on tinting a placement the author had taken over.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsTrackInherited_ANestedPlacementItself_DropsTheTintOnceOverridden()
        {
            var level = CreateLevel();
            var host = CreateTemplate(level, "host");
            var placement = Place(level, CreateTemplate(level, "nested"), host);

            Assert.IsTrue(PrefabTintRules.IsTrackInherited(host, placement.ObjectId, placement,
                KeyTrack.Position));

            ModificationRecorder.Record(host, placement.ObjectId,
                ModificationFields.Positions, null, out var owner, out _, out _);

            Assert.AreSame(placement, owner, "a placement overrides itself - it IS the root's copy");
            Assert.IsFalse(PrefabTintRules.IsTrackInherited(host, placement.ObjectId, placement,
                KeyTrack.Position));
        }

        // The root carries the template's own tracks and answers to nobody - there is no placement
        // above it inside its own scope, so nothing about it is inherited.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsTrackInherited_TheTemplateRoot_IsNotTinted()
        {
            var level = CreateLevel();
            var host = CreateTemplate(level, "host");

            Assert.IsFalse(PrefabTintRules.IsTrackInherited(host, ObjectId.PrefabRoot, host.Root,
                KeyTrack.Position));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsTrackInherited_AnAudioTrack_IsNeverTinted()
        {
            var level = CreateLevel();
            var host = CreateTemplate(level, "host");
            var placement = Place(level, CreateTemplate(level, "nested"), host);

            Assert.IsFalse(PrefabTintRules.IsTrackInherited(host, placement.ObjectId, placement,
                KeyTrack.Volume), "a Prefab scope holds no audio, and Volume addresses no field");
        }
    }
}
