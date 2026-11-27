//◆ Scope: Log scripted provider/page calls and hold selected answers for Unit cases.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class CallLog
    {
        private readonly object _gate = new object();
        private readonly List<string> _calls = new List<string>();

        internal void Add(string call)
        {
            lock (_gate) _calls.Add(call);
        }

        internal string[] Calls()
        {
            lock (_gate) return _calls.ToArray();
        }

        internal int Count(string call)
        {
            lock (_gate)
            {
                int count = 0;
                foreach (string each in _calls)
                {
                    if (each == call) count++;
                }
                return count;
            }
        }

        internal int IndexOf(string call)
        {
            lock (_gate) return _calls.IndexOf(call);
        }
    }

    internal sealed class PageCall
    {
        internal PageCall(BrowserReadSelection selection, string target, MonotonicCut cut, CancellationToken token, int index)
            : this(default(CommandIntent), target, null, cut, token, index) { ReadSelection = selection; }
        internal BrowserReadSelection ReadSelection { get; }
        internal PageCall(CommandIntent intent, string target, string value, MonotonicCut cut, CancellationToken token, int index)
        {
            Intent = intent;
            Target = target;
            Value = value;
            Cut = cut;
            Token = token;
            Index = index;
        }

        internal CommandIntent Intent { get; }
        internal string Target { get; }
        internal string Value { get; }
        internal MonotonicCut Cut { get; }
        internal CancellationToken Token { get; }
        internal int Index { get; }
        internal ProviderRequestWatch Watch { get; set; }
        internal ServerRequestMethod ServerMethod { get; set; }
        internal string ServerAdmissionId { get; set; }
    }

    internal sealed class ScriptedChromeProvider : IChromeProvider
    {
        private readonly object _gate = new object();
        private readonly Queue<ScriptedPage> _prepared = new Queue<ScriptedPage>();
        private readonly List<ScriptedPage> _opened = new List<ScriptedPage>();
        private readonly List<ScriptedPage> _owned = new List<ScriptedPage>();
        private readonly List<int> _retireThreads = new List<int>();
        private readonly List<int> _joinThreads = new List<int>();
        private readonly List<MonotonicCut> _joinCuts = new List<MonotonicCut>();
        private readonly List<CancellationToken> _joinTokens = new List<CancellationToken>();
        private OwnedScope _lastRelayedScope;
        private RetireOwnedResult _lastRelayedResult;
        private int _relays;
        private ProviderDisconnect _disconnect = new ProviderDisconnect(false, null);

        internal ScriptedChromeProvider(CallLog log)
        {
            Log = log;
            Members = ImmutableArray<ProcessRef>.Empty;
            RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
            Containment = BrowserLaunchContainment.Contained;
        }

        internal CallLog Log { get; }
        internal ImmutableArray<ProcessRef> Members { get; set; }
        internal Func<MonotonicCut, CancellationToken, ProviderStatus> OnOpen { get; set; }
        internal ProviderCloseOutcome RetireOutcome { get; set; }
        internal ProviderDiagnostics OpenDiagnostics { get; set; } = new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected);

        internal Func<MonotonicCut, CancellationToken, ProviderCloseOutcome> OnRetire { get; set; }
        internal Func<MonotonicCut, CancellationToken, ProviderCloseOutcome> OnJoinOwnPagesThenDetach { get; set; }
        internal ProviderCloseOutcome JoinOwnPagesThenDetachOutcome { get; set; } = new ProviderCloseOutcome(ProviderStatus.Done, 0);
        //◆ Invariant:    Record the exact relayed scope and answer references, including null, to test the real
        //◆               composition’s relay.
        internal OwnedScope LastRelayedScope { get { lock (_gate) return _lastRelayedScope; } }
        internal RetireOwnedResult LastRelayedResult { get { lock (_gate) return _lastRelayedResult; } }
        internal int Relays { get { lock (_gate) return _relays; } }
        internal BrowserLaunchContainment Containment { get; set; }
        internal Func<BrowserLaunchContainment> OnReadBrowserLaunchContainment { get; set; }
        internal int RetiresOn(int thread)
        {
            int count = 0;
            lock (_gate) foreach (int caller in _retireThreads) if (caller == thread) count++;
            return count;
        }
        internal ImmutableArray<BrowserProfileCleanup> Profiles { get; set; } = ImmutableArray<BrowserProfileCleanup>.Empty;
        internal Func<ImmutableArray<BrowserProfileCleanup>> OnRemoveProfiles { get; set; }

        //◆ Invariant:    Script standing, retaining diagnostics until acknowledged by the caller’s cursor.
        internal List<SessionDiagnosticEvent> SessionDiagnostics { get; } = new List<SessionDiagnosticEvent>();
        internal DiagnosticsCollection SessionDiagnosticsCollection { get; set; } = DiagnosticsCollection.Observed;
        internal long SessionDiagnosticsReceived { get; set; }
        internal long SessionDiagnosticsDropped { get; set; }
        internal long SessionDiagnosticsDroppedBytes { get; set; }
        internal bool SessionDiagnosticsCountsExact { get; set; } = true;
        internal int SessionDiagnosticsCallbacksActing { get; set; }
        internal bool SessionDiagnosticsRetired { get; set; }
        internal List<long> SessionDiagnosticsCursors { get; } = new List<long>();

        public SessionDiagnosticsReading ReadSessionDiagnostics(long afterSequence)
        {
            lock (_gate)
            {
                SessionDiagnosticsCursors.Add(afterSequence);
                if (afterSequence > 0) SessionDiagnostics.RemoveAll(each => each.Sequence <= afterSequence);
                var kept = new List<SessionDiagnosticEvent>();
                foreach (SessionDiagnosticEvent each in SessionDiagnostics)
                {
                    if (each.Sequence > afterSequence) kept.Add(each);
                }
                long last = kept.Count == 0 ? afterSequence : kept[kept.Count - 1].Sequence;
                return new SessionDiagnosticsReading(SessionDiagnosticsReadingStatus.Read, ImmutableArray.CreateRange(kept),
                    last, SessionDiagnosticsCollection, SessionDiagnosticsReceived, SessionDiagnosticsDropped,
                    SessionDiagnosticsDroppedBytes, SessionDiagnosticsCountsExact, SessionDiagnosticsCallbacksActing,
                    SessionDiagnosticsRetired);
            }
        }

        public ImmutableArray<BrowserProfileCleanup> ReadProfiles() { return Profiles; }
        public ImmutableArray<BrowserProfileCleanup> RemoveOwnedProfiles()
        {
            Log.Add("RemoveProfiles");
            Profiles = OnRemoveProfiles == null ? ImmutableArray<BrowserProfileCleanup>.Empty : OnRemoveProfiles();
            return Profiles;
        }

        internal void Prepare(ScriptedPage page)
        {
            lock (_gate) _prepared.Enqueue(page);
        }

        internal ScriptedPage Opened(int index)
        {
            lock (_gate) return _opened[index];
        }

        internal void OwnUnpublished(ScriptedPage page)
        {
            lock (_gate) _owned.Add(page);
        }

        internal void AllowPageCleanup()
        {
            ScriptedPage[] pages;
            lock (_gate) pages = _owned.ToArray();
            foreach (ScriptedPage page in pages)
            {
                page.OnClose = call => new ProviderCloseOutcome(ProviderStatus.Done, 0);
                page.OnUnsubscribe = call => new ProviderCloseOutcome(ProviderStatus.Done, 0);
            }
        }

        internal void Disconnect(Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime received)
        {
            lock (_gate) _disconnect = new ProviderDisconnect(true, received);
        }

        public ResponsePolicyClosure CloseResponsePolicy()
        { return new ResponsePolicyClosure(ResponsePolicyClosureKind.Unprofiled, null); }

        public ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics, ResponseProfile responseProfile = null)
        {
            diagnostics = OpenDiagnostics;
            Log.Add("Open");
            ProviderStatus status = OnOpen == null ? ProviderStatus.Done : OnOpen(cut, cancellation);
            members = Members;
            providerCode = "open:" + status;
            page = null;
            if (status != ProviderStatus.Done) return status;
            lock (_gate)
            {
                ScriptedPage next = _prepared.Count > 0 ? _prepared.Dequeue() : new ScriptedPage(Log, "page" + (_opened.Count + 1));
                _opened.Add(next);
                _owned.Add(next);
                page = next;
            }
            return status;
        }

        public ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
        {
            ProviderCloseOutcome pages = CloseOwnPages(cut, cancellation);
            Log.Add("Retire");
            lock (_gate)
            {
                _retireThreads.Add(Thread.CurrentThread.ManagedThreadId);
                _relays++;
                _lastRelayedScope = retiredScope;
                _lastRelayedResult = retired;
            }
            ProviderCloseOutcome answer = OnRetire == null ? RetireOutcome : OnRetire(cut, cancellation);
            return answer.Status == ProviderStatus.Done && pages.Status != ProviderStatus.Done ? pages : answer;
        }

        //◆ Invariant:    Own every acquired page, including unpublished setup, and continue closure after a page fault.
        public ProviderCloseOutcome CloseOwnPages(MonotonicCut cut, CancellationToken cancellation)
        {
            Log.Add("CloseOwnPages");
            ScriptedPage[] pages;
            lock (_gate) pages = _owned.ToArray();
            var failures = new List<Exception>();
            ProviderCloseOutcome pending = null;
            foreach (ScriptedPage page in pages)
            {
                try
                {
                    ProviderCloseOutcome closed = page.CloseOwn(cut, cancellation);
                    if (closed.Status != ProviderStatus.Done || closed.CallbacksStillRunning != 0) pending = closed;
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count != 0) throw new AggregateException("scripted provider page closure failed", failures);
            if (pending != null) return pending;
            return new ProviderCloseOutcome(ProviderStatus.Done, 0);
        }

        //◆ Invariant:    Record the exact cut and token of the joined stage, per calling thread, so a composed order
        //◆               and the caller's own cut can be checked without a production hook.
        public ProviderCloseOutcome JoinOwnPagesThenDetach(MonotonicCut cut, CancellationToken cancellation)
        {
            ProviderCloseOutcome pages = CloseOwnPages(cut, cancellation);
            Log.Add("JoinOwnPagesThenDetach");
            lock (_gate)
            {
                _joinThreads.Add(Thread.CurrentThread.ManagedThreadId);
                _joinCuts.Add(cut);
                _joinTokens.Add(cancellation);
            }
            ProviderCloseOutcome answer = OnJoinOwnPagesThenDetach == null ? JoinOwnPagesThenDetachOutcome : OnJoinOwnPagesThenDetach(cut, cancellation);
            return answer.Status == ProviderStatus.Done && pages.Status != ProviderStatus.Done ? pages : answer;
        }

        internal MonotonicCut[] JoinsOn(int thread)
        {
            var found = new List<MonotonicCut>();
            lock (_gate)
                for (int at = 0; at < _joinCuts.Count; at++)
                    if (_joinThreads[at] == thread) found.Add(_joinCuts[at]);
            return found.ToArray();
        }

        internal CancellationToken[] JoinTokensOn(int thread)
        {
            var found = new List<CancellationToken>();
            lock (_gate)
                for (int at = 0; at < _joinTokens.Count; at++)
                    if (_joinThreads[at] == thread) found.Add(_joinTokens[at]);
            return found.ToArray();
        }

        public ProviderDisconnect ReadDisconnect()
        {
            lock (_gate) return _disconnect;
        }

        public BrowserLaunchContainment ReadBrowserLaunchContainment()
        {
            return OnReadBrowserLaunchContainment == null ? Containment : OnReadBrowserLaunchContainment();
        }
    }

    internal sealed class ScriptedPage : IProviderPage
    {
        private readonly object _closeGate = new object();
        private bool _closeActing;
        private bool _closeJoined;
        private int _executes;
        private int _observes;
        private DiagnosticsCollection _collection = DiagnosticsCollection.NotCollected;
        internal ImmutableArray<DiagnosticEntry> Prefix { get; set; } = ImmutableArray<DiagnosticEntry>.Empty;
        internal Func<ProviderDiagnostics> OnEndSpan { get; set; }
        internal int EndSpanCalls { get; private set; }

        internal ScriptedPage(CallLog log, string name)
        {
            Log = log;
            Name = name;
            OnExecute = call => Outcome(ProviderOperationStatus.Completed, true);
            OnObserve = call => Observation(ProviderOperationStatus.Completed, "ready");
            OnSubscribe = call => new ScreencastOutcome(ProviderStatus.Done, "subscribed");
            OnClose = call => new ProviderCloseOutcome(ProviderStatus.Done, 0);
            OnUnsubscribe = call => new ProviderCloseOutcome(ProviderStatus.Done, 0);
            Closure = new ProviderPageClosure(false, null);
        }

        internal CallLog Log { get; }
        internal string Name { get; }
        internal Func<PageCall, ProviderOperationOutcome> OnExecute { get; set; }
        internal Func<PageCall, ProviderObservation> OnObserve { get; set; }
        internal Func<PageCall, ScreencastOutcome> OnSubscribe { get; set; }
        internal Func<PageCall, ProviderCloseOutcome> OnClose { get; set; }
        internal Func<PageCall, ProviderCloseOutcome> OnUnsubscribe { get; set; }
        internal ProviderPageClosure Closure { get; set; }
        internal FrameBounds SubscribedBounds { get; private set; }
        internal SessionRef SubscribedSession { get; private set; }

        internal static ProviderOperationOutcome Outcome(ProviderOperationStatus status, bool delivered)
        {
            var diagnostic = new DiagnosticEntry("mega.http.response.v1", "log line", 0, null);
            return new ProviderOperationOutcome(status, delivered, "code:" + status, ImmutableArray.Create(diagnostic), DiagnosticsCollection.Observed);
        }

        internal static ProviderObservation Observation(ProviderOperationStatus status, params string[] observed)
        {
            var cells = new ComparisonCell[observed.Length];
            for (int at = 0; at < observed.Length; at++) cells[at] = new ComparisonCell(0, "c" + at, null, Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed, observed[at], null, false);
            var detail = new CommandDetail("target", null, "observe", Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Observed, null, ImmutableArray.Create(cells));
            return new ProviderObservation(status, ImmutableArray.Create(detail), ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, null);
        }

        //◆ BoundInference:
        //◆   From:       AbsentCell
        //◆   Warrants:   An existing target has an unset attribute and no value. A missing target is a different
        //◆               observation.
        internal static ProviderObservation AbsentCell(string column)
        {
            var cell = new ComparisonCell(0, column, null,
                Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Absent, null, null, false);
            var detail = new CommandDetail("target", null, "attribute-absent",
                Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Absent, null,
                ImmutableArray.Create(cell));
            return new ProviderObservation(ProviderOperationStatus.Completed, ImmutableArray.Create(detail),
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, null);
        }

        internal static ProviderObservation NoCell(string stage)
        {
            var detail = new CommandDetail("target", null, stage,
                Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Absent, null,
                ImmutableArray<ComparisonCell>.Empty);
            return new ProviderObservation(ProviderOperationStatus.Completed, ImmutableArray.Create(detail),
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, null);
        }

        public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value,
            MonotonicCut cut, CancellationToken cancellation, ProviderRequestWatch watch = null,
            ServerRequestMethod serverMethod = ServerRequestMethod.None, string serverAdmissionId = null,
            AnswerSchemaCapture answerSchema = null, AccessibleRole role = AccessibleRole.None)
        {
            Log.Add(Name + ".Execute:" + intent);
            ProviderOperationOutcome outcome = OnExecute(new PageCall(intent, authoredTarget, value, cut, cancellation,
                Interlocked.Increment(ref _executes)) { Watch = watch, ServerMethod = serverMethod, ServerAdmissionId = serverAdmissionId });
            _collection = outcome == null ? DiagnosticsCollection.NotCollected : outcome.Collection;
            return outcome;
        }

        internal string RefreshAddress { get; set; }
        public string WaitRefreshAddress() => RefreshAddress;

        public VerificationImageAnswer CaptureVerificationImage(MonotonicCut cut,
            CancellationToken cancellation)
        {
            return new VerificationImageAnswer(VerificationImageStanding.Unavailable);
        }

        public ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation)
        {
            Log.Add(Name + ".Observe:" + selection.Kind);
            ProviderObservation outcome = OnObserve(new PageCall(selection, authoredTarget, cut, cancellation, Interlocked.Increment(ref _observes)));
            _collection = outcome == null ? DiagnosticsCollection.NotCollected : outcome.Collection;
            return outcome;
        }

        public ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation)
        {
            Log.Add(Name + ".Subscribe");
            SubscribedBounds = bounds;
            SubscribedSession = session;
            return OnSubscribe(new PageCall(CommandIntent.Navigate, null, null, cut, cancellation, 1));
        }

        public ImmutableArray<DiagnosticEntry> BeginOperationSpan()
        {
            Log.Add(Name + ".BeginOperationSpan");
            _collection = DiagnosticsCollection.NotCollected;
            return Prefix;
        }

        public ProviderDiagnostics EndOperationSpan()
        {
            EndSpanCalls++;
            return OnEndSpan == null ? new ProviderDiagnostics(ImmutableArray<DiagnosticEntry>.Empty, _collection) : OnEndSpan();
        }

        public ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation)
        {
            Log.Add(Name + ".Unsubscribe");
            return OnUnsubscribe(new PageCall(CommandIntent.EndSession, null, null, cut, cancellation, 1));
        }

        public ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_closeGate)
            {
                if (_closeJoined) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                if (_closeActing) return new ProviderCloseOutcome(ProviderStatus.Unknown, 1);
                _closeActing = true;
            }
            try
            {
                Log.Add(Name + ".Close");
                ProviderCloseOutcome answer = OnClose(new PageCall(CommandIntent.EndSession, null, null, cut, cancellation, 1));
                lock (_closeGate) _closeJoined = answer.Status == ProviderStatus.Done && answer.CallbacksStillRunning == 0;
                return answer;
            }
            finally { lock (_closeGate) _closeActing = false; }
        }

        internal ProviderCloseOutcome CloseOwn(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_closeGate) if (_closeJoined) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
            Exception failure = null;
            try { Unsubscribe(cut, cancellation); }
            catch (Exception fault) { failure = fault; }
            ProviderCloseOutcome closed = null;
            try { closed = Close(cut, cancellation); }
            catch (Exception fault) { failure = failure == null ? fault : new AggregateException(failure, fault); }
            if (failure != null) throw failure;
            return closed;
        }

        public ProviderPageClosure ReadPageClosed()
        {
            return Closure;
        }
    }
}
