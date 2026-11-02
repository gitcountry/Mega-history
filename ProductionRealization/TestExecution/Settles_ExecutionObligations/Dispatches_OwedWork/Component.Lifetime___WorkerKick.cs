//◆ Own one nonblocking independent worker launch attempt through its actual native retirement.
//◆ Best-known arts: explicit activity ownership; bounded launch; control separate from background completion.
//◇ Minimal sufficiency: no waiter thread follows the worker to job completion and no permanent wake service is added.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Lifetime: at most one launch activity, started by the one admitted kick and ending by itself once its
    //◆  launch call returned; construction starts nothing. Kick is a memory step under one monitor that never waits
    //◆  for the native call. The attempt carries its own cut, stamped once at admission from the configured launch
    //◆  budget on the received clock, never the caller's ending-pass cut, which may already have lapsed
    //◆  (IndependentLaunchRequest: stamped by the caller when it admitted the attempt).
    //◆ This owner retains only its own launch call and what that call reported. It never adopts, intervenes in,
    //◆  kills, waits for or observes the independent worker's own work, and that call's native tail belongs to the
    //◆  acquisition owner, which the process root retires separately.
    internal sealed class WorkerKick : IWorkKick, IKickRetirement
    {
        //◆ The only role this owner can establish for the process its launch call created: the shared worker it
        //◆  asked for, never a host, runner or encoder identity it did not observe.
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

        //◆ Admitted is answered at most once, so no second shared worker is launched; an acting or spent attempt
        //◆  answers Busy, which admits nothing and claims no settlement, and the bounded sweep owns the work a
        //◆  Busy or unlaunched kick leaves behind.
        //◆ Refused names a request with no execution to hand over, or an idle bound the operator command cannot
        //◆  carry, each decided before admission so a malformed request never spends the one attempt.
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
                //◆ A creation that never started submitted nothing, so no attempt is recorded and a later kick or
                //◆  the sweep can still hand this work over.
                try { activity.Start(); }
                catch (Exception) { _attemptRequest = null; throw; }
                _attempt = activity;
            }
            return new KickAnswer(KickStatus.Admitted);
        }

        //◆ Closes admission, then observes this exact activity's actual end within the caller's own cut, elapsed
        //◆  first. Retired carries what the launch call reported; an activity still acting keeps the call owed with
        //◆  an unestablished effect and no invented identity, because a timed return is not an ended call.
        //◆ Repeated calls are safe and no later kick is admitted.
        public KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Thread attempt;
            lock (_gate)
            {
                _closed = true;
                attempt = _attempt;
            }
            //◆ No attempt was ever admitted, so this owner holds no launch call and nothing is owed.
            if (attempt == null) return new KickRetireAnswer(KickRetireStatus.Retired, ObservedEffect.None, null);
            CutEnd before = End(cut, cancellation);
            //◆ A lapsed or withdrawn request still reads the activity's actual state without waiting, so a call
            //◆  that already ended is reported ended rather than owed.
            TimeSpan wait = before == CutEnd.None
                ? cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)) : TimeSpan.Zero;
            if (attempt.Join(wait)) return Reported();
            return new KickRetireAnswer(StatusOf(End(cut, cancellation)), ObservedEffect.Unknown, null);
        }

        //◆ The one launch call of this owner. Its exception leaves the attempt unestablished rather than ending
        //◆  this activity unobserved, and no second call is made.
        private void RunAttempt()
        {
            IndependentLaunchRequest attempt;
            lock (_gate) attempt = _attemptRequest;
            IndependentLaunchResult result = null;
            try { result = _launch.LaunchIndependent(attempt, CancellationToken.None); }
            catch (Exception) { }
            lock (_gate) { _result = result; }
        }

        //◆ Whether a worker was launched is read from the call's observed creation, never from its disposition
        //◆  alone: an expired or withdrawn attempt that created a process still created one, and an identity it
        //◆  could not read is left absent.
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
            //◆ Nothing was created: a failed creation is a failed effect, while a refusal or an end before
            //◆  creation attempted none.
            return new KickRetireAnswer(KickRetireStatus.Retired,
                result.Disposition == IndependentLaunchDisposition.Failed
                    ? ObservedEffect.Failed : ObservedEffect.None, null);
        }

        //◆ The operator's shared-worker command for this exact execution, with that execution's own root and
        //◆  identities, and this attempt's one cut. The caller's frozen idle bound is carried as the optional
        //◆  IDLE_MS; an absent one is omitted, which selects the worker's documented idle default
        //◆  (COMMAND-LINE). This owner freezes no bound of its own and reads no setting to supply one.
        private IndependentLaunchRequest Attempt(ExecutionBinding binding, TimeSpan? idleBound)
        {
            ImmutableArray<string> command = idleBound.HasValue
                ? ImmutableArray.Create(WorkerLaunchTerms.SharedWorkerMode, binding.Root.Identity,
                    binding.ExecutionId, binding.ActivationId, Decimal(idleBound.Value))
                : ImmutableArray.Create(WorkerLaunchTerms.SharedWorkerMode, binding.Root.Identity,
                    binding.ExecutionId, binding.ActivationId);
            return new IndependentLaunchRequest(command, new MonotonicCut(_time.GetTimestamp(), _launchBudget));
        }

        //◆ Whether the command can carry this bound exactly as the shared-worker argument grammar admits it: a
        //◆  nonnegative whole number of milliseconds (COMMAND-LINE IDLE_MS). A finer bound is refused rather
        //◆  than rounded, because a rounded value is not the one its caller froze. The grammar's own ceiling
        //◆  needs no arm here: it is long.MaxValue / TimeSpan.TicksPerMillisecond, which no TimeSpan exceeds.
        private static bool Expressible(TimeSpan? idleBound)
        {
            if (!idleBound.HasValue) return true;
            long ticks = idleBound.Value.Ticks;
            return ticks >= 0 && ticks % TimeSpan.TicksPerMillisecond == 0;
        }

        //◆ Invariant decimal milliseconds, so the command this owner writes does not depend on the launching
        //◆  host's culture and the worker parses back the very value its caller froze.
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
