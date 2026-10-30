// ◆ A scripted browser box (IBrowserSessions, IBrowserEffects) as the lifecycle uses it: published losses read in
//   order, Intervene, RetireBrowser; no session or operation is performed here.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Contract-valid: ReadBoundary answers each published loss once after the caller's sequence, in
    //   publication order, retained after retirement; a queued failure answers that status with no losses.
    //   RetireBrowser answers its queued statuses, then Retired; OnFirstRetire runs inside its first call (the
    //   exits the ending's own closure causes). Intervene answers InterveneAnswer.
    internal sealed class ScriptedBrowser : IBrowserSessions, IBrowserEffects
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly WakeClock _clock;
        private readonly List<BrowserLoss> _losses = new List<BrowserLoss>();
        private readonly Queue<BoundaryReadingStatus> _readFailures = new Queue<BoundaryReadingStatus>();
        private readonly Queue<BrowserRetireStatus> _retires = new Queue<BrowserRetireStatus>();
        private readonly List<long> _readsAfter = new List<long>();
        private readonly List<RetireBrowserRequest> _retireRequests = new List<RetireBrowserRequest>();
        private readonly List<BrowserInterveneRequest> _interveneRequests = new List<BrowserInterveneRequest>();
        private readonly List<bool> _retireTokens = new List<bool>();
        private bool _retiredOnce;

        internal ScriptedBrowser(CallJournal journal, WakeClock clock)
        {
            _journal = journal;
            _clock = clock;
            InterveneStatus = BrowserInterveneStatus.Observed;
        }

        internal BrowserInterveneStatus InterveneStatus { get; set; }
        internal Action OnFirstRetire { get; set; }
        // [Constraint] parks the next RetireBrowser call only, then clears itself.
        internal Hold RetireHold { get; set; }
        // [Constraint] parks the next Intervene call only, then clears itself.
        internal Hold InterveneHold { get; set; }
        internal bool InterveneThrows { get; set; }
        internal ImmutableArray<BrowserProfileCleanup> Profiles { get; set; } = ImmutableArray<BrowserProfileCleanup>.Empty;
        internal BrowserRetireAnswer LastRetirement { get; private set; }

        internal long[] ReadsAfter { get { lock (_gate) return _readsAfter.ToArray(); } }
        internal RetireBrowserRequest[] RetireRequests { get { lock (_gate) return _retireRequests.ToArray(); } }
        internal BrowserInterveneRequest[] InterveneRequests { get { lock (_gate) return _interveneRequests.ToArray(); } }
        internal bool[] RetireTokensCancelled { get { lock (_gate) return _retireTokens.ToArray(); } }

        // [Constraint] one observed loss, received now in `domain`, for the exact session given.
        internal BrowserLoss Publish(BrowserLossKind kind, SessionRef session, string domain = LifecycleRig.Domain, ProcessRef participant = null)
        {
            long now = _clock.GetTimestamp();
            var received = new ObservationTime(domain, false, 0, ObservedDuration.ToPersistedUnits(now, _clock.TimestampFrequency), Disposition.Observed, _clock.GetUtcNow(), _clock.GetUtcNow(), TimeShape.Point, TimeSpan.FromTicks(1));
            lock (_gate)
            {
                var loss = new BrowserLoss(_losses.Count + 1, kind, session, participant, received, null, ClosureScope.None, null, null);
                _losses.Add(loss);
                return loss;
            }
        }

        internal void QueueReadFailure(params BoundaryReadingStatus[] answers)
        {
            lock (_gate) foreach (BoundaryReadingStatus answer in answers) _readFailures.Enqueue(answer);
        }

        internal void QueueRetire(params BrowserRetireStatus[] answers)
        {
            lock (_gate) foreach (BrowserRetireStatus answer in answers) _retires.Enqueue(answer);
        }

        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            _journal.Add("ReadBoundary");
            lock (_gate)
            {
                _readsAfter.Add(request.AfterSequence);
                if (_readFailures.Count > 0) return new BrowserBoundaryReading(_readFailures.Dequeue(), ImmutableArray<BrowserLoss>.Empty, request.AfterSequence);
                var after = new List<BrowserLoss>();
                foreach (BrowserLoss loss in _losses)
                {
                    if (loss.Sequence > request.AfterSequence) after.Add(loss);
                }
                return new BrowserBoundaryReading(BoundaryReadingStatus.Read, ImmutableArray.CreateRange(after), _losses.Count);
            }
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            _journal.Add("RetireBrowser");
            Action first = null;
            lock (_gate)
            {
                _retireRequests.Add(request);
                _retireTokens.Add(cancellation.IsCancellationRequested);
                if (!_retiredOnce)
                {
                    _retiredOnce = true;
                    first = OnFirstRetire;
                }
            }
            if (first != null) first();
            Hold hold;
            lock (_gate)
            {
                hold = RetireHold;
                RetireHold = null;
            }
            if (hold != null) hold.Pass();
            lock (_gate)
            {
                BrowserRetireStatus status = _retires.Count > 0 ? _retires.Dequeue() : BrowserRetireStatus.Retired;
                LastRetirement = new BrowserRetireAnswer(status, ImmutableArray<ProcessRef>.Empty, 0, status == BrowserRetireStatus.Retired ? 0 : 1, Profiles, null, null);
                return LastRetirement;
            }
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            _journal.Add("Intervene");
            lock (_gate) _interveneRequests.Add(request);
            if (InterveneThrows) throw new InvalidOperationException("scripted intervention failure");
            Hold hold;
            lock (_gate)
            {
                hold = InterveneHold;
                InterveneHold = null;
            }
            if (hold != null) hold.Pass();
            long now = _clock.GetTimestamp();
            var observed = new ObservationTime(LifecycleRig.Domain, false, 0, ObservedDuration.ToPersistedUnits(now, _clock.TimestampFrequency), Disposition.Observed, _clock.GetUtcNow(), _clock.GetUtcNow(), TimeShape.Point, TimeSpan.FromTicks(1));
            BrowserInterveneStatus status = InterveneStatus;
            return new BrowserInterveneAnswer(status, status == BrowserInterveneStatus.NothingOutstanding ? null : observed);
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner establishes sessions, never the lifecycle"); }
        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner ends sessions, never the lifecycle"); }
        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation) { throw new NotSupportedException("the line owner performs operations, never the lifecycle"); }
    }
}
