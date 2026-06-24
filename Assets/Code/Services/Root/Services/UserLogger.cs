using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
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
        private readonly Settings _settings;
        
        private readonly Subject<string> _onLogged = new();

        public IObservable<string> OnLogged => _onLogged;

        public UserLogger(Settings settings)
        {
            _settings = settings;
            _entries = new CircularBuffer<Entry>(settings.capacity);
        }

        public void Debug(string text) => Log(text, Type.Debug);
        public void Info(string text) => Log(text, Type.Info);
        public void Warn(string text) => Log(text, Type.Warn);
        public void Error(string text) => Log(text, Type.Error);
        public void Fatal(string text) => Log(text, Type.Fatal);
        public void Trace(string text) => Log(text, Type.Trace);
        
        public void Log(string text, Type type)
        {
            var time = DateTime.UtcNow;
            var entry = new Entry(text, time, type);

            if (_entries.IsFull)
                _entries.Dequeue();
            _entries.Enqueue(entry);

            var result = entry.GetText(_settings);
            BHLogger.Log<UserLogger>(result);
            _onLogged.OnNext(result);
        }
        
        // TODO may need some changes for full window with all session logs

        public ReverseEnumerator GetEnumerator() => new(_entries, _settings);
        public ReverseEnumerator GetEnumerator(DateTime startLimit) => new(_entries, _settings, startLimit);
        
        [Serializable]
        public class Settings
        {
            public int capacity = 1024;

            public Color[] colors = {
                Color.dodgerBlue,
                Color.aliceBlue,
                Color.yellowNice,
                Color.orangeRed,
                Color.red,
                Color.darkRed,
            };
        }

        public readonly struct Entry
        {
            public readonly string Text;
            public readonly DateTime Time;
            public readonly Type Type;

            public Entry(string text, DateTime time, Type type)
            {
                Text = text;
                Time = time;
                Type = type;
            }

            private static readonly StringBuilder Builder = new(512);
            public string GetText(Settings settings)
            {
                Builder.Clear();
                
                var color = settings.colors[(int)Type];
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
                
                Builder.Append(Text);

                return Builder.ToString();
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
            private readonly Settings _settings;
            private readonly DateTime _startLimit;
            private int _index;

            public ReverseEnumerator(CircularBuffer<Entry> entries, Settings settings)
            {
                _entries = entries;
                _settings = settings;
                _startLimit = DateTime.MinValue;
                _index = -1;
            }
            public ReverseEnumerator(CircularBuffer<Entry> entries, Settings settings, DateTime startLimit)
            {
                _entries = entries;
                _settings = settings;
                _startLimit = startLimit;
                _index = -1;
            }

            public bool MoveNext()
            {
                _index++;
                var entry = _entries[^_index];
                if (entry.Time < _startLimit) return false;
                return _index < _entries.Count;
            }
            public void Reset()
            {
                _index = -1;
            }
            public void Dispose()
            {
                Reset();
            }

            public string Current => _entries[^_index].GetText(_settings);
            object IEnumerator.Current => Current;
        }
    }
}