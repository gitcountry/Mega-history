//◆ Scope: Run the independent cadence activity and retain its one original sample until accepted or disclosed.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    internal sealed class ResourceSampling : ISeriesControl
    {
        private readonly IHostObservation _observation;
        private readonly IOwnedProcessRead _own;
        private readonly TimeProvider _time;
        private readonly object _custody = new object();
        //◆ Invariant:    The wake gate is reset exactly while one wake acts. The same state decides whether another
        //◆               wake may enter and whether a join was observed.
        private readonly ManualResetEventSlim _idle = new ManualResetEventSlim(true);
        //◆ Invariant:    Start fixes original inputs before arming the timer. Read and write later mutable state only
        //◆               under _custody.
        private ActivationSnapshot _activation;
        private ISampleAdmission _admission;
        private MonotonicCut _executionCut;
        private CancellationToken _cancellation;
        private TimeSpan _cadence;
        private long _origin;
        private ITimer _timer;
        //◆ Invariant:    One monotone high-water mark accounts for due ticks within the frozen sampling window.
        private long _lastTick;
        //◆ Invariant:    The last accepted machine reading opens the next CPU interval. Other port consumers cannot
        //◆               advance this series' predecessor.
        private MachineSample _previous;
        //◆ Invariant:    Keep one frozen sample and its source machine reading until acceptance or definite refusal.
        //◆               Only that reading, if accepted, can open the next CPU interval.
        private ResourceSample _pending;
        private MachineSample _pendingMachine;
        //◆ Invariant:    In-flight custody begins only at the admission port crossing. A held value not offered yet has
        //◆               no retained sample.
        private bool _pendingInFlight;
        //◆ Invariant:    Unknown write custody survives later definite refusals because an earlier attempt may already
        //◆               have landed.
        private bool _pendingUncertain;
        //◆ Invariant:    Own the logical tick before any foreign read and until its interval is accounted. Observed
        //◆               tick numbers start at one, so a negative value means Unowned.
        private const long Unowned = -1L;
        private long _pendingTick = Unowned;
        //◆ Invariant:    Only settlement sets the owned tick's counted flag. A sweep can advance the mark without
        //◆               settling its owned hole.
        private bool _pendingCounted;
        //◆ Invariant:    The merged gap counts missed, unavailable-read and unknown-custody intervals separately, with
        //◆               saturation (REQ-008).
        private int _missing;
        private int _unreadable;
        private int _uncertain;
        private bool _seriesUnavailable;
        //◆ Scope:        The first and last observations of lost knowledge and the requested closure cutoff.
        private ObservationTime _gapFrom;
        private ObservationTime _gapTo;
        private ObservationTime _cutoff;
        private bool _started;
        private bool _stopped;
        private bool _retired;
        //◆ Invariant:    The first closure fixes the last due tick before timer or join work. Its missed intervals
        //◆               are accounted once.
        private long? _closureThrough;
        private bool _accounted;

        internal ResourceSampling(IHostObservation observation, IOwnedProcessRead own, TimeProvider time)
        { _observation = observation; _own = own; _time = time; }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arm the timer after fixing the original inputs under the same lock.
        //◇   Because:    A callback cannot observe partial startup. The settings owner supplies any configured default
        //◇               cadence (REQ-035).
        public CaptureAnswer Start(ActivationSnapshot activation, ISampleAdmission admission, MonotonicCut executionCut,
            CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || admission == null)
                return Answer(CaptureStanding.Refused, "the resource series needs an activation binding and a sink");
            CutEnd end = executionCut.End(Elapsed(executionCut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired)
                return Answer(CaptureStanding.Expired, "the execution cut had already lapsed");
            if (end == CutEnd.Withdrawn)
                return Answer(CaptureStanding.Cancelled, "the caller withdrew before the series started");
            TimeSpan cadence = CadenceOf(activation);
            lock (_custody)
            {
                if (_started || _retired)
                    return Answer(CaptureStanding.Refused, "this resource series was already started");
                if (_stopped)
                    return Answer(CaptureStanding.Refused, "this resource series was stopped before it started");
                _started = true;
                _activation = activation;
                _admission = admission;
                _cancellation = cancellation;
                _executionCut = executionCut;
                _cadence = cadence;
                _origin = _time.GetTimestamp();
                if (cadence <= TimeSpan.Zero) _seriesUnavailable = true;
                else _timer = _time.CreateTimer(Wake, null, MonotonicCut.ArmInterval(cadence),
                    Timeout.InfiniteTimeSpan);
            }
            if (cadence > TimeSpan.Zero) return Answer(CaptureStanding.Started, null);
            //◆ Duty:
            //◆   When:       No cadence was established.
            //◆   Actor:      The series.
            //◆   Do:         Take one actual observation to time the unavailable series disclosure (REQ-005).
            Merge(ClockQuietly(), 0, 0, 0);
            return Answer(CaptureStanding.Degraded, "the frozen evidence policy carries no sample cadence");
        }

        //◆ Duty:
        //◆   Actor:      The series.
        //◆   Do:         Disable the timer and account closure without disposing it, joining work or appending to
        //◆               Record. Read at most one clock observation to stamp missed intervals.
        public SeriesStopAnswer Stop(ObservationTime sourceCutoff)
        {
            bool started;
            lock (_custody)
            {
                started = _started;
                _stopped = true;
                if (started) FreezeClosureThroughLocked();
                if (sourceCutoff != null) _cutoff = sourceCutoff;
                if (_timer != null) _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
            if (!started) return new SeriesStopAnswer(CaptureStanding.StopRequested, null);
            AccountClosure();
            return new SeriesStopAnswer(CaptureStanding.StopRequested, ComposeGap());
        }

        //◆ Duty:
        //◆   Actor:      The series.
        //◆   Do:         Dispose, observe the join, disclose unresolved held custody, then account remaining intervals
        //◆               and compose the gap.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe a late admission before disclosing loss.
        //◇   Because:    A late acceptance can settle the original. An unjoined held value must keep its own custody
        //◇               classification rather than become a known missed interval.
        public SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer timer;
            bool started;
            lock (_custody)
            {
                started = _started;
                timer = _retired ? null : _timer;
                _retired = true;
                if (started) FreezeClosureThroughLocked();
                _timer = null;
            }
            if (timer != null) timer.Dispose();
            if (!started) return new SeriesStopAnswer(CaptureStanding.Retired, null);
            bool joined = Joined(cut, cancellation);
            DiscloseHeld(false);
            AccountClosure();
            GapFact gap = ComposeGap();
            if (joined) return new SeriesStopAnswer(CaptureStanding.Retired, gap);
            CutEnd end = cut.End(Elapsed(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            CaptureStanding unjoined = end == CutEnd.Expired ? CaptureStanding.Expired
                : end == CutEnd.Withdrawn ? CaptureStanding.Cancelled : CaptureStanding.Owed;
            return new SeriesStopAnswer(unjoined, gap);
        }

        //◆ Invariant:    Each wake uses elapsed time and the original execution cut. Early wakes only rearm, late wakes
        //◆               serve actual due ticks, and an expired cut permits neither new reads nor rearming.
        private void Wake(object state)
        {
            lock (_custody)
            {
                if (!_started || _stopped || _retired || _seriesUnavailable || !_idle.IsSet) return;
                _idle.Reset();
            }
            bool rearm = false;
            try
            {
                if (_executionCut.Lapsed(Elapsed(_executionCut.EntryTimestamp))) AccountClosure();
                else rearm = Serve();
            }
            finally
            {
                CompleteWake(rearm);
            }
        }

        //◆ Duty:
        //◆   Actor:      The wake.
        //◆   Do:         Offer the held sample, then take at most one fresh reading for the newest due tick. Count
        //◆               unserved ticks as missing without backfilling. Return whether the series can rearm.
        private bool Serve()
        {
            long due = DueTick();
            long served;
            ResourceSample pending;
            lock (_custody)
            {
                served = _lastTick;
                pending = _pending;
            }
            if (due <= served) return true;
            if (pending != null)
            {
                Offer(pending);
                lock (_custody) pending = _pending;
                if (pending != null)
                {
                    Note(ClaimThrough(due), 0, 0);
                    return true;
                }
            }
            if (Ended()) return false;
            Note(ClaimThrough(due - 1), 0, 0);
            if (!TakeSample(due)) return false;
            ClaimThrough(due);
            return true;
        }

        //◆ Duty:
        //◆   Actor:      The series.
        //◆   Do:         Own the tick under the closure lock before foreign calls. Read own-process membership fresh,
        //◆               then request one bounded machine and own-process reading.
        //◆ BoundInference:
        //◆   From:       Unreadable or host-less membership.
        //◆   Warrants:   One unavailable reading with no sample and no new CPU predecessor (REQ-016 O75).
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the reading a one-cadence cut.
        //◇   Because:    This internal budget bounds the read and neither extends nor replaces the caller's cut.
        private bool TakeSample(long tick)
        {
            lock (_custody)
            {
                if (_stopped || _retired) return false;
                _pendingTick = tick;
                _pendingCounted = false;
                _pending = null;
                _pendingMachine = null;
                _pendingInFlight = false;
                _pendingUncertain = false;
            }
            OwnedMembers members = ReadMembersQuietly();
            if (members == null || members.Self == null) return SettledUnreadable();
            MachineSample previous;
            lock (_custody) previous = _previous;
            MonotonicCut readCut = new MonotonicCut(_time.GetTimestamp(), _cadence);
            MachineSampleResult result = SampleQuietly(ProcessesOf(members), previous, readCut);
            if (result == null || result.Status != ReadingStatus.Found || result.Sample == null)
                return SettledUnreadable();
            ResourceSample sample = Compose(TickIdOf(tick), result.Sample, _activation.Host);
            Hold(sample, result.Sample);
            Offer(sample);
            return true;
        }

        //◆ Duty:
        //◆   Actor:      The tick settlement.
        //◆   Do:         Record one unavailable reading and release ownership even when closure already swept past the
        //◆               tick. Classify it by the reading because it never reached admission.
        private bool SettledUnreadable()
        {
            bool uncertain;
            if (SettleOwnedTick(true, out uncertain)) Note(0, 1, 0);
            return true;
        }

        //◆ Precondition:
        //◆   Requires:   Hold _custody when releasing an accounted tick and its value.
        //◆   By:         The caller.
        private void ReleaseOwnedTickLocked()
        {
            _pendingTick = Unowned;
            _pendingCounted = true;
            _pending = null;
            _pendingMachine = null;
            _pendingInFlight = false;
            _pendingUncertain = false;
        }

        //◆ Precondition:
        //◆   Requires:   The tick is already owned and its value slot is empty.
        //◆   By:         The caller.
        //◆ Invariant:    Materializing the value keeps its tick and accounting status, including a tick left to settle
        //◆               after closure.
        private void Hold(ResourceSample sample, MachineSample machine)
        {
            lock (_custody)
            {
                _pending = sample;
                _pendingMachine = machine;
            }
        }

        //◆ Duty:
        //◆   Actor:      The series.
        //◆   Do:         Try the frozen value under the original cut. Release it on acceptance or definite refusal,
        //◆               otherwise retain it. Only accepted readings advance the predecessor.
        //◆ Invariant:    An Uncertain or unanswered write remains unknown even after a later negative answer (REQ-008).
        //◆ Duty:
        //◆   Actor:      The series.
        //◆   Do:         Refuse any new admission after retirement. After a stop request alone, let owned work settle.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Close admission at retirement.
        //◇   Because:    An interval already disclosed as a known miss cannot later acquire a retained sample row.
        private void Offer(ResourceSample sample)
        {
            lock (_custody)
            {
                if (_retired || _pending != sample) return;
                _pendingInFlight = true;
            }
            SampleAdmissionAnswer answer = null;
            bool faulted = false;
            try { answer = _admission.Admit(sample, _executionCut, _cancellation); }
            catch (Exception) { faulted = true; }
            bool answered = !faulted && answer != null;
            bool unestablished = !answered
                || (answer.Write != null && answer.Write.Status == FactWriteStatus.Uncertain)
                || (answer.Standing == SampleAdmissionStanding.Owed && answer.Write == null);
            bool accepted = answered && answer.Standing == SampleAdmissionStanding.Written && !unestablished;
            bool refused = answered && answer.Standing == SampleAdmissionStanding.Refused;
            lock (_custody)
            {
                _pendingInFlight = false;
                if (_pending != sample) return;
                if (unestablished) _pendingUncertain = true;
                if (accepted)
                {
                    if (_pendingMachine != null) _previous = _pendingMachine;
                    ClaimThrough(_pendingTick);
                    ReleaseOwnedTickLocked();
                }
            }
            if (refused) DiscloseHeld(true);
        }

        //◆ BoundInference:
        //◆   From:       The owned tick's settlement.
        //◆   Warrants:   Unknown custody covers an active or previously unsettled write; a never-submitted or
        //◆               definitely refused sample is a known miss.
        //◆ Invariant:    Retirement can account a tick while leaving its ownership active, so a late acceptance still
        //◆               opens the next interval once.
        private void DiscloseHeld(bool release)
        {
            bool uncertain;
            if (SettleOwnedTick(release, out uncertain))
                Note(uncertain ? 0 : 1, 0, uncertain ? 1 : 0);
        }

        //◆ Invariant:    Choose the one settlement and advance the mark under the same lock, using the owned tick's
        //◆               flag even if closure swept past it.
        //◆ Duty:
        //◆   Actor:      The settlement caller.
        //◆   Do:         Record the custody outcome after releasing the lock. Keep clock and port reads outside the
        //◆               state section.
        private bool SettleOwnedTick(bool release, out bool uncertain)
        {
            lock (_custody)
            {
                uncertain = _pendingUncertain || _pendingInFlight;
                if (_pendingTick < 0) return false;
                bool first = !_pendingCounted;
                _pendingCounted = true;
                ClaimThrough(_pendingTick);
                if (release) ReleaseOwnedTickLocked();
                return first;
            }
        }

        //◆ Invariant:    Use actual clock observations to stamp gap events. An unavailable observation leaves an
        //◆               endpoint unestablished. With nothing to record, do not read the clock.
        private void Note(long missing, long unreadable, long uncertain)
        {
            if (missing <= 0 && unreadable <= 0 && uncertain <= 0) return;
            Merge(ClockQuietly(), missing, unreadable, uncertain);
        }

        private void Merge(ObservationTime at, long missing, long unreadable, long uncertain)
        {
            lock (_custody) MergeLocked(at, missing, unreadable, uncertain);
        }

        private void MergeLocked(ObservationTime at, long missing, long unreadable, long uncertain)
        {
            _missing = Added(_missing, missing);
            _unreadable = Added(_unreadable, unreadable);
            _uncertain = Added(_uncertain, uncertain);
            if (at != null)
            {
                if (_gapFrom == null) _gapFrom = at;
                _gapTo = at;
            }
        }

        //◆ BoundInference:
        //◆   From:       The series' one merged gap.
        //◆   Warrants:   Unknown custody outranks unavailable reading, then missed intervals. The reason retains
        //◆               each saturated count. Observed is the last loss observation merged into this snapshot.
        //◆ Scope:        Compose the snapshot without a clock read. Capture owns the append.
        private GapFact ComposeGap()
        {
            int missing;
            int unreadable;
            int uncertain;
            bool unavailable;
            ObservationTime from;
            ObservationTime to;
            ObservationTime cutoff;
            lock (_custody)
            {
                missing = _missing;
                unreadable = _unreadable;
                uncertain = _uncertain;
                unavailable = _seriesUnavailable;
                from = _gapFrom;
                to = _gapTo;
                cutoff = _cutoff;
            }
            if (missing == 0 && unreadable == 0 && uncertain == 0 && !unavailable) return null;
            GapKind kind = uncertain > 0 ? GapKind.Unknown
                : unavailable || unreadable > 0 ? GapKind.Unavailable : GapKind.Missing;
            ObservationTime last = to != null ? to : from;
            ObservationTime end = EndOf(last, cutoff);
            string reason = Reason(missing, unreadable, uncertain, unavailable);
            return new GapFact(GapIdentity(), "ResourceSeries", EvidenceSourceKind.ResourceSeries, kind, reason,
                null, null,
                new MissingExtent(from, end, end == cutoff && cutoff != null
                    ? "the series closed at the requested source cutoff"
                    : "the extent ends at the last reading this series actually established"),
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null), last);
        }

        //◆ Invariant:    Only an established cutoff in the extent's own clock domain and at or after its last
        //◆               observation may bound its end (REQ-025).
        private static ObservationTime EndOf(ObservationTime last, ObservationTime cutoff)
        {
            if (last == null || cutoff == null) return last;
            if (!SameDomain(last.ClockDomain, cutoff.ClockDomain)) return last;
            return cutoff.ReceiptTick >= last.ReceiptTick ? cutoff : last;
        }

        private static bool SameDomain(string left, string right)
        {
            return !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right) && string.Equals(left, right);
        }

        //◆ Invariant:    The series has one stable gap key and no revision or second identity.
        private string GapIdentity()
        {
            ExecutionBinding binding = _activation == null ? null : _activation.Binding;
            return "resource-gap-" + (binding == null ? "unbound" : binding.ExecutionId);
        }

        private static string Reason(int missing, int unreadable, int uncertain, bool unavailable)
        {
            string text = "resource series:";
            if (unavailable) text = text + " no sample cadence in the frozen evidence policy;";
            if (missing > 0) text = text + " missed intervals " + Digits(missing) + ";";
            if (unreadable > 0) text = text + " unreadable readings " + Digits(unreadable) + ";";
            if (uncertain > 0) text = text + " samples of unknown custody " + Digits(uncertain) + ";";
            return text;
        }

        private static int Added(int current, long more)
        {
            if (more <= 0) return current;
            long sum = (long)current + more;
            return sum >= int.MaxValue ? int.MaxValue : (int)sum;
        }

        //◆ Invariant:    A logical tick's Evidence key is stable across retries (REQ-029).
        private static string TickIdOf(long tick)
        { return "tick-" + Digits(tick); }

        private static string Digits(long value)
        { return value.ToString(CultureInfo.InvariantCulture); }

        //◆ Invariant:    Preserve measured values and dispositions as supplied. Do not derive a quantity from adjacent
        //◆               fields.
        private static ResourceSample Compose(string tickId, MachineSample machine, ParticipantIdentity host)
        {
            ImmutableArray<OwnProcessSample> own = machine.Own;
            ProcessResources[] rows = new ProcessResources[own.IsDefault ? 0 : own.Length];
            for (int index = 0; index < rows.Length; index++)
            {
                OwnProcessSample row = own[index];
                rows[index] = new ProcessResources(IdentityOf(row.Process, host), row.CpuPercentOfMachine,
                    row.ProcessorTime, row.PrivateBytes, row.IoReadBytes, row.IoWriteBytes);
            }
            return new ResourceSample(tickId, machine.CpuPercent, machine.CpuBusyTime, machine.CpuCapacityTime,
                machine.MemoryInUseBytes, machine.MemoryAvailableBytes, machine.FreeDiskBytes,
                ImmutableArray.Create(rows), machine.Observed);
        }

        //◆ BoundInference:
        //◆   From:       PID and birth time match the activation's host participant.
        //◆   Warrants:   Keep the established host identity and role.
        //◆ BoundInference:
        //◆   From:       Any other observed owned member.
        //◆   Warrants:   Keep exact PID and birth time as custody evidence. A process name supplies no participant or
        //◆               role (REQ-015, REQ-016).
        //◆   LeavesOpen: The role that later lifecycle facts might establish.
        private static ParticipantIdentity IdentityOf(ProcessRef process, ParticipantIdentity host)
        {
            if (process == null) return null;
            if (host != null && process.Pid == host.Pid
                && process.StartTime.UtcTicks == host.StartTime.UtcTicks) return host;
            return new ParticipantIdentity(process.Pid, process.StartTime, "owned-process");
        }

        private static ImmutableArray<ProcessRef> ProcessesOf(OwnedMembers members)
        {
            ImmutableArray<ProcessRef> scoped = members.Members;
            int scopedCount = scoped.IsDefault ? 0 : scoped.Length;
            ProcessRef[] refs = new ProcessRef[scopedCount + 1];
            refs[0] = members.Self;
            for (int index = 0; index < scopedCount; index++) refs[index + 1] = scoped[index];
            return ImmutableArray.Create(refs);
        }

        //◆ BoundInference:
        //◆   From:       Resolved policy.
        //◆   Warrants:   Use its frozen cadence.
        //◆ BoundInference:
        //◆   From:       Known absence of configured coverage.
        //◆   Warrants:   Use the owned baseline because every run owes resource samples (REQ-016 O75).
        //◆ BoundInference:
        //◆   From:       An unknown or incomplete resolution.
        //◆   Warrants:   No cadence and an unavailable series. The baseline supplies no unknown configured value
        //◆               (REQ-035).
        private static TimeSpan CadenceOf(ActivationSnapshot activation)
        {
            FrozenPolicyResolution policy = activation.Policy;
            if (policy == null) return TimeSpan.Zero;
            if (policy.Kind == FrozenPolicyKind.NoConfiguredCoverage)
                return new TimeSpan(CaptureTerms.DefaultSampleCadenceMilliseconds * TimeSpan.TicksPerMillisecond);
            if (policy.Kind != FrozenPolicyKind.Resolved || policy.Terms == null || policy.Terms.Capture == null)
                return TimeSpan.Zero;
            return policy.Terms.Capture.SampleCadence;
        }

        //◆ Invariant:    The next arm and release of wake ownership share the same lock as stop and retirement.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Restore idle before arming the owned one-shot timer. Set its due delay from elapsed cadence.
        //◇   Because:    A newly eligible wake finds the series idle. A slow tick does not shift the cadence.
        private void CompleteWake(bool rearm)
        {
            lock (_custody)
            {
                _idle.Set();
                if (!rearm || _stopped || _retired || _timer == null) return;
                long now = _time.GetTimestamp();
                if (_executionCut.Lapsed(Span(_executionCut.EntryTimestamp, now))) return;
                long into = Span(_origin, now).Ticks % _cadence.Ticks;
                TimeSpan delay = new TimeSpan(_cadence.Ticks - into);
                _timer.Change(MonotonicCut.ArmInterval(delay), Timeout.InfiniteTimeSpan);
            }
        }

        private long DueTick()
        {
            long cadence = _cadence.Ticks;
            return cadence <= 0 ? 0 : Elapsed(_origin).Ticks / cadence;
        }

        //◆ Invariant:    Claim all intervals through the requested tick atomically and return the newly claimed count.
        //◆               An admitted wake cannot advance the mark past the frozen closure.
        //◆               A caller with a retained sample ignores that count instead of recording a gap.
        private long ClaimThrough(long through)
        {
            lock (_custody)
            {
                if (_closureThrough.HasValue) through = Math.Min(through, _closureThrough.Value);
                long unserved = through - _lastTick;
                if (unserved <= 0) return 0;
                _lastTick = through;
                return unserved;
            }
        }

        //◆ Duty:
        //◆   Actor:      The series.
        //◆   Do:         On first stop, execution-cut lapse or retirement, count unserved due ticks once through the
        //◆               live window. Subtract the pending tick only if it is inside the newly charged range and still
        //◆               unsettled.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the swept high-water mark and subtract the owned hole.
        //◇   Because:    An earlier owned tick may settle later while higher ticks are already charged. The sweep never
        //◇               sets the owned tick's flag.
        //◆ Invariant:    A positive closure claim and its loss become visible together. Read the optional stamp
        //◆               outside the lock before that claim. A racing loser does not merge its stamp.
        private void AccountClosure()
        {
            long target;
            lock (_custody)
            {
                if (!_started || _accounted || _seriesUnavailable) return;
                target = FreezeClosureThroughLocked();
                if (ClosureChargeLocked(target) == 0)
                {
                    _accounted = true;
                    _lastTick = Math.Max(_lastTick, target);
                    return;
                }
            }

            ObservationTime observed = ClockQuietly();
            lock (_custody)
            {
                if (_accounted) return;
                long charge = ClosureChargeLocked(target);
                _accounted = true;
                _lastTick = Math.Max(_lastTick, target);
                if (charge > 0) MergeLocked(observed, charge, 0, 0);
            }
        }

        private long FreezeClosureThroughLocked()
        {
            if (!_closureThrough.HasValue) _closureThrough = CappedDueTick();
            return _closureThrough.Value;
        }

        private long ClosureChargeLocked(long target)
        {
            if (target <= _lastTick) return 0;
            long charge = target - _lastTick;
            if (_pendingTick > _lastTick && _pendingTick <= target && !_pendingCounted) charge--;
            return charge;
        }

        //◆ Invariant:    The original execution cut bounds the last logical tick in both wake and closure, even when
        //◆               observed late.
        private long CappedDueTick()
        {
            long cadence = _cadence.Ticks;
            if (cadence <= 0) return 0;
            long live = _executionCut.Bound.Ticks - Span(_executionCut.EntryTimestamp, _origin).Ticks;
            long cap = live <= 0 ? 0 : live / cadence;
            long due = DueTick();
            return due < cap ? due : cap;
        }

        private bool Ended()
        {
            bool closed;
            lock (_custody) closed = _stopped || _retired;
            return closed || _executionCut.Lapsed(Elapsed(_executionCut.EntryTimestamp));
        }

        //◆ Invariant:    Observe elapsed time before cancellation. A withdrawal during the wait reports only the actual
        //◆               join state.
        private bool Joined(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = Elapsed(cut.EntryTimestamp);
            if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested) return _idle.IsSet;
            try { return _idle.Wait(cut.Remaining(elapsed), cancellation); }
            catch (OperationCanceledException) { return _idle.IsSet; }
        }

        private TimeSpan Elapsed(long from)
        { return Span(from, _time.GetTimestamp()); }

        private TimeSpan Span(long from, long to)
        {
            TimeSpan span = _time.GetElapsedTime(from, to);
            return span < TimeSpan.Zero ? TimeSpan.Zero : span;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Contain received observation and admission failures in the wake.
        //◇   Because:    An escaped callback failure can end the host. Record missing knowledge rather than letting
        //◇               evidence degradation interrupt execution (REQ-047).
        //◆ Scope:
        //◆   Covers:     This execution's owned process scope, derived from its accepted binding.
        //◆   Excludes:   Minting a process identity or scope.
        private OwnedMembers ReadMembersQuietly()
        {
            try
            {
                return _own.ReadMembers(new OwnedScope(_activation.Binding.ExecutionId, OwnedScopeKind.Execution));
            }
            catch (Exception) { return null; }
        }

        private MachineSampleResult SampleQuietly(ImmutableArray<ProcessRef> processes, MachineSample previous,
            MonotonicCut cut)
        {
            StorageRoot root = _activation.Binding.Root;
            try
            {
                return _observation.SampleMachine(new MachineSampleRequest(root == null ? null : root.Identity,
                    processes, previous, cut), _cancellation);
            }
            catch (Exception) { return null; }
        }

        private ObservationTime ClockQuietly()
        {
            ClockReading reading;
            try { reading = _observation.ReadClock(); }
            catch (Exception) { return null; }
            return reading == null ? null : reading.Observed;
        }

        private static CaptureAnswer Answer(CaptureStanding standing, string reason)
        { return new CaptureAnswer(standing, null, RecordFault.None, reason); }
    }
}
