using System;
using System.Collections.Generic;
using System.Threading;

namespace Unbound.Utils
{
    /// <summary>
    /// Lightweight structured cancellation and resource cleanup scope for chunks
    /// and asynchronous build pipelines.
    /// </summary>
    public sealed class Lifetime : IDisposable
    {
        private volatile bool _isTerminated;
        private readonly object _lock = new();
        private List<Action> _cleanupActions;
        private CancellationTokenSource _cts;

        public bool IsAlive => !_isTerminated;
        public bool IsTerminated => _isTerminated;

        public CancellationToken Token
        {
            get
            {
                lock (_lock)
                {
                    if (_cts == null)
                    {
                        _cts = new CancellationTokenSource();
                        if (_isTerminated) _cts.Cancel();
                    }
                    return _cts.Token;
                }
            }
        }

        /// <summary>Registers a cleanup callback executed when this lifetime terminates.</summary>
        public void OnTerminate(Action action)
        {
            if (action == null) return;

            bool invokeImmediately = false;
            lock (_lock)
            {
                if (_isTerminated)
                {
                    invokeImmediately = true;
                }
                else
                {
                    _cleanupActions ??= new List<Action>(4);
                    _cleanupActions.Add(action);
                }
            }

            if (invokeImmediately)
            {
                action();
            }
        }

        /// <summary>Terminates the lifetime, cancelling tokens and running cleanup in LIFO order.</summary>
        public void Terminate()
        {
            List<Action> toRun;
            CancellationTokenSource ctsToCancel;

            lock (_lock)
            {
                if (_isTerminated) return;
                _isTerminated = true;
                toRun = _cleanupActions;
                _cleanupActions = null;
                ctsToCancel = _cts;
            }

            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); }
                catch (ObjectDisposedException) { }
            }

            if (toRun != null)
            {
                for (int i = toRun.Count - 1; i >= 0; i--)
                {
                    toRun[i]?.Invoke();
                }
            }

            ctsToCancel?.Dispose();
        }

        public void Dispose() => Terminate();
    }
}
