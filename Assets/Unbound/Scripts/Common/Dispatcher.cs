using System;
using System.Collections.Concurrent;

namespace Unbound.Common
{
    /// <summary>
    /// Thread-safe main-thread execution queue used to marshal completed background
    /// terrain/POI build jobs back onto Unity's main thread.
    /// </summary>
    public static class Dispatcher
    {
        private static readonly ConcurrentQueue<Action> _queue = new();

        public static int PendingCount => _queue.Count;

        public static void Enqueue(Action action)
        {
            if (action != null)
            {
                _queue.Enqueue(action);
            }
        }

        public static int Drain(int maxActions = 64)
        {
            int executed = 0;
            while (executed < maxActions && _queue.TryDequeue(out var action))
            {
                action?.Invoke();
                executed++;
            }
            return executed;
        }

        public static void Clear()
        {
            while (_queue.TryDequeue(out _)) { }
        }
    }
}
