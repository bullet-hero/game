using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using BH.Services.Root.Models;
using BH.Shared.Localization;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;

namespace BH.Services.Root.Services
{
    public class UserLogger
    {
        private readonly CircularBuffer<Entry> _entries;
        private readonly UserLoggerSettings _settings;
        private readonly ILocalizedText _text;

        private readonly Subject<Entry> _onLogged = new();

        public IObservable<Entry> OnLogged => _onLogged;

        /// <summary> The table this logger's own lines resolve through, for whoever renders them. </summary>
        public ILocalizedText Text => _text;

        public UserLogger(UserLoggerSettings settings, ILocalizedText text)
        {
            _text = text;
            this._settings = settings;
            _entries = new CircularBuffer<Entry>(settings.Capacity);
        }

        public void Debug(string text) => Log(text, Type.Debug);
        public void Info(string text) => Log(text, Type.Info);
        public void Warn(string text) => Log(text, Type.Warn);
        public void Error(string text) => Log(text, Type.Error);
        public void Fatal(string text) => Log(text, Type.Fatal);
        public void Trace(string text) => Log(text, Type.Trace);

        // The localized half, and the reason an entry keeps a KEY rather than resolved text: the
        // console holds a session's worth of lines, and changing the language has to move all of
        // them. Resolving at log time freezes each line in whatever language it was written in,
        // which reads as the console being half broken rather than as a language having changed.

        /// <summary> Logs a line the console resolves at RENDER time, so it follows the language. </summary>
        public void InfoKey(string key, params object[] args) => LogKey(key, Type.Info, args);

        /// <inheritdoc cref="InfoKey"/>
        public void WarnKey(string key, params object[] args) => LogKey(key, Type.Warn, args);

        /// <inheritdoc cref="InfoKey"/>
        public void ErrorKey(string key, params object[] args) => LogKey(key, Type.Error, args);

        public void Log(string text, Type type) => Add(new Entry(text, DateTime.UtcNow, type));

        public void LogKey(string key, Type type, params object[] args)
            => Add(Entry.Localized(key, args, DateTime.UtcNow, type));

        private void Add(Entry entry)
        {
            if (_entries.IsFull)
                _entries.Dequeue();
            _entries.Enqueue(entry);

            _onLogged.OnNext(entry);
        }

        // A SESSION'S WORTH OF LINES IS WHAT THE BUFFER ALREADY HOLDS - UserLoggerSettings.Capacity
        // is 1024 - and both readers take it from here: the editor's console tab walks it newest
        // first, ErrorReportService embeds the newest MaxReportEntries of it into a crash report.
        // Nothing else has to change for a surface that shows more of them; only that number does.

        public ReverseEnumerator GetEnumerator() => new(_entries, _settings, _text);
        public ReverseEnumerator GetEnumerator(DateTime startLimit) => new(_entries, _settings, _text, startLimit);

        public readonly struct Entry
        {
            public readonly string Text;
            public readonly DateTime Time;
            public readonly Type Type;

            /// <summary> The localization key this line resolves through, or null for a line whose
            /// text is data rather than language - a file path, a serializer's own error. </summary>
            public readonly string Key;

            public readonly object[] Args;

            public bool IsValid() => Time > DateTime.MinValue;

            public Entry(string text, DateTime time, Type type)
            {
                Text = text;
                Time = time;
                Type = type;
                Key = null;
                Args = null;
            }

            private Entry(string text, string key, object[] args, DateTime time, Type type)
            {
                Text = text;
                Key = key;
                Args = args;
                Time = time;
                Type = type;
            }

            /// <summary> A line carrying a key. <see cref="Text"/> holds the key as the fallback the
            /// console shows when nothing resolves - legible, and it names what is missing. </summary>
            public static Entry Localized(string key, object[] args, DateTime time, Type type)
                => new(key, key, args, time, type);

            /// <summary> The line's own text, resolved through <paramref name="text"/> when it has a
            /// key. Null is accepted: the console draws before the root scope exists. </summary>
            public string Resolve(ILocalizedText text)
            {
                if (string.IsNullOrEmpty(Key) || text == null) return Text;
                return Args is { Length: > 0 } ? text.Get(Key, Args) : text.Get(Key);
            }

            // THE UNITY CONSOLE AND THE LOG FILE ARE ALWAYS ENGLISH. They are read by whoever fixes
            // the game, and a player's report in Russian or Chinese is a line nobody can grep for. The
            // key's English entry is formatted positionally; a template that needs Smart Format's
            // richer syntax falls back to the language on screen rather than losing the line.

            /// <summary> The line's text in English, for the Unity console and the log file. </summary>
            public string ResolveEnglish(ILocalizedText text)
            {
                if (string.IsNullOrEmpty(Key) || text == null) return Text;
                if (!text.TryGetTemplate(Key, EnglishCode, out var template)) return Resolve(text);
                if (Args is not { Length: > 0 }) return template;

                try
                {
                    return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, Args);
                }
                catch (FormatException)
                {
                    return Resolve(text);
                }
            }

            private const string EnglishCode = "en";

            private static readonly StringBuilder Builder = new(512);

            public string GetNotifyText(UserLoggerSettings settings, ILocalizedText text)
            {
                Builder.Clear();

                var color = settings.Colors[(int)Type];
                var localTime = Time.ToLocalTime();

                Builder.Append("[");
                Builder.Append(localTime.Hour.ToString("D2"));
                Builder.Append(":");
                Builder.Append(localTime.Minute.ToString("D2"));
                Builder.Append(":");
                Builder.Append(localTime.Second.ToString("D2"));
                Builder.Append("] [<color=");
                Builder.Append(color.ToHex());
                Builder.Append("><b>");
                Builder.Append(Type.ToString());
                Builder.Append("</b></color>]: ");

                var prefix = Builder.ToString();
                BHLogger.Log<UserLogger>(prefix + ResolveEnglish(text));

                Builder.Append(Resolve(text));
                return Builder.ToString();
            }

            public string GetLogText(ILocalizedText text)
            {
                Builder.Clear();

                var localTime = Time.ToLocalTime();

                Builder.Append("[");
                Builder.Append(localTime.Hour.ToString("D2"));
                Builder.Append(":");
                Builder.Append(localTime.Minute.ToString("D2"));
                Builder.Append(":");
                Builder.Append(localTime.Second.ToString("D2"));
                Builder.Append("]: ");

                Builder.Append(Resolve(text));

                var result = Builder.ToString();
                return result;
            }
        }

        public enum Type : byte
        {
            /// <summary> Additional information about application behavior
            /// for cases when that information is necessary to diagnose problems </summary>
            Debug = 0,

            /// <summary> Application events for general purposes </summary>
            Info = 1,

            /// <summary> Application events that may be an indication of a problem </summary>
            Warn = 2,

            /// <summary> Typically logged in the catch block a try/catch block,
            /// includes the exception and contextual data </summary>
            Error = 3,

            /// <summary> A critical error that results in the termination of an application </summary>
            Fatal = 4,

            /// <summary> Used to mark the entry and exit of functions, for purposes of performance profiling </summary>
            Trace = 5,
        }

        public struct ReverseEnumerator : IEnumerator<string>
        {
            private readonly CircularBuffer<Entry> _entries;
            private readonly UserLoggerSettings _settings;
            private readonly ILocalizedText _text;
            private readonly DateTime _startLimit;
            private int _index;

            public ReverseEnumerator(CircularBuffer<Entry> entries, UserLoggerSettings settings, ILocalizedText text)
            {
                _entries = entries;
                _settings = settings;
                _text = text;
                _startLimit = DateTime.MinValue;
                _index = -1;
            }

            public ReverseEnumerator(CircularBuffer<Entry> entries, UserLoggerSettings settings, ILocalizedText text,
                DateTime startLimit)
            {
                _entries = entries;
                _settings = settings;
                _text = text;
                _startLimit = startLimit;
                _index = -1;
            }

            // THE OFFSET IS `_index + 1`, AND `^_index` WAS THE BUG. `^k` on a collection carrying a
            // Count resolves to `Count - k`, so `^0` addresses one PAST the newest entry - the very
            // first MoveNext read out of range, on an empty buffer and a full one alike. It went
            // unnoticed because nothing enumerates a logger today: both surfaces subscribe to
            // OnLogged instead, and the crash report keeps a buffer of its own. In a player the
            // bounds assert is compiled out, so it would have read a neighbouring slot rather than
            // throwing - a console showing one wrong line, and no way to tell.
            //
            // The bounds check also has to come BEFORE the index: asking the buffer for an element
            // and only then deciding whether it exists is the same defect written the other way up.

            public bool MoveNext()
            {
                _index++;
                if (_index >= _entries.Count) return false;

                return _entries[^(_index + 1)].Time >= _startLimit;
            }

            public void Reset()
            {
                _index = -1;
            }

            public void Dispose()
            {
                Reset();
            }

            public string Current => _entries[^(_index + 1)].GetNotifyText(_settings, _text);
            object IEnumerator.Current => Current;
        }
    }
}