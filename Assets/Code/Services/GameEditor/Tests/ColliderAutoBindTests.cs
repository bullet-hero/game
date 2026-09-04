using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// ColliderAutoBind - the editor's "collider follows shape" mode. Three answers, and the third
    /// is the one worth a test of its own: picking None must never reach the collider, or the mode
    /// would delete the hitbox of every invisible wall an author has built.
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
