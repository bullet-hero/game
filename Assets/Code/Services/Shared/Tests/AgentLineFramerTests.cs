using System.Collections.Generic;
using System.Text;
using BH.SDK.Agent;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    [TestFixture]
    public class AgentLineFramerTests
    {
        private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

        private static bool Push(AgentLineFramer framer, byte[] data, List<string> lines)
            => framer.Push(data, 0, data.Length, lines);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Push_JoinsALineSplitAcrossReads()
        {
            var framer = new AgentLineFramer();
            var lines = new List<string>();

            Assert.IsTrue(Push(framer, Bytes("{\"a\":"), lines));
            Assert.IsEmpty(lines);
            Assert.IsTrue(Push(framer, Bytes("1}\n"), lines));

            CollectionAssert.AreEqual(new[] { "{\"a\":1}" }, lines);
            Assert.AreEqual(0, framer.PendingBytes);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Push_SplitsSeveralLinesFromOneRead()
        {
            var framer = new AgentLineFramer();
            var lines = new List<string>();

            Assert.IsTrue(Push(framer, Bytes("one\ntwo\n\nthree"), lines));
            CollectionAssert.AreEqual(new[] { "one", "two" }, lines);
            Assert.AreEqual(5, framer.PendingBytes);

            Assert.IsTrue(Push(framer, Bytes("\n"), lines));
            CollectionAssert.AreEqual(new[] { "one", "two", "three" }, lines);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Push_OneByteAtATime_YieldsTheSameLines()
        {
            var framer = new AgentLineFramer();
            var lines = new List<string>();
            var data = Bytes("héllo ✓\nsecond\n");

            foreach (var b in data) Assert.IsTrue(framer.Push(new[] { b }, 0, 1, lines));

            CollectionAssert.AreEqual(new[] { "héllo ✓", "second" }, lines);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Push_HonoursTheOffsetAndCount()
        {
            var framer = new AgentLineFramer();
            var lines = new List<string>();
            var data = Bytes("xxab\nyy");

            Assert.IsTrue(framer.Push(data, 2, 3, lines));

            CollectionAssert.AreEqual(new[] { "ab" }, lines);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Push_RejectsALineOverTheLimit_AndStaysRejected()
        {
            var framer = new AgentLineFramer(8);
            var lines = new List<string>();

            Assert.IsTrue(Push(framer, Bytes("12345678\n"), lines));
            Assert.IsFalse(Push(framer, Bytes("123456789"), lines));
            Assert.IsFalse(Push(framer, Bytes("ok\n"), lines));
            CollectionAssert.AreEqual(new[] { "12345678" }, lines);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Push_RejectsALineThatOnlyGrowsOverTheLimitAcrossReads()
        {
            var framer = new AgentLineFramer(8);
            var lines = new List<string>();

            Assert.IsTrue(Push(framer, Bytes("12345"), lines));
            Assert.IsFalse(Push(framer, Bytes("6789"), lines));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDefaultLimit_IsTheProtocolsMaxMessageBytes()
        {
            var framer = new AgentLineFramer();
            var lines = new List<string>();
            var chunk = new byte[1024 * 1024];
            for (var i = 0; i < chunk.Length; i++) chunk[i] = (byte)'a';

            var ok = true;
            for (var i = 0; i <= AgentProtocol.MaxMessageBytes / chunk.Length && ok; i++)
                ok = framer.Push(chunk, 0, chunk.Length, lines);

            Assert.IsFalse(ok);
        }
    }
}
