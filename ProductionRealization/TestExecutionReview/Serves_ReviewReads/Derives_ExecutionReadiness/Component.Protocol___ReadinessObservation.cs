// ◆ Acquires qualified summaries and complete pinned pending details; readiness policy remains pure.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    // [Constraint] One operation, original cut and cancellation throughout qualification and pinned job paging.
    //   Publication precedence avoids requiring surviving original stores for a settled publication/failure. Source
    //   progress is private and released in finally; no cursor, lock, handle or derived ledger survives this call.
    internal sealed class ReadinessReader : IReadinessObservation
    {
        private readonly IExecutionRead _history;
        private readonly IEvidenceRead _evidence;
        private readonly IPublicationRead _publication;
        private readonly IReadinessRules _rules;
        private readonly TimeProvider _time;
        private readonly ReviewReadLimits _limits;
        private readonly ReadinessAdmission _admission;
        private readonly long _pendingBytes;

        internal ReadinessReader(IExecutionRead history, IEvidenceRead evidence, IPublicationRead publication,
            IReadinessRules rules, TimeProvider time, ReviewReadLimits limits)
        {
            if (limits == null || limits.SourceQuantumBytes < 1 || limits.SourceQuantumRevisions < 1 ||
                limits.MaxPagePayloadBytes < 1 || limits.MaxPageItems < 1 || limits.MaxConcurrentReads < 1 ||
                limits.MaxRetainedBytesPerRead < 1 || limits.HistoryTransferBytes < 1 ||
                limits.InventoryTransferBytes < 1 || limits.PublicationTransferBytes < 1)
                throw new ArgumentException("positive matching readiness read profile required", nameof(limits));
            _history = history; _evidence = evidence; _publication = publication; _rules = rules;
            _time = time; _limits = limits; _admission = new ReadinessAdmission(limits.MaxConcurrentReads);
            _pendingBytes = PendingRoom(limits); }

        // [Constraint] the reservation includes the ER/EI/publication summaries, a separate current job page and
        //   both pending-array copies. Returning transfers the immutable answer; Leave does not free caller refs.
        public ReadinessObservation Observe(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            if (_pendingBytes < 48 || !_admission.TryEnter())
                return new ReadinessObservation(null, null, null, default(ImmutableArray<PendingJob>),
                    Unavailable("temporary readiness reader capacity"));
            try { return ObserveAdmitted(binding, cut, cancellation); }
            finally { _admission.Leave(); }
        }

        private ReadinessObservation ObserveAdmitted(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            bool publicationAnswered;
            PublicationAnswer publication = Publication(binding, cut, cancellation, out publicationAnswered);
            bool historyAnswered = true, evidenceAnswered = true;
            ReadExecutionResult history = UnreadHistory();
            EvidenceAnswer evidence = UnreadEvidence();
            var pending = ImmutableArray<PendingJob>.Empty;
            if (publication.Status != PublicationReadStatus.Found && publication.Status != PublicationReadStatus.Failed)
            {
                history = History(binding, cut, cancellation, out historyAnswered);
                if (!Ended(cut, cancellation)) evidence = Evidence(binding, cut, cancellation, out evidenceAnswered);
                if (history.Status == ReadExecutionStatus.Ready && history.Page != null &&
                    history.Page.Summary != null && history.Page.Summary.Terminal != null &&
                    publication.Status == PublicationReadStatus.Absent && evidence.Status == EvidenceReadStatus.Ready &&
                    evidence.Page != null && evidence.Page.Summary != null)
                    pending = Pending(binding, evidence.Page, cut, cancellation);
            }
            Readiness readiness = _rules.Derive(history, evidence, publication, pending);
            if (!publicationAnswered || !historyAnswered || !evidenceAnswered)
                readiness = Unavailable("a record owner did not return a settled observation");
            if (Ended(cut, cancellation)) readiness = Unavailable("the original readiness cut ended");
            return new ReadinessObservation(history, evidence, publication, pending, readiness);
        }

        private PublicationAnswer Publication(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, out bool answered)
        {
            answered = false;
            PublicationReadCursor cursor = null, held = null;
            long passes = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    PublicationAnswer answer = _publication.ReadPublication(new ReadPublicationRequest(binding,
                        new PublicationReadWorkBudget(_limits.SourceQuantumBytes), cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Progress != null)
                    {
                        cursor = answer.Progress.Continuation;
                        if (cursor != null) held = cursor;
                    }
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != PublicationReadStatus.Scanning) { answered = true; return answer; }
                    if (answer.Progress == null || cursor == null ||
                        !Advances(passes, offset, answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                    passes = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                return new PublicationAnswer(PublicationReadStatus.Unavailable, null, null, null,
                    PublicationReadIssue.Storage);
            }
            finally { if (held != null) _publication.ReleasePublicationRead(held); }
        }

        private ReadExecutionResult History(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, out bool answered)
        {
            answered = false;
            ExecutionReadCursor cursor = null, held = null;
            long passes = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    ReadExecutionResult answer = _history.ReadExecution(new ReadExecutionRequest(binding, null,
                        ExecutionReadSelection.ForSummary(), new ExecutionReadPageBudget(1, _limits.MaxPagePayloadBytes),
                        new ExecutionReadWorkBudget(_limits.SourceQuantumBytes, _limits.SourceQuantumRevisions),
                        cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Page != null)
                    {
                        ExecutionReadCursor returned = answer.Page.Commands != null ? answer.Page.Commands.Continuation :
                            answer.Page.Lifecycle == null ? null : answer.Page.Lifecycle.Continuation;
                        if (returned != null) held = returned;
                    }
                    if (answer.Progress != null)
                    {
                        cursor = answer.Progress.Continuation;
                        if (cursor != null) held = cursor;
                    }
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != ReadExecutionStatus.Scanning) { answered = true; return answer; }
                    if (answer.Progress == null || cursor == null ||
                        !Advances(passes, offset, answer.Progress.CompletedPasses, answer.Progress.NextOffset)) break;
                    passes = answer.Progress.CompletedPasses; offset = answer.Progress.NextOffset;
                }
                return UnreadHistory();
            }
            finally { if (held != null) _history.ReleaseRead(held); }
        }

        private EvidenceAnswer Evidence(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, out bool answered)
        {
            answered = false;
            EvidenceReadCursor cursor = null, held = null;
            long passes = -1, offset = -1;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    EvidenceAnswer answer = _evidence.ReadEvidence(new ReadEvidenceRequest(binding, null,
                        EvidenceReadSelection.ForSummary(), 0, new SourceReadPageBudget(1, _limits.MaxPagePayloadBytes),
                        new SourceReadWorkBudget(_limits.SourceQuantumBytes), cursor, cut), cancellation);
                    if (answer == null) break;
                    if (answer.Page != null && answer.Page.Continuation != null) held = answer.Page.Continuation;
                    if (answer.Progress != null)
                    {
                        cursor = answer.Progress.Continuation;
                        if (cursor != null) held = cursor;
                    }
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status != EvidenceReadStatus.Scanning) { answered = true; return answer; }
                    if (answer.Progress == null || cursor == null ||
                        !Advances(passes, offset, answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                    passes = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                return UnreadEvidence();
            }
            finally { if (held != null) _evidence.ReleaseEvidenceRead(held); }
        }

        private ImmutableArray<PendingJob> Pending(ExecutionBinding binding, EvidenceReadPage summary,
            MonotonicCut cut, CancellationToken cancellation)
        {
            EvidenceReadCounts counts = summary.Summary.Counts;
            if (summary.Pin == null || counts == null || !counts.PendingJobs.HasValue ||
                counts.PendingJobs.Value < 0 || counts.PendingJobs.Value > int.MaxValue ||
                48 + 16 * counts.PendingJobs.Value > _pendingBytes) return default(ImmutableArray<PendingJob>);
            var pending = new PendingJob[(int)counts.PendingJobs.Value];
            long charged = 48 + 16L * pending.Length;
            int retained = 0;
            long from = 0, passes = -1, offset = -1;
            EvidenceReadCursor cursor = null, held = null;
            try
            {
                while (!Ended(cut, cancellation))
                {
                    // [Constraint] EI keeps a traversal start as the request FromIndex (0 here) while its cursor
                    //   carries the position; `from` only checks the start each page reports.
                    EvidenceAnswer answer = _evidence.ReadEvidence(new ReadEvidenceRequest(binding,
                        new InventoryReadExpectation(summary.Pin, 0), EvidenceReadSelection.ForJobs(), 0,
                        new SourceReadPageBudget(1, _limits.MaxPagePayloadBytes),
                        new SourceReadWorkBudget(_limits.SourceQuantumBytes), cursor, cut), cancellation);
                    if (answer == null) break;
                    // [Constraint] a late/unusable Ready page still issued an owner cursor. Keep cleanup custody
                    //   before the cut/shape decision; no page fact becomes usable because its cursor is retained.
                    if (answer.Page != null && answer.Page.Continuation != null) held = answer.Page.Continuation;
                    if (answer.Progress != null)
                    {
                        cursor = answer.Progress.Continuation;
                        if (cursor != null) held = cursor;
                    }
                    if (Ended(cut, cancellation)) break;
                    if (answer.Status == EvidenceReadStatus.Scanning)
                    {
                        if (answer.Progress == null || cursor == null ||
                            !Advances(passes, offset, answer.Progress.CompletedPasses, answer.Progress.NextInputOffset)) break;
                        passes = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                        continue;
                    }
                    if (answer.Status != EvidenceReadStatus.Ready || answer.Page == null) break;
                    EvidenceReadPage page = answer.Page;
                    cursor = page.Continuation;
                    if (cursor != null) held = cursor;
                    if (!SamePin(summary.Pin, page.Pin) || page.Selection == null ||
                        page.Selection.Kind != EvidenceReadKind.JobsPage || page.FromIndex != from || page.Jobs.IsDefault)
                        break;
                    bool invalid = false;
                    foreach (JobSummary job in page.Jobs)
                    {
                        if (job == null || job.Job == null) { invalid = true; break; }
                        if (job.Disposition != JobDisposition.Pending && job.Disposition != JobDisposition.Processing) continue;
                        long bytes = 128 + TextBytes(job.Job.ExecutionId) + TextBytes(job.Job.JobId) + TextBytes(job.Job.TriggerId);
                        if (retained == pending.Length || bytes > _pendingBytes - charged) { invalid = true; break; }
                        charged += bytes;
                        pending[retained++] = new PendingJob(job.Job, job.Pending);
                    }
                    if (invalid) break;
                    if (page.End == SourcePageEnd.Complete)
                        return cursor == null && retained == pending.Length ? ImmutableArray.Create(pending) :
                            default(ImmutableArray<PendingJob>);
                    if (page.End != SourcePageEnd.More || cursor == null || page.Jobs.Length == 0 ||
                        from > long.MaxValue - page.Jobs.Length) break;
                    from += page.Jobs.Length;
                    passes = -1; offset = -1;
                }
                return default(ImmutableArray<PendingJob>);
            }
            finally { if (held != null) _evidence.ReleaseEvidenceRead(held); }
        }

        private static long PendingRoom(ReviewReadLimits limits)
        {
            long room = limits.MaxRetainedBytesPerRead;
            if (room < 8192) return -1;
            room -= 8192;
            if (limits.HistoryTransferBytes > room) return -1;
            room -= limits.HistoryTransferBytes;
            if (limits.InventoryTransferBytes > room) return -1;
            room -= limits.InventoryTransferBytes;
            if (limits.InventoryTransferBytes > room) return -1;
            room -= limits.InventoryTransferBytes;
            if (limits.PublicationTransferBytes > room) return -1;
            return room - limits.PublicationTransferBytes;
        }
        private bool Ended(MonotonicCut cut, CancellationToken cancellation)
        { return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None; }
        private static bool Advances(long passes, long offset, long nextPasses, long nextOffset)
        { return nextPasses >= 0 && nextOffset >= 0 && (nextPasses > passes || nextPasses == passes && nextOffset > offset); }
        private static long TextBytes(string value) { return value == null ? 0 : 32 + 2L * value.Length; }
        private static bool SamePin(InventoryReadPin a, InventoryReadPin b)
        {
            return a != null && b != null && ReadinessBindings.Same(a.Binding, b.Binding) && a.Revision == b.Revision &&
                a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest, StringComparison.Ordinal);
        }
        private static ReadExecutionResult UnreadHistory()
        { return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None); }
        private static EvidenceAnswer UnreadEvidence()
        { return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.Storage); }
        private static Readiness Unavailable(string what)
        { return new Readiness(ReadinessKind.Unavailable, ImmutableArray<PendingWorkReason>.Empty,
            ImmutableArray<PendingJob>.Empty, null, ReadinessUnavailable.ReadFailed, what); }
    }
}
