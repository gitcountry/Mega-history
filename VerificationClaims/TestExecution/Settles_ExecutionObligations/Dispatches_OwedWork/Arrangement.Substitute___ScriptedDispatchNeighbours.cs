// ◆ Controlled neighbours of the dispatch loop (catalog, inventory and publication reads, recovery, lock exclusion)
//   that answer from scripted functions and record every call in one ordered journal, plus a clock that reports each
//   wait the loop arms so a case can release it.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class DispatchJournal
    {
        private readonly object _gate = new object();
        private readonly List<string> _entries = new List<string>();
        internal void Add(string entry) { lock (_gate) _entries.Add(entry); }
        internal string[] Entries { get { lock (_gate) return _entries.ToArray(); } }
    }

    internal sealed class ScriptedCatalog : IInvocationRead
    {
        private readonly DispatchJournal _journal;
        internal ScriptedCatalog(DispatchJournal journal) { _journal = journal; }
        internal Func<EnumerateRequest, EnumerateResult> OnEnumerate { get; set; }
        internal List<EnumerateRequest> Requests { get; } = new List<EnumerateRequest>();

        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            Requests.Add(request);
            _journal.Add("Enumerate");
            return OnEnumerate(request);
        }

        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
    }

    internal sealed class ScriptedInventory : IEvidenceRead
    {
        private readonly DispatchJournal _journal;
        internal ScriptedInventory(DispatchJournal journal) { _journal = journal; }
        internal Func<ReadEvidenceRequest, EvidenceAnswer> OnRead { get; set; }
        internal List<ReadEvidenceRequest> Requests { get; } = new List<ReadEvidenceRequest>();
        internal List<EvidenceReadCursor> Released { get; } = new List<EvidenceReadCursor>();

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            Requests.Add(request);
            _journal.Add("ReadEvidence " + request.Binding.ExecutionId);
            return OnRead(request);
        }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { Released.Add(cursor); }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public void ReleaseSourceRead(SourceReadCursor cursor) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
    }

    internal sealed class ScriptedPublicationRead : IPublicationRead
    {
        private readonly DispatchJournal _journal;
        internal ScriptedPublicationRead(DispatchJournal journal) { _journal = journal; }
        internal Func<ReadPublicationRequest, PublicationAnswer> OnRead { get; set; }
        internal List<ReadPublicationRequest> Requests { get; } = new List<ReadPublicationRequest>();
        internal List<PublicationReadCursor> Released { get; } = new List<PublicationReadCursor>();

        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        {
            Requests.Add(request);
            _journal.Add("ReadPublication " + request.Binding.ExecutionId);
            return OnRead(request);
        }

        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { Released.Add(cursor); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { throw new InvalidOperationException("not part of the dispatch loop"); }
    }

    internal sealed class ScriptedRecovery : IRecovery
    {
        private readonly DispatchJournal _journal;
        internal ScriptedRecovery(DispatchJournal journal) { _journal = journal; }
        internal Func<ReconcileRequest, ReconcileAnswer> OnReconcile { get; set; }
        internal Func<ImmutableArray<ExecutionBinding>> OnReadRetained { get; set; }
        internal ImmutableArray<ExecutionBinding> Retained { get; set; } = ImmutableArray<ExecutionBinding>.Empty;
        internal List<ReconcileRequest> Requests { get; } = new List<ReconcileRequest>();

        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            Requests.Add(request);
            _journal.Add("Reconcile " + request.Binding.ExecutionId);
            return OnReconcile(request);
        }

        public ImmutableArray<ExecutionBinding> ReadRetainedBindings() { return OnReadRetained == null ? Retained : OnReadRetained(); }
    }

    internal sealed class ScriptedExclusion : IDispatchExclusion
    {
        private readonly DispatchJournal _journal;
        internal ScriptedExclusion(DispatchJournal journal) { _journal = journal; }
        internal Func<DispatchLock, DispatchHoldStatus> OnTake { get; set; }

        public DispatchHold TryTake(DispatchLock which, Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut, CancellationToken cancellation)
        {
            DispatchHoldStatus status = OnTake(which);
            _journal.Add("Take " + which + " " + status);
            return new DispatchHold(status, which);
        }

        public void Close(DispatchHold hold) { _journal.Add("Close " + hold.Which); }
    }

    // [Constraint] every timer the loop arms is reported with its due time before it is armed on the fake clock; the
    //   case releases a wait by advancing the clock past that due time.
    internal sealed class DelayWatchClock : FakeTimeProvider
    {
        private readonly object _gate = new object();
        private readonly Queue<TimeSpan> _armed = new Queue<TimeSpan>();

        internal DelayWatchClock() : base(new DateTimeOffset(2026, 10, 25, 11, 0, 0, TimeSpan.Zero)) { }

        internal List<TimeSpan> Waits { get; } = new List<TimeSpan>();

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            ITimer timer = base.CreateTimer(callback, state, dueTime, period);
            lock (_gate)
            {
                _armed.Enqueue(dueTime);
                Waits.Add(dueTime);
            }
            return timer;
        }

        // [Constraint] the oldest armed wait not yet taken by the case, if any.
        internal bool TryNextWait(out TimeSpan due)
        {
            lock (_gate)
            {
                if (_armed.Count == 0) { due = TimeSpan.Zero; return false; }
                due = _armed.Dequeue();
                return true;
            }
        }
    }
}
