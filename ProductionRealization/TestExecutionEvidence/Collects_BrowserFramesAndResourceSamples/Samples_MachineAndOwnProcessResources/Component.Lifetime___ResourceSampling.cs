//◆ Run the independent cadence activity and retain its one original sample until accepted or disclosed.
//◆ Best-known arts: owner-driven stop and join; original-cut admission; honest missingness.
//◇ Minimal sufficiency: sampler receives only sample admission, never RecordCapture closure or job authority.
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
        //◆ Both the one-wake admission gate and the join signal: reset exactly while a wake acts, set otherwise.
        //◇ One state, because the two facts are the same fact - a wake may start only when none is acting, and a
        //◇ join is observed only when none is acting - and a second flag beside it could only ever disagree.
        private readonly ManualResetEventSlim _idle = new ManualResetEventSlim(true);
        //◆ Fixed by Start before the timer is armed and never written again, so the wake path reads them without the
        //◆  lock; every mutable field below is read and written only under _custody.
        private ActivationSnapshot _activation;
        private ISampleAdmission _admission;
        private MonotonicCut _executionCut;
        private CancellationToken _cancellation;
        private TimeSpan _cadence;
        private long _origin;
        private ITimer _timer;
        //◆ The highest logical tick already served or merged into the gap, so one tick is never sampled twice and
        //◆  never counted missing twice.
        private long _lastTick;
        //◆ The last accepted machine sample, which opens the next sample's CPU interval. This caller keeps its own,
        //◆  so another consumer of the same port never shortens this series' interval.
        private MachineSample _previous;
        //◆ The one frozen sample this owner holds and the machine reading it was built from. It is never reread and
        //◆  never replaced by a fresh reading for the same tick: it leaves this slot only when an admission accepts
        //◆  it or definitely refuses it.
        //◇ The reading is held with it because only an accepted sample may open the next CPU interval: if a later
        //◇ attempt accepts this one, that same reading is the interval's raw input, so two consecutive recorded
        //◇ samples always bracket the interval their CpuPercent covers.
        private ResourceSample _pending;
        private MachineSample _pendingMachine;
        //◆ An attempt on the held value is crossing the admission port right now, so nothing about its write is
        //◆  established yet. Only the port crossing sets this: a value composed and owned but never submitted is
        //◆  not in flight, and its interval is a known one with no retained sample.
        private bool _pendingInFlight;
        //◆ An answer left the held value's write unestablished, which stays true for the rest of its life: a later
        //◆  answer saying the sink declined cannot unmake an earlier write that may already have landed.
        private bool _pendingUncertain;
        //◆ The one logical tick this owner currently owns, or Unowned. Ownership is taken before any foreign read
        //◆  of that tick and released only when its interval is accounted, so the owner can always name the tick
        //◆  it is working on - a measurement in progress is not an anonymous hole the closure must guess at.
        //◇ A tick reaching a reading is always at least 1, because a wake serves only ticks above the last served
        //◇ one, so a negative sentinel needs no companion flag.
        private const long Unowned = -1L;
        private long _pendingTick = Unowned;
        //◆ The owned tick's one lost interval has already been accounted by its own settlement, so neither a late
        //◆  answer nor a repeated closure counts it again. Strictly per owned tick: taking ownership clears it and
        //◆  releasing ownership sets it, and the closure sweep never writes it.
        //◇ A claimed tick cannot serve as that guard: serving a tick claims it so the sweep will not call it
        //◇ missing, which happens before anyone knows whether its sample was retained.
        private bool _pendingCounted;
        //◆ The merged gap's three causes, kept distinct and counted with saturation (REQ-008): intervals with no
        //◆  retained sample, readings the port could not establish, and samples of unknown custody.
        private int _missing;
        private int _unreadable;
        private int _uncertain;
        //◆ The whole series could not run because the frozen policy carried no usable cadence.
        private bool _seriesUnavailable;
        //◆ The extent actually observed: the first and last readings at which this series lost knowledge, plus the
        //◆  closure cutoff a caller requested. Absent while nothing has gone missing.
        private ObservationTime _gapFrom;
        private ObservationTime _gapTo;
        private ObservationTime _cutoff;
        private bool _started;
        private bool _stopped;
        private bool _retired;
        //◆ The series' closure has already been accounted for, so wall time after it never becomes more missed
        //◆  intervals however long retirement takes.
        private bool _accounted;

        internal ResourceSampling(IHostObservation observation, IOwnedProcessRead own, TimeProvider time)
        { _observation = observation; _own = own; _time = time; }

        //◆ The contract is on ISeriesControl. Here: the timer is armed last, inside the same critical section that
        //◆  fixes every original value, so no callback can observe a partly initialized Start.
        //◇ No default cadence is invented when the policy failed to resolve, because CaptureTerms.SampleCadence
        //◇ states the omitted-value default belongs to the settings validator, and a cadence this owner made up
        //◇ would be a configuration it does not own (REQ-035).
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
            //◆ One reading stamps where this series was established to be unavailable, so even a series that never
            //◆  ran carries an objectively timed disclosure rather than an untimed one (REQ-005).
            Merge(ClockQuietly(), 0, 0, 0);
            return Answer(CaptureStanding.Degraded, "the frozen evidence policy carries no sample cadence");
        }

        //◆ The contract is on ISeriesControl. Here: the timer is only disabled, never disposed, and no join or
        //◆  Record I/O stands between the request and its answer.
        //◇ Closure accounting takes at most one clock reading to stamp the extent of the intervals the closure
        //◇ leaves unserved. It performs no record I/O and joins nothing, so it cannot be what postpones a stop.
        public SeriesStopAnswer Stop(ObservationTime sourceCutoff)
        {
            ITimer timer;
            bool started;
            lock (_custody)
            {
                started = _started;
                _stopped = true;
                if (sourceCutoff != null) _cutoff = sourceCutoff;
                timer = _timer;
            }
            if (timer != null) timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            if (!started) return new SeriesStopAnswer(CaptureStanding.StopRequested, null);
            AccountClosure();
            return new SeriesStopAnswer(CaptureStanding.StopRequested, ComposeGap());
        }

        //◆ The contract is on ISeriesControl. Here: the join is what Retired rests on, because a disposed timer
        //◆  never establishes that an in-flight admission finished (CONVENTIONS, Activity).
        //◆ Order: dispose, join, disclose the held value, account the rest of the closure, compose. The join comes
        //◆  first so a late acceptance is seen before anything is called lost; the held value is disclosed before
        //◆  the closure sweep so its interval is accounted as the unknown custody it actually is, rather than being
        //◆  swept up as a known missed interval by the sweep that would otherwise reach it first.
        public SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            ITimer timer;
            bool started;
            lock (_custody)
            {
                started = _started;
                timer = _retired ? null : _timer;
                _retired = true;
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

        //◆ A wake is not a tick. Every wake rereads elapsed time from the injected TimeProvider against the one
        //◆  original cuts, so an early wake only rearms, a late wake serves exactly the ticks that are actually due,
        //◆  and an undelivered wake leaves the intervals missing instead of inventing a sample or a timestamp.
        //◆ A lapsed execution cut ends the series here: no further reading is taken, nothing is rearmed, and the
        //◆  callback cannot extend that budget.
        private void Wake(object state)
        {
            lock (_custody)
            {
                if (!_started || _stopped || _retired || _seriesUnavailable || !_idle.IsSet) return;
                _idle.Reset();
            }
            try
            {
                if (_executionCut.Lapsed(Elapsed(_executionCut.EntryTimestamp))) AccountClosure();
                else Serve();
            }
            finally
            {
                lock (_custody) _idle.Set();
            }
        }

        //◆ One wake's whole course: serve the held sample first, then at most one fresh reading for the newest due
        //◆  tick, then rearm. Ticks that came and went without a retained sample are counted as missed intervals;
        //◆  none of them is backfilled with a reading taken now, which would attribute this moment's CPU and memory
        //◆  to an interval nobody observed.
        private void Serve()
        {
            long due = DueTick();
            long served;
            ResourceSample pending;
            lock (_custody)
            {
                served = _lastTick;
                pending = _pending;
            }
            if (due <= served) { Rearm(); return; }
            if (pending != null)
            {
                //◆ The held value's own next attempt, never a fresh reading for the same tick.
                Offer(pending);
                lock (_custody) pending = _pending;
                if (pending != null)
                {
                    //◆ The held sample still owns the series' one pending slot, so the ticks that came due while it
                    //◆  waited are missed intervals, and its one original cut is not extended by this attempt.
                    Note(ClaimThrough(due), 0, 0);
                    Rearm();
                    return;
                }
            }
            //◆ Rechecked after the admission attempt, which may have been held: once stop, retirement or the
            //◆  execution cut has ended the series, no further reading is submitted and the remaining interval is
            //◆  the end of the series rather than a missed one.
            if (Ended()) return;
            Note(ClaimThrough(due - 1), 0, 0);
            //◆ Only a tick this owner actually took is claimed as served. A tick refused because closure arrived
            //◆  first was never read, so it stays unclaimed and the closure sweep charges it.
            if (!TakeSample(due)) return;
            ClaimThrough(due);
            Rearm();
        }

        //◆ One tick's actual observation: this execution's own process membership, read fresh so registration and
        //◆  retirement during the run are followed, then one bounded machine-and-own-process reading over it.
        //◆ Unreadable membership ends this tick as one unavailable reading and nothing else. No sample is composed
        //◆  from a membership nobody established: an empty or host-less Own set would state that this execution
        //◆  owned no processes, or none worth the host, which is a fabricated absence inside required evidence, and
        //◆  it would also open the next CPU interval from a reading this series never retained (REQ-016 O75).
        //◆ Ownership of the tick is taken before any foreign read, in one critical section with the closure test,
        //◆  so no closure can land between them. It answers whether ownership was taken: a tick refused because
        //◆  closure arrived first was never read, and stays the sweep's to charge.
        //◇ The reading has its own cut of one cadence period: this series' named finite budget for one reading, so
        //◇ a tick's bounded and cheap observation can never occupy the interval of the tick after it. It is an
        //◇ internal budget for that read alone and neither extends nor replaces the caller's cut.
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

        //◆ Settle the owned tick whose reading established nothing, as its one unavailable reading, and release
        //◆  it. The settlement decides from this tick's own flag, so a closure that already swept past it while
        //◆  subtracting it as this owner's hole still leaves the reading to be recorded here.
        //◇ The custody the settlement reports is not consulted: a reading that established nothing never crossed
        //◇ the admission port, so its cause is the reading itself.
        private bool SettledUnreadable()
        {
            bool uncertain;
            if (SettleOwnedTick(true, out uncertain)) Note(0, 1, 0);
            return true;
        }

        //◆ Precondition: the caller holds _custody. Release the owned tick and its value: its one interval is
        //◆  accounted, so no later settlement and no sweep subtraction may excuse or charge it again.
        private void ReleaseOwnedTickLocked()
        {
            _pendingTick = Unowned;
            _pendingCounted = true;
            _pending = null;
            _pendingMachine = null;
            _pendingInFlight = false;
            _pendingUncertain = false;
        }

        //◆ Materialize the owned tick's value, and nothing else. The tick is already owned and its accounting
        //◆  state is already that tick's, so this never infers either from the closure's global state: a value
        //◆  composed for an interval the closure deliberately left to this owner must survive to its own
        //◆  settlement.
        //◆ Precondition: the tick is owned and its value slot is empty, which TakeSample established.
        private void Hold(ResourceSample sample, MachineSample machine)
        {
            lock (_custody)
            {
                _pending = sample;
                _pendingMachine = machine;
            }
        }

        //◆ One admission attempt on the held value, under the series' one original cut. An accepted sample leaves
        //◆  the slot and its reading opens the next CPU interval, exactly once. A definite refusal will never
        //◆  become an acceptance, so the slot is released and the interval is accounted as one with no retained
        //◆  sample. Everything else keeps that same frozen value for its next attempt.
        //◆ Nothing established about the write - an Uncertain write, a thrown call, or no answer at all - leaves
        //◆  custody unknown rather than a known loss, and that stays true for the rest of this value's life: a
        //◆  later answer that the sink declined cannot unmake an earlier write that may already have landed
        //◆  (REQ-008).
        //◆ Retirement is this series' final admission closure: no attempt begins after it, because Retire has
        //◆  already accounted this interval. Submitting here afterwards could put a retained tick row in the
        //◆  Record beside a gap stating that same interval kept no sample - a positively false durable claim.
        //◇ A stop request alone does not gate this: Stop halts new wakes but leaves an already held value this
        //◇ owner's duty until Retire, so an attempt already under way settles rather than being abandoned.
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
                || (answer.Write != null && answer.Write.Status == FactWriteStatus.Uncertain);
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
                    //◆ An accepted row ends this interval's account: releasing ownership is what keeps a retained
                    //◆  tick from ever standing beside a gap claiming that same interval kept no sample.
                    ReleaseOwnedTickLocked();
                }
            }
            if (refused) DiscloseHeld(true);
        }

        //◆ Account the owned tick's one lost interval, as unknown custody while any attempt left its write
        //◆  unestablished or is still crossing the port, and as an interval with no retained sample wherever that
        //◆  is established - including a tick owned and measured but never submitted at all.
        //◆ Settlement keys on ownership, not on a materialized value, so a tick whose reading was still in
        //◆  progress is this owner's to settle.
        //◆ Release hands the tick back; a settlement at retirement keeps it owned, so a late acceptance is still
        //◆  seen and still advances the predecessor exactly once.
        private void DiscloseHeld(bool release)
        {
            bool uncertain;
            if (SettleOwnedTick(release, out uncertain))
                Note(uncertain ? 0 : 1, 0, uncertain ? 1 : 0);
        }

        //◆ The one settlement of the owned tick, shared by every path that ends one: it decides whether this call
        //◆  is the one accounting that interval, and advances the accounted mark through the tick, in a single
        //◆  critical section. A closure sweep therefore never observes one without the other, so it can neither
        //◆  charge an interval beside its settlement nor stop subtracting one it has left to be settled.
        //◆ The decision is this owned tick's own flag, never the mark: a sweep that advanced the mark past the
        //◆  tick while subtracting it as this owner's hole deliberately left the interval here to be accounted.
        //◆ Answers whether to record, and reports the custody found, both for the caller to act on outside the
        //◆  lock, because recording reads the clock.
        //◇ ClaimThrough is called while this lock is held, so the mark keeps one authority and the decision and
        //◇ the advance stay one step; no clock, port or record call is made inside.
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

        //◆ Record one merged gap event: its saturating counts, and the extent endpoints from an actual clock
        //◆  reading. An unestablished reading leaves the endpoint absent rather than inventing a coordinate, and a
        //◆  call with nothing to record reads no clock at all, so a series losing no knowledge costs none.
        private void Note(long missing, long unreadable, long uncertain)
        {
            if (missing <= 0 && unreadable <= 0 && uncertain <= 0) return;
            Merge(ClockQuietly(), missing, unreadable, uncertain);
        }

        private void Merge(ObservationTime at, long missing, long unreadable, long uncertain)
        {
            lock (_custody)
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
        }

        //◆ One merged snapshot for the whole series, or none when nothing went missing. The caller's one append is
        //◆  the precondition stated on ISeriesControl; this owner holds no Record authority and appends nothing.
        //◆ The merged kind keeps the three causes distinct rather than upgrading one another (REQ-008): unknown
        //◆  custody outranks an unavailable reading, which outranks a missed interval, and the reason names every
        //◆  cause that actually occurred with its own count. Counts and two endpoints replace an event list, so a
        //◆  long or badly served run cannot grow this disclosure without bound.
        //◆ Observed is the last reading at which knowledge was actually lost, never a fresh stamp taken here, so
        //◆  composing this disclosure makes no observation of its own.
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

        //◆ The extent ends at the requested source cutoff only when that cutoff is an established reading of the
        //◆  same clock domain as the extent's own, and no earlier than it. A foreign or unestablished domain leaves
        //◆  the last actual observation as the end: no tick of one domain is compared with, or retimed into,
        //◆  another, and an extent never ends before it began (REQ-025).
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

        //◆ One stable identity for this series' one disclosure, so the caller's single append has one Record key
        //◆  and no revision or second identity exists to append.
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

        //◆ Counts saturate at the widest value this field holds, so a merged count stays a bounded fact and never
        //◆  wraps into a smaller or negative claim.
        private static int Added(int current, long more)
        {
            if (more <= 0) return current;
            long sum = (long)current + more;
            return sum >= int.MaxValue ? int.MaxValue : (int)sum;
        }

        //◆ The Evidence row key of one logical tick. A retry of the held sample reuses it, so Record converges on
        //◆  that one key instead of giving one observation a second authoritative identity (REQ-029).
        private static string TickIdOf(long tick)
        { return "tick-" + Digits(tick); }

        private static string Digits(long value)
        { return value.ToString(CultureInfo.InvariantCulture); }

        //◆ Carry the port's measured values and their dispositions through unchanged: an Unavailable or Absent
        //◆  reading stays so, and no quantity is recomputed from the ones beside it.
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

        //◆ A sampled process whose exact identity - pid plus birth time - matches the activation's own host
        //◆  participant is recorded as that established identity, role included, rather than being relabelled
        //◆  here. Every other scope member keeps its exact identity under the honest custody category it is known
        //◆  by: a process this execution owns. That category states custody only; it is never read as a named
        //◆  participant, and no role is inferred from an executable name (REQ-015, REQ-016).
        //◇ Its exact pid and birth time are retained precisely so the lifecycle and participant facts that do
        //◇ establish a member's role can supply it later, without this series guessing one now.
        private static ParticipantIdentity IdentityOf(ProcessRef process, ParticipantIdentity host)
        {
            if (process == null) return null;
            if (host != null && process.Pid == host.Pid
                && process.StartTime.UtcTicks == host.StartTime.UtcTicks) return host;
            return new ParticipantIdentity(process.Pid, process.StartTime, "owned-process");
        }

        //◆ Self first, then the scope members this read established.
        private static ImmutableArray<ProcessRef> ProcessesOf(OwnedMembers members)
        {
            ImmutableArray<ProcessRef> scoped = members.Members;
            int scopedCount = scoped.IsDefault ? 0 : scoped.Length;
            ProcessRef[] refs = new ProcessRef[scopedCount + 1];
            refs[0] = members.Self;
            for (int index = 0; index < scopedCount; index++) refs[index + 1] = scoped[index];
            return ImmutableArray.Create(refs);
        }

        //◆ A resolved policy's own configured cadence. A policy that resolved to no configured coverage is a known
        //◆  absence, not a failed resolution: the run still owes its resource series (REQ-016 O75 requires one of
        //◆  every run, independently of optional frame or video coverage), so it samples at the owner's baseline
        //◆  cadence, whose one home is CaptureTerms.DefaultSampleCadenceMilliseconds.
        //◆ Every unknown resolution - invalid, incompatible, unavailable, absent, or resolved without terms -
        //◆  yields no cadence at all. Its configured values are unknown and none of them is invented from the
        //◆  baseline, so the series stays explicitly unavailable (REQ-035).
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

        //◆ Rearm to the next logical boundary, recomputed from elapsed time after the work, so a slow tick shortens
        //◆  the next wait instead of drifting the cadence or shifting the tick numbering. The timer is given no
        //◆  period of its own, so every wake is one this owner asked for.
        private void Rearm()
        {
            long cadence = _cadence.Ticks;
            long into = cadence <= 0 ? 0 : Elapsed(_origin).Ticks % cadence;
            ITimer timer;
            lock (_custody)
            {
                if (_stopped || _retired) return;
                timer = _timer;
            }
            if (timer != null)
                timer.Change(MonotonicCut.ArmInterval(new TimeSpan(cadence - into)), Timeout.InfiniteTimeSpan);
        }

        //◆ The logical tick due now: whole cadence periods since this series' own origin, from the injected
        //◆  TimeProvider. It is derived time, never a count of callbacks delivered.
        private long DueTick()
        {
            long cadence = _cadence.Ticks;
            return cadence <= 0 ? 0 : Elapsed(_origin).Ticks / cadence;
        }

        //◆ The one authority on which logical intervals are accounted. It claims every tick from the last one
        //◆  through `through`, atomically, and answers how many this call is the first to account for; a tick a
        //◆  sample was retained for is claimed with its count ignored. A wake, a disclosure and a closure can run
        //◆  at once, and no interval may be counted twice or left uncounted by any order of them.
        private long ClaimThrough(long through)
        {
            lock (_custody)
            {
                long unserved = through - _lastTick;
                if (unserved <= 0) return 0;
                _lastTick = through;
                return unserved;
            }
        }

        //◆ At the series' first closure - a stop request, a wake that found the execution cut lapsed, or a
        //◆  retirement with no stop - the ticks that came due inside the live window and were never served are
        //◆  missed intervals, counted exactly once. Time after that closure is after the series, so however late
        //◆  retirement is, it adds no interval.
        //◆ One tick inside that range may be this owner's own: a tick it owns and has not yet accounted. That one
        //◆  interval is subtracted from the charge and left to its own settlement, because the owner may still
        //◆  retain its sample; every other tick in the range is charged, so a stalled reading never excuses the
        //◆  intervals above it. The sweep never writes that tick's accounting flag - the interval stays the
        //◆  owner's to settle, exactly once.
        //◇ The subtraction needs the tick to lie strictly above the range's start: an owned tick already claimed
        //◇ as served is below it and was never in this charge, so subtracting it would lose a real missed interval.
        //◇ A single monotone high-water mark cannot express a hole beneath a charged tick, which is why this
        //◇ subtracts rather than lowering the mark.
        //◇ The clock is read before the lock, so no clock or port call is made under _custody.
        private void AccountClosure()
        {
            long target = CappedDueTick();
            long charge = 0;
            lock (_custody)
            {
                if (!_started || _accounted || _seriesUnavailable) return;
                _accounted = true;
                long from = _lastTick;
                if (target > from)
                {
                    charge = target - from;
                    _lastTick = target;
                    if (_pendingTick > from && _pendingTick <= target && !_pendingCounted) charge = charge - 1;
                }
            }
            Note(charge, 0, 0);
        }

        //◆ The highest tick that could be due inside the live window, which the one original execution cut bounds.
        //◆  A wake or a closure observed long after that deadline therefore counts no interval beyond it: the
        //◆  series ended at its budget, and a late callback neither extends it nor invents ticks inside it.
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

        //◇ Elapsed time is read before cancellation, and a withdrawal during the wait answers from the actual join
        //◇ state rather than reporting a join that was never observed.
        private bool Joined(MonotonicCut cut, CancellationToken cancellation)
        {
            TimeSpan elapsed = Elapsed(cut.EntryTimestamp);
            if (cut.Lapsed(elapsed) || cancellation.IsCancellationRequested) return _idle.IsSet;
            try { return _idle.Wait(cut.Remaining(elapsed), cancellation); }
            catch (OperationCanceledException) { return _idle.IsSet; }
        }

        private TimeSpan Elapsed(long from)
        { return Span(from, _time.GetTimestamp()); }

        //◇ A negative reading counts as zero, as the cut's own arithmetic does, so a clock that answers backwards
        //◇ cannot move a tick number or an extent backwards either.
        private TimeSpan Span(long from, long to)
        {
            TimeSpan span = _time.GetElapsedTime(from, to);
            return span < TimeSpan.Zero ? TimeSpan.Zero : span;
        }

        //◇ A fault from an observation or admission call is recorded as missing knowledge and never allowed out of
        //◇ a timer callback: an escaped exception would end the host process, losing the whole run instead of one
        //◇ interval, which is exactly what REQ-047 forbids evidence degradation from doing.
        //◆ The scope is this execution's own, derived from its binding exactly as the run's own lifecycle and line
        //◆  execution derive it; this owner mints no scope or process identity of its own.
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
