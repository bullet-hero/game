using BH.Services.Root.Services;
using BH.Shared.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Tests
{
    // THE CAMERA MUST COME BACK. A cover that turns the world camera off and then fails to turn it on
    // again leaves the game rendering a frozen frame forever with nothing logged, so every path out of
    // a cover is pinned here - a hide, a detach, a dispose - alongside the one presenter rule: exactly
    // one camera may composite the UI, so this service's own presenter stands aside while the game's
    // is presenting a level frame.

    public class WorldCoverServiceTests
    {
        private const string PresenterName = "BH World Cover Presenter";

        private GameObject _cameraHost;
        private Camera _camera;
        private VisualElement _root;
        private VisualElement _host;
        private VisualElement _cover;
        private WorldCoverService _service;
        private RenderTexture _levelFrameBefore;

        [SetUp]
        public void SetUp()
        {
            _levelFrameBefore = OverlayUICompositeFeature.LevelFrame;
            OverlayUICompositeFeature.LevelFrame = null;

            _cameraHost = new GameObject("World Cover Test Camera");
            _camera = _cameraHost.AddComponent<Camera>();

            // root > host > cover: the cover sits a level down, the way a screen's windows do.
            _root = new VisualElement();
            _host = new VisualElement();
            _cover = new VisualElement();
            _cover.AddToClassList(WorldCoverService.CoversWorldClass);
            _root.Add(_host);
            _host.Add(_cover);

            _service = new WorldCoverService(_camera, () => _root);
        }

        [TearDown]
        public void TearDown()
        {
            _service.Dispose();
            Object.DestroyImmediate(_cameraHost);
            OverlayUICompositeFeature.LevelFrame = _levelFrameBefore;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DisplayedCover_DisablesTheCamera_AndHidingItRestoresIt()
        {
            _service.Tick();
            Assert.IsFalse(_camera.enabled, "a displayed cover left the world camera on");

            _cover.style.display = DisplayStyle.None;
            _service.Tick();
            Assert.IsTrue(_camera.enabled, "hiding the cover did not bring the camera back");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CoverUnderAHiddenParent_DoesNotCover()
        {
            _host.style.display = DisplayStyle.None;

            _service.Tick();

            Assert.IsTrue(_camera.enabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DetachedCover_RestoresTheCamera()
        {
            // What a view that detaches when hidden looks like: still display: flex, out of the tree.
            _service.Tick();
            _cover.RemoveFromHierarchy();

            _service.Tick();

            Assert.IsTrue(_camera.enabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ElementWithoutTheClass_LeavesTheCameraOn()
        {
            _cover.RemoveFromClassList(WorldCoverService.CoversWorldClass);

            _service.Tick();

            Assert.IsTrue(_camera.enabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CoverAddedLater_IsFoundOnlyAfterInvalidate()
        {
            _cover.RemoveFromClassList(WorldCoverService.CoversWorldClass);
            _service.Tick();

            var later = new VisualElement();
            later.AddToClassList(WorldCoverService.CoversWorldClass);
            _root.Add(later);

            _service.Tick();
            Assert.IsTrue(_camera.enabled, "the candidate set was rebuilt without an Invalidate");

            _service.Invalidate();
            _service.Tick();
            Assert.IsFalse(_camera.enabled, "Invalidate did not pick up the new cover");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DisposeWhileCovered_RestoresTheCamera()
        {
            _service.Tick();

            _service.Dispose();

            Assert.IsTrue(_camera.enabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Covered_WithNoLevelFrame_PresentsTheUiThroughItsOwnCamera()
        {
            _service.Tick();

            Assert.AreEqual(1, CountEnabledPresenters(), "nothing is left to present the UI");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Covered_WhileTheGamePresentsALevelFrame_AddsNoSecondPresenter()
        {
            var frame = new RenderTexture(4, 4, 0);
            try
            {
                OverlayUICompositeFeature.LevelFrame = frame;

                _service.Tick();

                Assert.IsFalse(_camera.enabled);
                Assert.AreEqual(0, CountEnabledPresenters(), "the UI would be composited twice");
            }
            finally
            {
                OverlayUICompositeFeature.LevelFrame = null;
                Object.DestroyImmediate(frame);
            }
        }

        private static int CountEnabledPresenters()
        {
            // FindObjectsOfTypeAll, because the presenter is HideAndDontSave like the game's own.
            var count = 0;
            foreach (var camera in Resources.FindObjectsOfTypeAll<Camera>())
                if (camera.enabled && camera.name == PresenterName)
                    count++;
            return count;
        }
    }
}