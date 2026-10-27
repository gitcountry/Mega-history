// ◆ Samples at the frozen cadence and queues samples for submission; a missed tick is a gap, never a block.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] Lifetime: the tick is this activity's own work: ISeriesControl's operation is the activity itself,
    //   so the loop implements it and no Protocol forwards to it (CHECKS, Activity); its schedule arithmetic is
    //   CadenceSchedule's. Each tick passes the loop's last successful sample as Previous (a failed tick changes
    //   nothing), so every stored CPU value covers the interval since the loop's previous successful sample (stored or
    //   not; a lost batch is a gap, not a longer interval); only the series' first sample has CPU Unavailable. Each
    //   tick reads IOwnedProcessRead.ReadMembers(the execution's scope) and samples Self plus the current Members (so
    //   the set follows registration and retirement); a member whose reading fails stays in the sample as Unavailable,
    //   never dropped; an absent Self (its identity unreadable at that read, or the members read failed) is an explicit
    //   gap for this host in that sample (REQ-016), never a fabricated Self entry and never a block. Machine processes
    //   outside that set are never sampled. The tick then calls QueueSamples with a taken sample and QueueSamplingGap
    //   once per fact it established (MissedScheduledInterval, SelfUnestablished, or SampleReadUnestablished with no
    //   sample), all on this thread; a counter Unavailable inside a taken sample, the first CPU included, is no gap.
    // [Constraint] Lifetime: schedule and bound. The first tick runs when Start admits it, at timestamp t0 of the
    //   process TimeProvider (after executionCut's entry); tick k is due at t0 + k x cadence, never relative to an
    //   earlier tick's completion. A tick is admitted only while Stop has not been requested and executionCut has not
    //   lapsed (elapsed read first), so at most 1 + floor((executionCut end - t0) / cadence) ticks are admitted, never
    //   more than 1 + floor(executionCut.Bound / cadence); "at most" is the claim, the exact count follows from the
    //   first tick's actual time and this schedule, and no tail count or persistence cap is added. At most one tick
    //   acts at a time. The gap rule: due time k runs once, only if no tick still acts when it arrives and due time
    //   k + 1 has not been reached; a tick due while the previous one is still held, or a due time a late timer
    //   reaches after k + 1, is a gap, never a late sample and never part of a burst. Once admission has closed, due
    //   times that will not come are no gap (an intentionally closed future window is not missing evidence).
    // [Constraint] Lifetime: closing tick admission (Stop or executionCut's lapse) is not retirement. A tick, a held
    //   IHostObservation or IOwnedProcessRead call or a QueueSamples hand-off still acting stays owed until it actually
    //   returns, its late result kept, and is never reported joined. Stop only closes admission and reports: the
    //   loop's own lifetime joins the acting tick and makes the final hand-off to Submits_CapturedEvidence by itself;
    //   its flush, final gaps and producer retirement stay with the capture lifecycle. The loop enforces executionCut
    //   itself, independently of storage or ending progress.
    internal sealed class CadenceSamplingLoop : ISeriesControl, IDisposable
    {
        private readonly IHostObservation _observation;
        private readonly IEvidenceSubmission _submission;
        private readonly IOwnedProcessRead _owned;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private bool _started;
        private bool _starting;
        private bool _startClosed;
        private bool _stopRequested;
        private bool _acting;
        private bool _stopAtKnown;
        private TimeSpan _stopAt;
        private long _t0;
        private long _wakes;
        private bool _faulted;
        private bool _wakeClosed;
        private bool _cleanupRequested;
        private Thread _activity;

        internal CadenceSamplingLoop(IHostObservation observation, IEvidenceSubmission submission, IOwnedProcessRead owned, TimeProvider time)
        {
            _observation = observation;
            _submission = submission;
            _owned = owned;
            _time = time;
        }

        // [Constraint] Lifetime: the one series of this instance. The first admitted Start stamps t0 and starts the
        //   loop's own thread, so no read or hand-off runs on the caller's thread. Started is published only after
        //   Thread.Start succeeds, and wins on every later idempotent call even after Stop or physical end; a reserved
        //   start still admitting answers Owed. Without an admitted activity, Stop or a lapsed cut closes admission
        //   permanently and answers Closed (no tick or gap: no due time came while admission was open). A Start that
        //   throws before its loop runs (its t0 reading, or the thread's construction,
        //   initialization or start) has started nothing: the series stays unstarted and nothing is left acting, so
        //   the caller keeps its step owed, a Stop or Dispose meanwhile is never held by it, and a retry with the same
        //   held cut starts the one series; it is never reported as started.
        public SeriesStartAnswer Start(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut)
        {
            if (cadence <= TimeSpan.Zero) throw new ArgumentException("The sample cadence is positive.", nameof(cadence));
            if (scope == null) throw new ArgumentNullException(nameof(scope));
            long t0;
            lock (_gate)
            {
                if (_started) return SeriesStartAnswer.Started;
                if (_starting) return SeriesStartAnswer.Owed;
                if (_stopRequested || _startClosed) return SeriesStartAnswer.Closed;
                t0 = _time.GetTimestamp();
                bool lapsed = executionCut.Lapsed(_time.GetElapsedTime(executionCut.EntryTimestamp, t0));
                if (lapsed)
                {
                    _startClosed = true;
                    return SeriesStartAnswer.Closed;
                }
                _starting = true;
                _t0 = t0;
                _acting = true;
            }
            try
            {
                var activity = new Thread(() => Run(cadence, storageRoot, scope, executionCut, t0)) { IsBackground = true, Name = "Mega resource sampling" };
                lock (_gate) _activity = activity;
                activity.Start();
                lock (_gate)
                {
                    _started = true;
                    _starting = false;
                    Monitor.PulseAll(_gate);
                }
                return SeriesStartAnswer.Started;
            }
            catch (Exception)
            {
                lock (_gate)
                {
                    _started = false;
                    _starting = false;
                    _acting = false;
                    _activity = null;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                throw;
            }
        }

        public SeriesStopAnswer Stop()
        {
            Thread activity;
            SeriesStopAnswer answer;
            lock (_gate)
            {
                if (!_stopRequested)
                {
                    _stopRequested = true;
                    if (_acting)
                    {
                        _stopAt = _time.GetElapsedTime(_t0);
                        _stopAtKnown = true;
                    }
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
                _cleanupRequested = true;
                Monitor.PulseAll(_gate);
                if (_acting) return SeriesStopAnswer.Owed;
                activity = _activity;
                answer = _faulted ? SeriesStopAnswer.Faulted : SeriesStopAnswer.Stopped;
            }
            return activity != null && !activity.Join(0) ? SeriesStopAnswer.Owed : answer;
        }

        // [Constraint] Lifetime: closes admission as Stop does, then returns only once the loop's own activity has
        //   ended: its acting read and hand-off returned and its final gaps were handed over, or it ended Faulted. It
        //   has no bound of its own and never throws for the activity's fault.
        public void Dispose()
        {
            Stop();
            Thread activity;
            lock (_gate)
            {
                while (_acting) Monitor.Wait(_gate);
                activity = _activity;
            }
            if (activity != null) activity.Join();
        }

        // [Constraint] the loop's whole activity. Every admission decision reads the clock once and decides on that one
        //   reading, elapsed first: the cut, then Stop; the tick's own cut is stamped from that same reading, bounded
        //   by one cadence and by what remains of executionCut, so preemption after the decision can neither extend nor
        //   restart a cut. Due times that a tick reaches late, or that arrive while a tick acts, are handled as missed
        //   at the next tick; at exit, those that arrived before admission closed are one final missed interval.
        // [Constraint] Bound: the activity is its own exception boundary; nothing escapes this thread. A hand-off that
        //   throws, or a timer that cannot be created or armed, ends the ticking at once (a faulted tick counts as not
        //   handled; its sample may have been admitted, and earlier samples may have landed). The activity then reads
        //   nothing more and waits only for admission to close (Stop or the cut's lapse; without a usable timer, Stop),
        //   then owns the hole itself, keeping the original due indices: one MissedScheduledInterval from the first due
        //   time it had not finished handling to the close, through QueueSamplingGap (local admission, no intake call,
        //   no delivery certificate), and ends Faulted. Only a fault of that final hand-off leaves the hole without a
        //   gap. A timer disposal fault keeps this same activity owed until a later cleanup attempt returns normally;
        //   it restarts no sample or hand-off and invents no missing-sample fact.
        // [Constraint] Wake's admitted critical-section work finishes under the gate before wake admission closes;
        //   a later callback delivery does nothing. This proves no further Wake work, not the physical exit of an OS
        //   callback thread or successful timer disposal. The retained sampling Thread has its own physical join.
        private void Run(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut, long t0)
        {
            ITimer timer = null;
            MachineSample previous = null;
            long lastHandled = -1;
            long next = 0;
            bool faulted = false;
            try
            {
                try { timer = _time.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan); }
                catch (Exception) { faulted = true; }
                while (!faulted && CadenceSchedule.Representable(next, cadence))
                {
                    long now = _time.GetTimestamp();
                    TimeSpan cutElapsed = _time.GetElapsedTime(executionCut.EntryTimestamp, now);
                    if (executionCut.Lapsed(cutElapsed)) break;
                    long seen;
                    lock (_gate)
                    {
                        if (_stopRequested) break;
                        seen = _wakes;
                    }
                    TimeSpan reached = _time.GetElapsedTime(t0, now);
                    TimeSpan due = CadenceSchedule.DueOf(next, cadence);
                    if (reached < due)
                    {
                        TimeSpan wait = due - reached;
                        TimeSpan remaining = executionCut.Remaining(cutElapsed);
                        if (remaining < wait) wait = remaining;
                        try { WaitFor(timer, wait, seen); }
                        catch (Exception) { faulted = true; }
                        continue;
                    }
                    long tick = CadenceSchedule.Reached(reached, cadence);
                    TimeSpan bound = executionCut.Remaining(cutElapsed);
                    if (cadence < bound) bound = cadence;
                    try { previous = Tick(tick, lastHandled, previous, storageRoot, scope, new MonotonicCut(now, bound)); }
                    catch (Exception)
                    {
                        faulted = true;
                        break;
                    }
                    lastHandled = tick;
                    next = CadenceSchedule.NextAfter(tick, _time.GetElapsedTime(t0), cadence);
                }
                if (faulted) AwaitClose(timer, executionCut);
                ExitGap(cadence, executionCut, t0, lastHandled, previous);
            }
            catch (Exception)
            {
                faulted = true;
            }
            finally
            {
                lock (_gate) _wakeClosed = true;
                RetireTimer(timer);
                lock (_gate)
                {
                    _faulted = faulted;
                    _acting = false;
                    _wakes++;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        // [Constraint] this same activity owns timer cleanup. Its first cleanup attempt consumes any existing stop
        //   signal. A throwing Dispose establishes no disposal: Wake work stays closed, and one later progress signal
        //   admits one retry outside the gate. Signals during an attempt survive its failure; repeated signals before
        //   admission coalesce into one pending attempt, never a retry burst. No tick or hand-off is restarted.
        private void RetireTimer(ITimer timer)
        {
            if (timer == null) return;
            bool retry = false;
            while (true)
            {
                lock (_gate)
                {
                    while (retry && !_cleanupRequested) Monitor.Wait(_gate);
                    _cleanupRequested = false;
                }
                try
                {
                    timer.Dispose();
                    return;
                }
                catch (Exception)
                {
                    retry = true;
                }
            }
        }

        // [Constraint] arms the one timer for `wait` and waits for a wake, unless one came since `seen` or Stop was
        //   requested.
        private void WaitFor(ITimer timer, TimeSpan wait, long seen)
        {
            timer.Change(MonotonicCut.ArmInterval(wait), Timeout.InfiniteTimeSpan);
            lock (_gate)
            {
                if (_wakes == seen && !_stopRequested) Monitor.Wait(_gate);
            }
        }

        // [Constraint] after a fault: reads nothing and returns once admission closed (Stop, or the execution cut's
        //   lapse, elapsed read first). Without a usable timer it waits for Stop alone; ExitGap still takes the earlier
        //   of the cut's end and Stop as the close.
        private void AwaitClose(ITimer timer, MonotonicCut executionCut)
        {
            bool timed = timer != null;
            while (true)
            {
                TimeSpan cutElapsed = _time.GetElapsedTime(executionCut.EntryTimestamp);
                if (executionCut.Lapsed(cutElapsed)) return;
                long seen;
                lock (_gate)
                {
                    if (_stopRequested) return;
                    seen = _wakes;
                    if (!timed)
                    {
                        Monitor.Wait(_gate);
                        continue;
                    }
                }
                try { WaitFor(timer, executionCut.Remaining(cutElapsed), seen); }
                catch (Exception) { timed = false; }
            }
        }

        // [Constraint] one tick: the members read, the sample (Self first, then the current Members; an absent Self
        //   is never replaced by a fabricated entry), the sample's hand-off, then each missing-observation fact once:
        //   the missed due times since the last handled tick, an unestablished own identity, or an unestablished
        //   machine read. A members read that fails or answers no member list still takes the machine sample with no
        //   claimed process (an empty request is no proof that no owned process exists) and discloses
        //   SelfUnestablished; only a machine sample that is not established is SampleReadUnestablished. A present
        //   Self whose counters are Unavailable keeps them Unavailable in the sample and is no gap. Answers the loop's
        //   last successful sample (the next CPU predecessor whatever its delivery), unchanged by a failed read.
        private MachineSample Tick(long tick, long lastHandled, MachineSample previous, string storageRoot, OwnedScope scope, MonotonicCut cut)
        {
            long missedFrom = lastHandled + 1;
            long missed = tick - missedFrom;
            ObservationTime from = previous == null ? null : previous.Observed;
            OwnedMembers members = null;
            MachineSampleResult result = null;
            try { members = _owned.ReadMembers(scope); }
            catch (Exception) { members = null; }
            bool membersKnown = members != null && !members.Members.IsDefault;
            ProcessRef self = membersKnown ? members.Self : null;
            int offset = self == null ? 0 : 1;
            ProcessRef[] own = new ProcessRef[(membersKnown ? members.Members.Length : 0) + offset];
            if (self != null) own[0] = self;
            for (int i = 0; i + offset < own.Length; i++) own[i + offset] = members.Members[i];
            try { result = _observation.SampleMachine(new MachineSampleRequest(storageRoot, ImmutableArray.Create(own), previous, cut), CancellationToken.None); }
            catch (Exception) { result = null; }
            MachineSample sample = result != null && result.Status == ReadingStatus.Found ? result.Sample : null;
            if (sample == null)
            {
                if (missed > 0) _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.MissedScheduledInterval, missedFrom, missed, from, null));
                _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SampleReadUnestablished, tick, 1, from, null));
                return previous;
            }
            _submission.QueueSamples(ImmutableArray.Create(sample));
            if (missed > 0) _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.MissedScheduledInterval, missedFrom, missed, from, sample.Observed));
            if (self == null) _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.SelfUnestablished, tick, 1, from, sample.Observed));
            return sample;
        }

        // [Constraint] the due times after the last handled tick that arrived strictly before admission closed (the
        //   earlier of the cut's end and Stop) yet never ran: one missed interval with no finding. Due times at or
        //   after the close are no gap.
        private void ExitGap(TimeSpan cadence, MonotonicCut executionCut, long t0, long lastHandled, MachineSample previous)
        {
            TimeSpan closed = executionCut.Bound - _time.GetElapsedTime(executionCut.EntryTimestamp, t0);
            lock (_gate)
            {
                if (_stopAtKnown && _stopAt < closed) closed = _stopAt;
            }
            long last = CadenceSchedule.LastBefore(closed, cadence);
            if (last <= lastHandled) return;
            _submission.QueueSamplingGap(new ResourceSamplingGap(SamplingGapCause.MissedScheduledInterval, lastHandled + 1, last - lastHandled, previous == null ? null : previous.Observed, null));
        }

        private void Wake(object state)
        {
            lock (_gate)
            {
                if (_wakeClosed) return;
                _wakes++;
                Monitor.PulseAll(_gate);
            }
        }
    }
}
