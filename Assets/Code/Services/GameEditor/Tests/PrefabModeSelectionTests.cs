using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using NUnit.Framework;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SelectionService is SCOPE-RELATIVE: SelectedIds holds ids of GameData.ActiveObjectScope, which
    /// is the level outside Prefab Mode and the open template inside it. It used to be a no-op inside
    /// a template, which is what made multi-selection impossible there - the guard moved to the
    /// consumers that resolve a selected id against LevelState/LevelFrameState rather than
    /// disappearing, since an ObjectId is unique only within its own scope.
    ///
    /// Everything here is constructed with nulls for the dependencies a test cannot build
    /// (LevelPlayer, PlayerService, LevelEditor, EditorInputCameraView - see
    /// MultiSelectModeServiceTests for the same pattern and its reason) and Initialize is never
    /// called, since that is where those are subscribed. What is left reachable is exactly the part
    /// this change is about.
    /// </summary>
    [TestFixture]
    public class PrefabModeSelectionTests
    {
        private static SelectionService Service(GameData gameData)
        {
            var resources = ScriptableObject.CreateInstance<ResourceSettings>();
            return new SelectionService(null, null, null, gameData, resources, null, null);
        }

        // The scope is repointed the way PrefabModeService repoints it - SetActiveScope is the whole
        // of "Prefab Mode is active" as far as anything reading GameData is concerned.
        private static GameData PrefabScope(params ObjectId[] objectIds)
        {
            var prefab = new Prefab
            {
                PrefabId = PrefabId.NewGuid(),
                Root = new RectObject { ObjectId = ObjectId.PrefabRoot, Name = "root" },
            };
            foreach (var objectId in objectIds)
                prefab.Objects[objectId] = new RectObject { ObjectId = objectId };

            var gameData = new GameData();
            gameData.SetActiveScope(prefab);
            return gameData;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Select_InPrefabScope_AddsToSelection()
        {
            var gameData = PrefabScope(new ObjectId(1), new ObjectId(2));
            var selection = Service(gameData);

            selection.Select(new ObjectId(1));
            selection.Select(new ObjectId(2));

            Assert.AreEqual(2, selection.SelectedCount);
            Assert.IsTrue(selection.IsSelected(new ObjectId(1)));
            Assert.IsTrue(selection.IsSelected(new ObjectId(2)));

            selection.Dispose();
        }

        // The half that makes a ctrl-click work at all - it was guarded out alongside Select.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToggleSelect_InPrefabScope_AddsThenRemoves()
        {
            var gameData = PrefabScope(new ObjectId(1));
            var selection = Service(gameData);

            selection.ToggleSelect(new ObjectId(1));
            Assert.AreEqual(1, selection.SelectedCount);

            selection.ToggleSelect(new ObjectId(1));
            Assert.AreEqual(0, selection.SelectedCount);

            selection.Dispose();
        }

        // THE REGRESSION THIS FIXTURE EXISTS TO HOLD DOWN. ObjectId.PrefabRoot is -3, so IsValid()
        // - "an id the level can mint" - answers false for it, and the plain IsValid() guard Select
        // used to carry dropped every attempt to select the template's root: the Prefab timeline's
        // root row, the inspector's "select the root" button, arrow navigation and
        // PrefabModeService.OpenAndHighlight all called Select and nothing happened.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Select_TheTemplateRoot_AddsToSelection()
        {
            var gameData = PrefabScope(new ObjectId(1));
            var selection = Service(gameData);

            selection.Select(ObjectId.PrefabRoot);

            Assert.AreEqual(1, selection.SelectedCount);
            Assert.IsTrue(selection.IsSelected(ObjectId.PrefabRoot));

            selection.Dispose();
        }

        // The other half of the same guard - a ctrl-click on an already selected root, and the
        // filtered removal DeleteSelectionService/ClipboardService make.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Deselect_TheTemplateRoot_RemovesIt()
        {
            var gameData = PrefabScope(new ObjectId(1));
            var selection = Service(gameData);

            selection.Select(ObjectId.PrefabRoot);
            selection.Deselect(ObjectId.PrefabRoot);

            Assert.AreEqual(0, selection.SelectedCount);

            selection.Dispose();
        }

        // What the widened guard must still refuse. Camera and LocalPlayer are level-runtime objects
        // with no authored content behind them, the inframe ids are further out still, and Null is
        // not an address at all - letting any of them in would put a row nothing can resolve into
        // every panel that splits the selection against a scope.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Select_TheReservedLevelIds_StaysRefused()
        {
            var gameData = PrefabScope(new ObjectId(1));
            var selection = Service(gameData);

            selection.Select(ObjectId.Null);
            selection.Select(ObjectId.Camera);
            selection.Select(ObjectId.LocalPlayer);
            selection.Select(ObjectId.MaxInframe);

            Assert.AreEqual(0, selection.SelectedCount);

            selection.Dispose();
        }

        // The root is selectable by click but is not content: a template without one materializes
        // onto nothing, so a Select All that handed Delete the root of the thing being edited would
        // be a trap rather than a shortcut.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SelectAll_InPrefabScope_TakesEveryObjectExceptTheRoot()
        {
            var gameData = PrefabScope(new ObjectId(1), new ObjectId(2), new ObjectId(3));
            var selection = Service(gameData);

            selection.SelectAll();

            Assert.AreEqual(3, selection.SelectedCount);
            Assert.IsFalse(selection.IsSelected(ObjectId.PrefabRoot));

            selection.Dispose();
        }

        // THE ONE GUARD LEFT, and it is not about isolation: a world click resolves against
        // LevelFrameState through PickAll, which answers with LEVEL ids, and a template has no
        // standalone materialization in the viewport to pick from. It returns before touching the
        // player at all, which is why this is callable here with a null one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Process_InPrefabScope_StillDoesNothing()
        {
            var gameData = PrefabScope(new ObjectId(1));
            var selection = Service(gameData);
            selection.Select(new ObjectId(1));

            selection.Process(default);

            Assert.AreEqual(1, selection.SelectedCount);

            selection.Dispose();
        }

        // WHAT KEEPS THE TWO SCOPES FROM MIXING. PrefabModeService.Enter/PopTo call this on every
        // transition, and it is deliberately the one operation with no scope guard on it - an id
        // selected in one scope is meaningless in another, so clearing must always be possible.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DeselectAll_ClearsWhateverScopeIsActive()
        {
            var gameData = PrefabScope(new ObjectId(1), new ObjectId(2));
            var selection = Service(gameData);

            selection.SelectAll();
            Assert.AreEqual(2, selection.SelectedCount);

            selection.DeselectAll();
            Assert.AreEqual(0, selection.SelectedCount);

            selection.Dispose();
        }

        // OnChanged fires once per real mutation, which is what PrefabTimelineView reports the
        // frame's remembered selection off - a sweep that fired per id would record it N times.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SelectAll_InPrefabScope_FiresOnChangedOnce()
        {
            var gameData = PrefabScope(new ObjectId(1), new ObjectId(2), new ObjectId(3));
            var selection = Service(gameData);

            var changes = 0;
            using (selection.OnChanged.Subscribe(_ => changes++))
            {
                selection.SelectAll();
            }

            Assert.AreEqual(1, changes);

            selection.Dispose();
        }

        // What the inspector leans on now that it has no prefab-specific bind path: Rebind splits
        // the selection against ActiveObjectScope, and the template's root is a FIELD rather than an
        // entry in Objects, so it resolves only because Split goes through TryGetObject.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SelectionBuckets_ResolveTheTemplateRootAndItsObjectsTogether()
        {
            var gameData = PrefabScope(new ObjectId(1));

            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();
            SelectionBuckets.Split(gameData.ActiveObjectScope,
                new[] { ObjectId.PrefabRoot, new ObjectId(1) }, all, byType);

            Assert.AreEqual(2, all.Count);
            Assert.IsTrue(all.Exists(o => o.ObjectId == ObjectId.PrefabRoot));
            Assert.IsTrue(all.Exists(o => o.ObjectId == new ObjectId(1)));
        }

        // The level branch of Select All sweeps the frame's instances, and a frame also holds the
        // camera, the local player and every inframe object - effect particles and the selection
        // border's own dashes among them. Selecting those threw in InframeSelectionService.
        [TestCase(-1, false, TestName = "SelectAll_SkipsTheCamera")]
        [TestCase(-2, false, TestName = "SelectAll_SkipsTheLocalPlayer")]
        [TestCase(-3, false, TestName = "SelectAll_SkipsThePrefabRoot")]
        [TestCase(-4, false, TestName = "SelectAll_SkipsAnInframeObject")]
        [TestCase(-5000, false, TestName = "SelectAll_SkipsADeepInframeObject")]
        [TestCase(0, false, TestName = "SelectAll_SkipsNull")]
        [TestCase(1, true, TestName = "SelectAll_TakesTheFirstLevelObject")]
        [TestCase(42, true, TestName = "SelectAll_TakesALevelObject")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectAll_SweepsAuthoredObjectsOnly(int value, bool swept)
        {
            Assert.AreEqual(swept, SelectionService.IsSweptBySelectAll(new ObjectId(value)));
        }
    }
}