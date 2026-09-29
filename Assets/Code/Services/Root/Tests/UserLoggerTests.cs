using System;
using System.Collections.Generic;
using System.Linq;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Localization;
using NUnit.Framework;
using UniRx;
using UnityEngine;

namespace BH.Services.Root.Tests
{
    // THE CONSOLE HOLDS A SESSION'S WORTH OF LINES, SO A LINE MAY NOT BE FROZEN IN THE LANGUAGE IT
    // WAS WRITTEN IN. That is the whole reason an entry keeps a KEY rather than resolved text, and
    // it is invisible in review: resolving at log time compiles, reads fine, and shows up only as a
    // console that stays half English after the player switches language - which reads as the
    // console being broken rather than as a language having changed.
    //
    // The opposite case is just as load-bearing and is the reason `Key` is nullable rather than
    // always set: a file path, a serializer's own message and a rule's own text are DATA, not
    // language, and running one through the table would either miss (and print the path back) or,
    // worse, hit some unrelated entry.
    //
    // The buffer is the other half. It is a ring of `UserLoggerSettings.Capacity`, so a long session
    // drops its OLDEST lines and keeps the newest - the opposite way round would make the console
    // useless exactly when something has just gone wrong - and both readers walk it newest first.

    /// <summary> UserLogger: what an entry stores, when it resolves, and the ring the console and
    /// the crash report both read. </summary>
    public class UserLoggerTests
    {
        private const string Key = "log_test_line";

        private static UserLoggerSettings Settings(int capacity = 8)
        {
            var settings = ScriptableObject.CreateInstance<UserLoggerSettings>();

            // Capacity and the colour table are serialized, and a test needs a ring small enough to
            // overflow deliberately.
            typeof(UserLoggerSettings)
                .GetField("_capacity", System.Reflection.BindingFlags.Instance
                                       | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(settings, capacity);

            return settings;
        }

        private static UserLogger Logger(FakeText text = null, int capacity = 8)
            => new(Settings(capacity), text);

        private static List<string> Lines(UserLogger logger)
        {
            var lines = new List<string>();
            foreach (var line in logger) lines.Add(line);
            return lines;
        }

        #region What an entry stores

        // THE ONE THIS FILE EXISTS FOR: one logged entry, two languages, two answers.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ALocalizedEntry_KeepsItsKeyAndFollowsTheLanguage()
        {
            var logger = Logger();
            UserLogger.Entry logged = default;
            logger.OnLogged.Subscribe(entry => logged = entry);

            logger.InfoKey(Key);

            Assert.AreEqual(Key, logged.Key, "the entry did not keep its key");
            Assert.AreEqual("English", logged.Resolve(new FakeText(Key, "English")));
            Assert.AreEqual("Русский", logged.Resolve(new FakeText(Key, "Русский")),
                "the line was frozen in the language it was written in");
        }

        // A path or a serializer's own message is data, not language, and must never be looked up.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void APlainEntry_CarriesNoKeyAndIsNeverLookedUp()
        {
            var logger = Logger();
            UserLogger.Entry logged = default;
            logger.OnLogged.Subscribe(entry => logged = entry);

            logger.Info("C:/Levels/my level/level.json");

            Assert.IsNull(logged.Key);

            var table = new FakeText(Key, "resolved");
            Assert.AreEqual("C:/Levels/my level/level.json", logged.Resolve(table));
            Assert.IsEmpty(table.Asked, "a plain line was sent through the table");
        }

        // The console draws before the root scope exists, so resolving without a table has to answer
        // rather than throw - and what it answers is the key, which at least names what is missing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ALocalizedEntry_WithNoTable_FallsBackToItsKey()
        {
            var logger = Logger();
            UserLogger.Entry logged = default;
            logger.OnLogged.Subscribe(entry => logged = entry);

            logger.WarnKey(Key);

            Assert.AreEqual(Key, logged.Resolve(null));
            Assert.AreEqual(Key, logged.Text, "the fallback text is not the key");
        }

        // Args go through the substituting overload, and ONLY when there are any - the two overloads
        // are different calls on the table, and a keyless one taking an empty array would make every
        // ordinary line pay for Smart Format.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Args_ReachTheTableOnlyWhenThereAreAny()
        {
            var logger = Logger();
            var entries = new List<UserLogger.Entry>();
            logger.OnLogged.Subscribe(entries.Add);

            logger.ErrorKey(Key);
            logger.ErrorKey(Key, 7, "x");

            var table = new FakeText(Key, "plain");

            Assert.AreEqual("plain", entries[0].Resolve(table));
            Assert.AreEqual("plain|7|x", entries[1].Resolve(table));
        }

        [TestCase("Debug", UserLogger.Type.Debug)]
        [TestCase("Info", UserLogger.Type.Info)]
        [TestCase("Warn", UserLogger.Type.Warn)]
        [TestCase("Error", UserLogger.Type.Error)]
        [TestCase("Fatal", UserLogger.Type.Fatal)]
        [TestCase("Trace", UserLogger.Type.Trace)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryLevelMethod_TagsItsOwnType(string method, UserLogger.Type expected)
        {
            var logger = Logger();
            UserLogger.Entry logged = default;
            logger.OnLogged.Subscribe(entry => logged = entry);

            typeof(UserLogger).GetMethod(method, new[] { typeof(string) })!
                .Invoke(logger, new object[] { "line" });

            Assert.AreEqual(expected, logged.Type);
        }

        // A default entry is what a reader gets before anything is logged, and it has to be
        // distinguishable from a real one - the timestamp is what says so.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADefaultEntry_IsNotValidAndALoggedOneIs()
        {
            var logger = Logger();
            UserLogger.Entry logged = default;

            Assert.IsFalse(logged.IsValid());

            logger.OnLogged.Subscribe(entry => logged = entry);
            logger.Info("line");

            Assert.IsTrue(logged.IsValid());
        }

        #endregion

        #region The ring

        // Newest first, because both readers - the editor's console tab and the crash report - want
        // what just happened rather than what happened at launch.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheEnumerator_WalksNewestFirst()
        {
            var logger = Logger();

            logger.Info("first");
            logger.Info("second");
            logger.Info("third");

            var lines = Lines(logger);

            Assert.AreEqual(3, lines.Count);
            Assert.IsTrue(lines[0].EndsWith("third", StringComparison.Ordinal), lines[0]);
            Assert.IsTrue(lines[1].EndsWith("second", StringComparison.Ordinal), lines[1]);
            Assert.IsTrue(lines[2].EndsWith("first", StringComparison.Ordinal), lines[2]);
        }

        // An empty logger is the state every session starts in, and the console tab enumerates it on
        // its very first build.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheEnumerator_OnAnEmptyLogger_YieldsNothing()
        {
            Assert.IsEmpty(Lines(Logger()));
        }

        // Past capacity the OLDEST lines go. Dropping the newest instead would empty the console of
        // exactly what a long session is being read for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PastCapacity_TheOldestLinesAreDropped()
        {
            var logger = Logger(capacity: 4);

            for (var i = 0; i < 7; i++) logger.Info($"line{i}");

            var lines = Lines(logger);

            Assert.AreEqual(4, lines.Count, "the ring grew past its capacity");
            Assert.IsTrue(lines[0].EndsWith("line6", StringComparison.Ordinal), lines[0]);
            Assert.IsTrue(lines[^1].EndsWith("line3", StringComparison.Ordinal), lines[^1]);
            Assert.IsFalse(lines.Any(line => line.EndsWith("line2", StringComparison.Ordinal)),
                "an evicted line is still being enumerated");
        }

        // Every reader resolves through the table it is handed, so a localized line reaches the
        // console in the language the console is drawn in.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheEnumerator_ResolvesLocalizedLinesThroughTheLoggersOwnTable()
        {
            var logger = Logger(new FakeText(Key, "resolved text"));

            logger.InfoKey(Key);

            Assert.IsTrue(Lines(logger)[0].EndsWith("resolved text", StringComparison.Ordinal));
        }

        #endregion

        // ONLY THE MEMBERS THE LOGGER ACTUALLY CALLS ARE ANSWERED. The interface is wide because the
        // settings screen and the level browser need it to be; a logger asks three of its members (the
        // two Gets, and TryGetTemplate for the English line it writes to the Unity console), and a fake
        // pretending to answer the rest would be describing a table nobody consults here.
        private sealed class FakeText : ILocalizedText
        {
            private readonly string _key;
            private readonly string _text;

            public readonly List<string> Asked = new();

            public FakeText(string key, string text)
            {
                _key = key;
                _text = text;
            }

            public string Get(string key)
            {
                Asked.Add(key);
                return key == _key ? _text : key;
            }

            public string Get(string key, params object[] args)
            {
                Asked.Add(key);
                var text = key == _key ? _text : key;
                return args is { Length: > 0 } ? text + "|" + string.Join("|", args) : text;
            }

            public IObservable<Unit> LanguageChanged => Observable.Never<Unit>();
            public bool TryGet(string key, out string text) => throw new NotSupportedException();
            public string GetOr(string key, string fallback) => throw new NotSupportedException();

            // No English entry: the console line falls back to the resolved one.
            public bool TryGetTemplate(string key, string languageCode, out string text)
            {
                text = null;
                return false;
            }

            public IReadOnlyList<string> KeysWithPrefix(string prefix) => throw new NotSupportedException();
            public IReadOnlyList<string> AvailableLanguages => throw new NotSupportedException();
            public string CurrentLanguage => throw new NotSupportedException();
        }
    }
}
