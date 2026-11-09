//◆ Scope: Own one nonblocking independent worker launch attempt through its actual native retirement.
//◆ Best-known arts: explicit activity ownership; bounded launch; control separate from background completion.
//◇ Minimal sufficiency: no waiter thread follows the worker to job completion and no permanent wake service is added.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Invariant:    Admit at most one launch activity. Its cut starts once at admission from the configured launch
    //◆               budget. Kick never waits for the native call.
    internal sealed class WorkerKick : IWorkKick, IKickRetirement
    {
        private const string SharedWorkerRole = "shared-worker";
        private readonly IIndependentLaunch _launch;
        private readonly TimeSpan _launchBudget;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private IndependentLaunchRequest _attemptRequest;
        private Thread _attempt;
        private IndependentLaunchResult _result;
        private bool _closed;

        internal WorkerKick(IIndependentLaunch launch, TimeSpan launchBudget, TimeProvider time)
        {
            _launch = launch;
            _launchBudget = launchBudget;
            _time = time;
        }

        public KickAnswer Kick(KickRequest request)
        {
            if (request == null || request.Binding == null) return new KickAnswer(KickStatus.Refused);
            ExecutionBinding binding = request.Binding;
            if (binding.Root == null || string.IsNullOrEmpty(binding.Root.Identity)
                || string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId))
                return new KickAnswer(KickStatus.Refused);
            if (!Expressible(request.WorkerIdleBound)) return new KickAnswer(KickStatus.Refused);
            lock (_gate)
            {
                if (_closed) return new KickAnswer(KickStatus.Closed);
                if (_attempt != null) return new KickAnswer(KickStatus.Busy);
                _attemptRequest = Attempt(binding, request.WorkerIdleBound);
                var activity = new Thread(RunAttempt) { IsBackground = true, Name = "Mega owed-work kick launch" };
                //◆ BoundInference:
                //◆   From:       Activity creation did not start.
                //◆   Warrants:   No attempt was spent. A later kick or sweep can still hand off this work.
                try { activity.Start(); }
                catch (Exception) { _attemptRequest = null; throw; }
                _attempt = activity;
            }
            return new KickAnswer(KickStatus.Admitted);
        }

        public KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Thread attempt;
            lock (_gate)
            {
                _closed = true;
                attempt = _attempt;
            }
            if (attempt == null) return new KickRetireAnswer(KickRetireStatus.Retired, ObservedEffect.None, null);
            CutEnd before = End(cut, cancellation);
            //◆ Invariant:    Observe an already ended activity even when this retirement call can no longer wait.
            TimeSpan wait = before == CutEnd.None
                ? cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)) : TimeSpan.Zero;
            if (attempt.Join(wait)) return Reported();
            return new KickRetireAnswer(StatusOf(End(cut, cancellation)), ObservedEffect.Unknown, null);
        }

        //◆ Invariant:    One launch call. An exception leaves its effect unestablished.
        private void RunAttempt()
        {
            IndependentLaunchRequest attempt;
            lock (_gate) attempt = _attemptRequest;
            IndependentLaunchResult result = null;
            try { result = _launch.LaunchIndependent(attempt, CancellationToken.None); }
            catch (Exception) { }
            lock (_gate) { _result = result; }
        }

        //◆ Invariant:    Classify creation from the reported effect, even after expiry or withdrawal. An unestablished
        //◆               identity stays absent.
        private KickRetireAnswer Reported()
        {
            IndependentLaunchResult result;
            lock (_gate) result = _result;
            if (result == null || result.Creation == IndependentCreation.Unknown)
                return new KickRetireAnswer(KickRetireStatus.Retired, ObservedEffect.Unknown, null);
            if (result.Creation == IndependentCreation.Created)
                return new KickRetireAnswer(KickRetireStatus.Retired, ObservedEffect.Observed,
                    Worker(result.Process));
            if (result.Creation == IndependentCreation.CreatedIdentityUnknown)
                return new KickRetireAnswer(KickRetireStatus.Retired, ObservedEffect.Observed, null);
            return new KickRetireAnswer(KickRetireStatus.Retired,
                result.Disposition == IndependentLaunchDisposition.Failed
                    ? ObservedEffect.Failed : ObservedEffect.None, null);
        }

        //◆ Invariant:    Carry the caller's frozen idle bound as IDLE_MS. Absence selects the shared-worker command
        //◆               default.
        private IndependentLaunchRequest Attempt(ExecutionBinding binding, TimeSpan? idleBound)
        {
            ImmutableArray<string> command = idleBound.HasValue
                ? ImmutableArray.Create(WorkerLaunchTerms.SharedWorkerMode, binding.Root.Identity,
                    binding.ExecutionId, binding.ActivationId, Decimal(idleBound.Value))
                : ImmutableArray.Create(WorkerLaunchTerms.SharedWorkerMode, binding.Root.Identity,
                    binding.ExecutionId, binding.ActivationId);
            return new IndependentLaunchRequest(command, new MonotonicCut(_time.GetTimestamp(), _launchBudget));
        }

        //◆ Invariant:    Refuse idle bounds that cannot round-trip as nonnegative whole milliseconds.
        private static bool Expressible(TimeSpan? idleBound)
        {
            if (!idleBound.HasValue) return true;
            long ticks = idleBound.Value.Ticks;
            return ticks >= 0 && ticks % TimeSpan.TicksPerMillisecond == 0;
        }

        private static string Decimal(TimeSpan idleBound)
        {
            return (idleBound.Ticks / TimeSpan.TicksPerMillisecond).ToString(CultureInfo.InvariantCulture);
        }

        private static ParticipantIdentity Worker(ProcessRef worker)
        {
            return worker == null ? null : new ParticipantIdentity(worker.Pid, worker.StartTime, SharedWorkerRole);
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static KickRetireStatus StatusOf(CutEnd end)
        {
            if (end == CutEnd.Expired) return KickRetireStatus.Expired;
            return end == CutEnd.Withdrawn ? KickRetireStatus.Cancelled : KickRetireStatus.Owed;
        }
    }
}
