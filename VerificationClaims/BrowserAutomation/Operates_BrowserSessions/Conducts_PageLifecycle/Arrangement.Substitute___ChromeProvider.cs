//◆ Logs scripted provider/page calls and holds selected answers for Unit cases.
//◆ Best-known arts: scripted test double; ordered interaction testing.
//◇ Minimal sufficiency: No provider or Pair behavior is inferred from the script.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ the one ordered record of every scripted provider call in a case.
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
    }

    //◆ Owner-unit Substitute of the private IChromeProvider Port. Open hands out the next prepared page, or
    //◆  a fresh default one, only when it answers Done; every opened page is kept in Opened.
    internal sealed class ScriptedChromeProvider : IChromeProvider
    {
        private readonly object _gate = new object();
        private readonly Queue<ScriptedPage> _prepared = new Queue<ScriptedPage>();
        private readonly List<ScriptedPage> _opened = new List<ScriptedPage>();
        private readonly List<int> _retireThreads = new List<int>();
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

        //◆ when set, Retire answers through it (for example after waiting out its cut) instead of
        //◆  RetireOutcome.
        internal Func<MonotonicCut, CancellationToken, ProviderCloseOutcome> OnRetire { get; set; }
        //◆ what the composition handed this provider's last retirement: the scope and the owned-process
        //◆  answer, exactly as relayed, and how many retirements have been asked for. A case uses them to require
        //◆  that the real answer and the matching scope reached the provider, instead of trusting that they did.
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

        //◆ the retained session diagnostics a case scripted, released by the caller's cursor exactly as the
        //◆  real provider releases them, so a case can show that reading alone keeps an unacknowledged event and
        //◆  that acknowledging it lets it go. Standing values are the case's own; nothing is inferred here.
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

        internal void Disconnect(Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime received)
        {
            lock (_gate) _disconnect = new ProviderDisconnect(true, received);
        }

        public ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics)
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
                page = next;
            }
            return status;
        }

        //◆ records exactly the scope and owned-process answer it was handed, by reference and without
        //◆  substituting, defaulting or normalising either, so a case reads what the composition actually relayed
        //◆  rather than what it meant to relay. A null is kept as a null, because "no fact was relayed" is one of
        //◆  the values that has to be observable.
        public ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
        {
            Log.Add("Retire");
            lock (_gate)
            {
                _retireThreads.Add(Thread.CurrentThread.ManagedThreadId);
                _relays++;
                _lastRelayedScope = retiredScope;
                _lastRelayedResult = retired;
            }
            return OnRetire == null ? RetireOutcome : OnRetire(cut, cancellation);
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

    //◆ Owner-unit Substitute of IProviderPage; defaults: Execute Completed and delivered, Observe one
    //◆  Observed detail with one Observed cell "ready", Subscribe/Unsubscribe/Close Done with no callback running.
    internal sealed class ScriptedPage : IProviderPage
    {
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

        //◆ One settled detail with ONE cell the provider reports as positively Absent and holding no text: the
        //◆  answer a real element whose named attribute is not set produces. Scripted, never inferred.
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

        //◆ One settled detail with NO cell at all, under the stage a real provider names for it: the answer a
        //◆  target that is not there produces, which carries no observation of any value.
        internal static ProviderObservation NoCell(string stage)
        {
            var detail = new CommandDetail("target", null, stage,
                Mega.SharedPrimitives.Derives_ObservationTiming.Disposition.Absent, null,
                ImmutableArray<ComparisonCell>.Empty);
            return new ProviderObservation(ProviderOperationStatus.Completed, ImmutableArray.Create(detail),
                ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.Observed, null);
        }

        public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation)
        {
            Log.Add(Name + ".Execute:" + intent);
            ProviderOperationOutcome outcome = OnExecute(new PageCall(intent, authoredTarget, value, cut, cancellation, Interlocked.Increment(ref _executes)));
            _collection = outcome == null ? DiagnosticsCollection.NotCollected : outcome.Collection;
            return outcome;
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
            Log.Add(Name + ".Close");
            return OnClose(new PageCall(CommandIntent.EndSession, null, null, cut, cancellation, 1));
        }

        public ProviderPageClosure ReadPageClosed()
        {
            return Closure;
        }
    }
}
