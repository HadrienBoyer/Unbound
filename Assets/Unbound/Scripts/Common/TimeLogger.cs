using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Unbound.Common
{
    /// <summary>
    /// Lightweight ring-buffer profiler capturing per-stage chunk build timings
    /// for real-time inspection in BuilderLogViewer.
    /// </summary>
    public static class TimeLogger
    {
        public readonly struct Entry
        {
            public readonly string Stage;
            public readonly string Detail;
            public readonly double DurationMs;
            public readonly DateTime Timestamp;

            public Entry(string stage, string detail, double durationMs)
            {
                Stage = stage;
                Detail = detail;
                DurationMs = durationMs;
                Timestamp = DateTime.Now;
            }
        }

        public readonly struct Scope : IDisposable
        {
            private readonly string _stage;
            private readonly string _detail;
            private readonly long _startTicks;

            public Scope(string stage, string detail)
            {
                _stage = stage;
                _detail = detail;
                _startTicks = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                double ms = (Stopwatch.GetTimestamp() - _startTicks) * 1000.0 / Stopwatch.Frequency;
                Record(_stage, _detail, ms);
            }
        }

        private const int MaxEntries = 256;
        private static readonly object _lock = new();
        private static readonly List<Entry> _entries = new(MaxEntries);

        public static bool Enabled { get; set; } = true;

        public static Scope Measure(string stage, string detail = "")
        {
            return Enabled ? new Scope(stage, detail) : default;
        }

        public static void Record(string stage, string detail, double durationMs)
        {
            if (!Enabled) return;
            lock (_lock)
            {
                if (_entries.Count >= MaxEntries)
                {
                    _entries.RemoveAt(0);
                }
                _entries.Add(new Entry(stage, detail, durationMs));
            }
        }

        public static void CopyEntries(List<Entry> target)
        {
            target.Clear();
            lock (_lock)
            {
                target.AddRange(_entries);
            }
        }

        public static void Clear()
        {
            lock (_lock)
            {
                _entries.Clear();
            }
        }
    }
}
