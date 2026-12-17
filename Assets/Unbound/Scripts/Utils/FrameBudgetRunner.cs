using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Unbound.Utils
{
    /// <summary>
    /// Executes queued main-thread tasks within a strict per-frame millisecond budget
    /// so chunk terrain uploads and prop instantiation never cause frame-time spikes.
    /// </summary>
    public sealed class FrameBudgetRunner
    {
        private readonly Queue<Func<bool>> _stepQueue = new(64);
        private readonly Stopwatch _stopwatch = new();

        /// <summary>Maximum milliseconds to spend per frame processing queued work.</summary>
        public double BudgetMs { get; set; }

        /// <summary>Number of pending tasks currently waiting in the queue.</summary>
        public int PendingCount => _stepQueue.Count;

        /// <summary>Last frame execution duration in milliseconds.</summary>
        public double LastFrameMs { get; private set; }

        public FrameBudgetRunner(double budgetMs = 2.0)
        {
            BudgetMs = Math.Max(0.1, budgetMs);
        }

        /// <summary>Enqueues a single-step action.</summary>
        public void Enqueue(Action action)
        {
            if (action == null) return;
            _stepQueue.Enqueue(() =>
            {
                action();
                return true;
            });
        }

        /// <summary>
        /// Enqueues a multi-step task. The delegate should return true when finished,
        /// or false to yield and resume on a subsequent frame.
        /// </summary>
        public void EnqueueStepped(Func<bool> steppedTask)
        {
            if (steppedTask == null) return;
            _stepQueue.Enqueue(steppedTask);
        }

        /// <summary>
        /// Processes queued work until the queue is empty or BudgetMs is exceeded.
        /// Always executes at least one step to guarantee forward progress.
        /// </summary>
        public int Tick()
        {
            if (_stepQueue.Count == 0)
            {
                LastFrameMs = 0.0;
                return 0;
            }

            _stopwatch.Restart();
            int stepsExecuted = 0;

            while (_stepQueue.Count > 0)
            {
                var task = _stepQueue.Peek();
                bool done = task();
                stepsExecuted++;

                if (done)
                {
                    _stepQueue.Dequeue();
                }

                if (_stopwatch.Elapsed.TotalMilliseconds >= BudgetMs)
                {
                    break;
                }
            }

            _stopwatch.Stop();
            LastFrameMs = _stopwatch.Elapsed.TotalMilliseconds;
            return stepsExecuted;
        }

        public void Clear()
        {
            _stepQueue.Clear();
            LastFrameMs = 0.0;
        }
    }
}
