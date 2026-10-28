// ◆ Caller-side kick: at most one admitted independent worker launch at a time, off the caller's path, and its own
//   retirement.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Lifetime: Open, then Closed by Retire (terminal, never reopened). One attempt slot: Kick admits an
    //   attempt only while Open and the slot is empty, stamps the attempt's one cut from LaunchBudget at admission
    //   (never restamped) and runs IIndependentLaunch.LaunchIndependent on this owner's own activity, so the caller
    //   never waits; otherwise Busy or Closed, and nothing is admitted or remembered for that request. A finished
    //   attempt replaces the one retained result and advances the finished count, then frees the slot. Retire closes
    //   admission first, then joins the admitted attempt within the caller's own cut and token: Retired once it has
    //   returned, otherwise Owed; it never waits for the launched worker, its census or any video.
    // [Constraint] Excludes: deciding what work is owed, writing anything, or coalescing different requests into one
    //   dispatch.
    // [Constraint] The attempt submits exactly the WorkerLaunchTerms vector for the kicked binding and no caller token:
    //   only its own cut bounds it. A launch that throws ends the attempt with Disposition and Creation Unknown, so the
    //   slot is freed and no result is invented beyond that.
    // [Constraint] Validation stays with its owners, never repeated here: the binding's values (non-empty, NUL-free,
    //   a root identity) are refused by the shared worker itself, visibly with exit code 2, so a malformed binding
    //   costs one launch; WorkerLaunchTerms.LaunchBudget is validated by the Entry's deployment configuration that
    //   supplies it.
    internal sealed class KickTenure : IWorkKick, IKickRetirement
    {
        private readonly IIndependentLaunch _launch;
        private readonly WorkerLaunchTerms _terms;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private bool _closed;
        private bool _acting;
        private int _finished;
        private long _wakes;
        private IndependentLaunchResult _last;

        internal KickTenure(IIndependentLaunch launch, WorkerLaunchTerms terms, TimeProvider time)
        {
            _launch = launch;
            _terms = terms;
            _time = time;
        }

        public KickAnswer Kick(KickRequest request)
        {
            if (request == null || request.Binding == null || request.Binding.Root == null) throw new ArgumentException("a kick names its exact execution binding", nameof(request));
            ImmutableArray<string> vector = Vector(request.Binding);
            IndependentLaunchRequest launch;
            lock (_gate)
            {
                if (_closed) return KickAnswer.Closed;
                if (_acting) return KickAnswer.Busy;
                _acting = true;
                launch = new IndependentLaunchRequest(vector, new MonotonicCut(_time.GetTimestamp(), _terms.LaunchBudget));
            }
            var activity = new Thread(() => Attempt(launch)) { IsBackground = true, Name = "Mega shared-worker kick" };
            try { activity.Start(); }
            catch (Exception)
            {
                lock (_gate)
                {
                    _acting = false;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                throw;
            }
            return KickAnswer.Enqueued;
        }

        public KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _closed = true;
            ITimer timer = null;
            CancellationTokenRegistration withdrawal = default(CancellationTokenRegistration);
            try
            {
                timer = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                if (cancellation.CanBeCanceled) withdrawal = cancellation.Register(Wake, null);
                while (true)
                {
                    long seen;
                    lock (_gate)
                    {
                        if (!_acting) return new KickRetireAnswer(KickRetireStatus.Retired, _finished, _last);
                        seen = _wakes;
                    }
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested)
                    {
                        lock (_gate) return new KickRetireAnswer(_acting ? KickRetireStatus.Owed : KickRetireStatus.Retired, _finished, _last);
                    }
                    timer.Change(MonotonicCut.ArmInterval(cut.Remaining(elapsed)), Timeout.InfiniteTimeSpan);
                    lock (_gate)
                    {
                        if (_wakes == seen && _acting) Monitor.Wait(_gate);
                    }
                }
            }
            finally
            {
                withdrawal.Dispose();
                if (timer != null) timer.Dispose();
            }
        }

        private void Attempt(IndependentLaunchRequest launch)
        {
            IndependentLaunchResult result;
            try { result = _launch.LaunchIndependent(launch, CancellationToken.None); }
            catch (Exception) { result = new IndependentLaunchResult(IndependentLaunchDisposition.Unknown, IndependentCreation.Unknown, null, 0, OwnedRefusal.None); }
            lock (_gate)
            {
                _last = result;
                _finished++;
                _acting = false;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        private void Wake(object state)
        {
            lock (_gate)
            {
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }

        // [Constraint] the WorkerLaunchTerms vector of one kicked binding, each value its own element, nothing after.
        private static ImmutableArray<string> Vector(ExecutionBinding binding)
        {
            return ImmutableArray.Create(WorkerLaunchTerms.SharedWorkerMode, binding.Root.Identity, binding.ExecutionId, binding.ActivationId);
        }
    }
}
