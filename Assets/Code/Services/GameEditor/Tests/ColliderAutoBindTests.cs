using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// ColliderAutoBind: picking None must never reach the collider (it would delete invisible walls).
    /// </summary>
    [TestFixture]
    public class ColliderAutoBindTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldBind_IsFalse_WhileTheModeIsOff()
        {
            Assert.IsFalse(ColliderAutoBind.ShouldBind(false, ShapeId.Square.Fill));
            Assert.IsFalse(ColliderAutoBind.ShouldBind(false, ShapeId.Null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldBind_IsTrue_ForARealShapeWhileTheModeIsOn()
        {
            Assert.IsTrue(ColliderAutoBind.ShouldBind(true, ShapeId.Square.Fill));
            Assert.IsTrue(ColliderAutoBind.ShouldBind(true, ShapeId.Circle.Fill));
        }

        // Null beside a real ColliderId is how an invisible hitbox is authored, so the mode has to
        // leave the collider alone rather than carry the None across.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldBind_IsFalse_ForNone_EvenWhileTheModeIsOn()
        {
            Assert.IsFalse(ColliderAutoBind.ShouldBind(true, ShapeId.Null));
        }
    }
}
