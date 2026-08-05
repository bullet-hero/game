using System.Collections.Generic;
using BH.Shared.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Shared.Tests
{
    public class FactoryGoTests
    {
        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
                if (go) Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private void Track(Transform transform) => _spawned.Add(transform.gameObject);
        private void Track(Component component) => _spawned.Add(component.gameObject);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateContainer_Default_CreatesGameObjectAtOrigin()
        {
            var transform = FactoryGo.CreateContainer();
            Track(transform);

            Assert.IsNotNull(transform);
            Assert.AreEqual(Vector3.zero, transform.position);
            Assert.AreEqual(Quaternion.identity, transform.rotation);
            Assert.IsNull(transform.parent);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateContainer_WithName_SetsGameObjectName()
        {
            var transform = FactoryGo.CreateContainer("MyContainer");
            Track(transform);

            Assert.AreEqual("MyContainer", transform.gameObject.name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateContainer_WithParent_SetsParent()
        {
            var parentTransform = FactoryGo.CreateContainer("Parent");
            Track(parentTransform);

            var child = FactoryGo.CreateContainer(parentTransform);
            Track(child);

            Assert.AreEqual(parentTransform, child.parent);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateContainer_WithPositionAndRotation_AppliesWorldTransform()
        {
            var position = new Vector3(1f, 2f, 3f);
            var rotation = Quaternion.Euler(0f, 90f, 0f);

            var transform = FactoryGo.CreateContainer(position, rotation, null);
            Track(transform);

            Assert.AreEqual(position, transform.position);
            Assert.IsTrue(Quaternion.Angle(rotation, transform.rotation) < 0.01f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateLocalContainer_WithParent_UsesLocalPositionRelativeToParent()
        {
            var parentTransform = FactoryGo.CreateContainer(new Vector3(10f, 0f, 0f), null);
            Track(parentTransform);

            var child = FactoryGo.CreateLocalContainer(new Vector3(1f, 0f, 0f), parentTransform);
            Track(child);

            Assert.AreEqual(new Vector3(1f, 0f, 0f), child.localPosition);
            Assert.AreEqual(new Vector3(11f, 0f, 0f), child.position);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateComponent_AttachesRequestedComponentType()
        {
            var rigidbody = FactoryGo.CreateComponent<Rigidbody>("WithRigidbody");
            Track(rigidbody);

            Assert.IsNotNull(rigidbody);
            Assert.AreEqual("WithRigidbody", rigidbody.gameObject.name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateComponent_WithPositionAndParent_SetsWorldTransform()
        {
            var parentTransform = FactoryGo.CreateContainer("Parent");
            Track(parentTransform);

            var rigidbody = FactoryGo.CreateComponent<Rigidbody>(new Vector3(5f, 0f, 0f), parentTransform);
            Track(rigidbody);

            Assert.AreEqual(parentTransform, rigidbody.transform.parent);
            Assert.AreEqual(new Vector3(5f, 0f, 0f), rigidbody.transform.position);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateLocalComponent_WithParent_UsesLocalTransform()
        {
            var parentTransform = FactoryGo.CreateContainer(new Vector3(10f, 0f, 0f), null);
            Track(parentTransform);

            var rigidbody = FactoryGo.CreateLocalComponent<Rigidbody>(new Vector3(1f, 0f, 0f), parentTransform);
            Track(rigidbody);

            Assert.AreEqual(new Vector3(1f, 0f, 0f), rigidbody.transform.localPosition);
            Assert.AreEqual(new Vector3(11f, 0f, 0f), rigidbody.transform.position);
        }
    }
}
