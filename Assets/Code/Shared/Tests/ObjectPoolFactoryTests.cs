using System.Collections.Generic;
using BH.Shared.Utils;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace BH.Shared.Tests
{
    public class ObjectPoolFactoryTests
    {
        private class Poolable
        {
        }

        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                if (go) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private T TrackPrefab<T>() where T : Component
        {
            var go = new GameObject("Prefab");
            _spawned.Add(go);
            // Every GameObject already has a Transform - AddComponent<Transform> would fail
            // (Unity logs an error and returns null), so reuse the existing one when present.
            return go.GetComponent<T>() ?? go.AddComponent<T>();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateDefault_Parameterless_GetReturnsNewInstanceEachTime()
        {
            var pool = ObjectPoolFactory.CreateDefault<Poolable>();

            var a = pool.Get();
            var b = pool.Get();

            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.AreNotSame(a, b);

            pool.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateDefault_WithOnCreate_UsesProvidedFactory()
        {
            var createCount = 0;
            var pool = ObjectPoolFactory.CreateDefault(() =>
            {
                createCount++;
                return new Poolable();
            }, null);

            pool.Get();
            pool.Get();

            Assert.AreEqual(2, createCount);
            pool.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateDefault_WithAllCallbacks_InvokesGetReleaseDestroyAtRightTimes()
        {
            var getCount = 0;
            var releaseCount = 0;
            var destroyCount = 0;

            var pool = ObjectPoolFactory.CreateDefault(
                () => new Poolable(),
                _ => getCount++,
                _ => releaseCount++,
                _ => destroyCount++);

            var item = pool.Get();
            Assert.AreEqual(1, getCount);

            pool.Release(item);
            Assert.AreEqual(1, releaseCount);

            pool.Dispose();
            Assert.AreEqual(1, destroyCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateComponentOnlyCreate_Get_InstantiatesFromPrefab()
        {
            var prefab = TrackPrefab<Transform>();
            var pool = ObjectPoolFactory.CreateComponentOnlyCreate(prefab);

            var instance = pool.Get();
            _spawned.Add(instance.gameObject);

            Assert.IsNotNull(instance);
            Assert.AreNotSame(prefab, instance);

            pool.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateComponentToggleGo_Get_ActivatesGameObject()
        {
            var prefab = TrackPrefab<Transform>();
            prefab.gameObject.SetActive(false);

            var pool = ObjectPoolFactory.CreateComponentToggleGo(prefab);
            var instance = pool.Get();
            _spawned.Add(instance.gameObject);

            Assert.IsTrue(instance.gameObject.activeSelf);

            pool.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateComponentToggleGo_Release_DeactivatesGameObject()
        {
            var prefab = TrackPrefab<Transform>();
            var pool = ObjectPoolFactory.CreateComponentToggleGo(prefab);

            var instance = pool.Get();
            _spawned.Add(instance.gameObject);
            pool.Release(instance);

            Assert.IsFalse(instance.gameObject.activeSelf);

            pool.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateComponentToggleGoAndDestroy_Dispose_DoesNotThrow()
        {
            // NOTE: the pool's onDestroy calls UnityEngine.Object.Destroy, which only actually
            // destroys objects in Play mode - in EditMode tests it just warns and no-ops, so we
            // can only verify Dispose runs the destroy path without throwing here, not that the
            // GameObject is actually gone.
            var prefab = TrackPrefab<Transform>();
            var pool = ObjectPoolFactory.CreateComponentToggleGoAndDestroy(prefab);

            var instance = pool.Get();
            _spawned.Add(instance.gameObject);
            pool.Release(instance);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
            Assert.DoesNotThrow(() => pool.Dispose());
        }
    }
}
