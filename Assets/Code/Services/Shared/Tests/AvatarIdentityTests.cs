using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Values;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarIdentity"/>: the local avatar is never altered, look-alikes are told apart
    /// by their seat, a skin that already stands out is left alone, and every machine agrees. </summary>
    public class AvatarIdentityTests
    {
        private static AvatarSkin Classic() => new();

        private static AvatarSkin InColor(float r, float g, float b)
        {
            var skin = new AvatarSkin();
            skin.Colors[0] = new Color4Value(r, g, b, 1f);
            return skin;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LookAlikes_AreRecoloured_ButNeverTheLocalAvatar()
        {
            var room = new List<(string, AvatarSkin)> { ("a", Classic()), ("me", Classic()), ("c", Classic()) };

            var looks = AvatarIdentity.Resolve(room, "me");

            Assert.IsTrue(looks[1].IsLocal);
            Assert.IsFalse(looks[1].Recolored);
            Assert.AreEqual(1f, looks[1].Alpha);
            Assert.AreSame(room[1].Item2.Colors, looks[1].Colors, "the local skin is drawn as it is");

            Assert.IsTrue(looks[0].Recolored && looks[2].Recolored, "two classic look-alikes of the local one");
            Assert.AreNotEqual(looks[0].Colors[0], looks[2].Colors[0], "and of each other");
            Assert.AreEqual(AvatarIdentity.RemoteAlpha, looks[0].Alpha);
            var seat = AvatarIdentity.SeatColor(0);
            Assert.AreEqual(seat.R, looks[0].Ring.x, 1e-5f);
            Assert.AreEqual(1f, looks[1].Ring.x, 1e-5f, "the local ring stays white");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASkinThatStandsOut_IsLeftAsItsOwnerMadeIt()
        {
            var red = InColor(0.85f, 0.1f, 0.1f);
            var room = new List<(string, AvatarSkin)> { ("me", Classic()), ("red", red) };

            var looks = AvatarIdentity.Resolve(room, "me");

            Assert.IsFalse(looks[1].Recolored);
            Assert.AreSame(red.Colors, looks[1].Colors);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheSameRoom_ResolvesTheSameOnEveryMachine()
        {
            var room = new List<(string, AvatarSkin)> { ("a", Classic()), ("b", Classic()), ("c", Classic()) };

            var fromA = AvatarIdentity.Resolve(room, "a");
            var fromB = AvatarIdentity.Resolve(room, "b");

            Assert.AreEqual(fromA[2].Colors[0], fromB[2].Colors[0], "a third player looks the same to both");
            Assert.AreEqual(fromA[2].Ring, fromB[2].Ring);
        }
    }
}
