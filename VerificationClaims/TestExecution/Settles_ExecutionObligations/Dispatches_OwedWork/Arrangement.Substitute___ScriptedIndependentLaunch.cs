// ◆ Controlled independent launch for the kick: records each request and the token it carried, and holds each call
//   until the case releases it (bounded), then answers the scripted result or throws.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class ScriptedIndependentLaunch : IIndependentLaunch, IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly object _gate = new object();
        private readonly List<IndependentLaunchRequest> _requests = new List<IndependentLaunchRequest>();
        private readonly List<CancellationToken> _tokens = new List<CancellationToken>();
        private readonly SemaphoreSlim _released = new SemaphoreSlim(0);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);

        internal IndependentLaunchResult Answer { get; set; }
        internal bool Throw { get; set; }

        internal IReadOnlyList<IndependentLaunchRequest> Requests { get { lock (_gate) return _requests.ToArray(); } }
        internal IReadOnlyList<CancellationToken> Tokens { get { lock (_gate) return _tokens.ToArray(); } }

        // [Constraint] true once a call has entered (and is held); reset with the next release.
        internal bool AwaitEntered() { return _entered.Wait(Watchdog); }

        internal void ReleaseOne()
        {
            _entered.Reset();
            _released.Release();
        }

        public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _requests.Add(request);
                _tokens.Add(cancellation);
            }
            _entered.Set();
            if (!_released.Wait(Watchdog)) throw new TimeoutException("the case never released the held launch");
            if (Throw) throw new InvalidOperationException("scripted launch fault");
            return Answer;
        }

        public void Dispose()
        {
            _released.Release(16);
            _released.Dispose();
            _entered.Dispose();
        }
    }
}
