using System.IO;
using System.Linq;
using BH.Services.Root.Utils;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Root.Tests
{
    /// <summary> That <see cref="DeferredRoots"/> takes a subtree out and puts it back where it was. </summary>
    public class DeferredRootsTests
    {
        private const string Deferred = "settings-screen";
        private const string RootPath = "UI Toolkit/UXML/Root.uxml";

        private static VisualElement Host(out VisualElement deferred)
        {
            var host = new VisualElement();
            host.Add(new VisualElement { name = "a" });
            host.Add(deferred = new VisualElement { name = Deferred });
            host.Add(new VisualElement { name = "b" });
            return host;
        }

        private static string[] Names(VisualElement host) => host.Children().Select(child => child.name).ToArray();

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Take_RemovesTheNamedElement()
        {
            var host = Host(out _);
            var roots = new DeferredRoots();

            roots.Take(host, new[] { Deferred });

            CollectionAssert.AreEqual(new[] { "a", "b" }, Names(host));
            Assert.AreEqual(1, roots.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Restore_PutsItBackAtItsIndex()
        {
            var host = Host(out var deferred);
            var roots = new DeferredRoots();

            roots.Take(host, new[] { Deferred });
            roots.Restore();

            CollectionAssert.AreEqual(new[] { "a", Deferred, "b" }, Names(host));
            Assert.AreSame(deferred, host[1]);
            Assert.AreEqual(0, roots.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Take_SkipsAMissingName()
        {
            var host = Host(out _);
            var roots = new DeferredRoots();

            roots.Take(host, new[] { "missing" });
            roots.Restore();

            CollectionAssert.AreEqual(new[] { "a", Deferred, "b" }, Names(host));
            Assert.AreEqual(0, roots.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Take_Again_ForgetsTheEarlierSet()
        {
            var first = Host(out _);
            var second = Host(out _);
            var roots = new DeferredRoots();

            roots.Take(first, new[] { Deferred });
            roots.Take(second, new[] { Deferred });
            roots.Restore();

            CollectionAssert.AreEqual(new[] { "a", Deferred, "b" }, Names(second));
            CollectionAssert.AreEqual(new[] { "a", "b" }, Names(first));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void DeferredUntilBuilt_NamesAnElementOfRootUxml()
        {
            var path = Path.Combine(Application.dataPath, RootPath);
            Assert.IsTrue(File.Exists(path), $"the root tree is not at '{path}'");

            var text = File.ReadAllText(path);
            foreach (var name in ScreenPanel.DeferredUntilBuilt)
                StringAssert.Contains($"name=\"{name}\"", text, $"Root.uxml has no element named '{name}'");
        }
    }
}
