// ◆ Decides activation retries and conflicts, freezes through the history committer, indexes the catalog entry, reads
//   the frozen activation and pages discovery.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    // [Constraint] Protocol: Activate writes the binding's index entry (keyed by the binding, idempotent) under its own
    //   tail before the history freeze, then freezes; an exact retry finds both and answers Existing. So every
    //   committed freeze is already indexed, whatever happens after it (host death included) and without replaying
    //   startup; an entry whose history reads definitively Absent has no frozen activation yet: its startup may still
    //   freeze, or never will; readers cannot tell which (ActivationAbsent, unresolved), and only ReadSettlement's
    //   observed exit of the exact original host makes it final.
    // [Constraint] Activate order: refuse an invalid request (Refused(Invalid): no invocation id, no grant, a grant
    //   that is not Live, since recovery never activates a new execution, or a grant whose binding is not
    //   BindInvocation of the invocation); read the history; a frozen activation answers at once
    //   (exact retry under its LiveEpoch: Existing; exact under another epoch: Refused(OriginalTenureEnded); otherwise
    //   Refused(Conflict)) and writes nothing. Otherwise append the entry; only Committed or Existing continues, so an
    //   entry that cannot be written is never acknowledged. Then freeze with LiveEpoch = the grant's epoch: Committed
    //   answers Accepted; the committer's Existing goes through the same tenure rule; Uncertain stays Uncertain.
    internal sealed class ActivationCatalog : IExecutionActivation, IInvocationRead
    {
        private readonly StorageRoot _root;
        private readonly IActivationCommit _commit;
        private readonly IExecutionRead _history;
        private readonly ICatalogStore _catalog;
        private readonly TimeProvider _time;
        private readonly IChangingPause _pause;
        private readonly ExecutionReadPageBudget _pageBudget;
        private readonly ExecutionReadWorkBudget _workBudget;
        private readonly CatalogReadAdmission _catalogReads;

        internal ActivationCatalog(StorageRoot root, IActivationCommit commit, IExecutionRead history, ICatalogStore catalog, IChangingPause pause, TimeProvider time, ExecutionReadPageBudget pageBudget, ExecutionReadWorkBudget workBudget, ExecutionReadAdmissionLimits catalogReadLimits)
        {
            _root = root;
            _commit = commit;
            _history = history;
            _catalog = catalog;
            _time = time;
            _pause = pause;
            _pageBudget = pageBudget;
            _workBudget = workBudget;
            _catalogReads = new CatalogReadAdmission(catalogReadLimits);
        }

        public ActivateResult Activate(ActivateRequest request, CancellationToken cancellation)
        {
            if (request == null || string.IsNullOrEmpty(request.InvocationId) || request.Grant == null || request.Grant.Purpose != GrantPurpose.Live) return Refused(null, RefusalExplanation.Invalid);
            ExecutionBinding binding = ActivationIdentity.Bind(_root, request.InvocationId);
            if (!SameBinding(request.Grant.Binding, binding)) return Refused(null, RefusalExplanation.Invalid);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None) return Answer(before == CutEnd.Expired ? ActivateStatus.Expired : ActivateStatus.Cancelled, null);

            ReadExecutionResult read = ReadFrozenSummary(binding, request.Cut, cancellation);
            switch (read.Status)
            {
                case ReadExecutionStatus.Ready:
                    return Decided(read.Page.Summary.Activation, request);
                case ReadExecutionStatus.ExecutionAbsent:
                case ReadExecutionStatus.Changing:
                    break;
                case ReadExecutionStatus.Refused: return Refused(null, read.Refusal);
                case ReadExecutionStatus.Expired: return Answer(ActivateStatus.Expired, null);
                case ReadExecutionStatus.Cancelled: return Answer(ActivateStatus.Cancelled, null);
                default: return Answer(ActivateStatus.Unavailable, null);
            }

            CatalogWrite indexed = _catalog.Append(request.Grant, new CatalogItem(binding, request.ExternalReferences), request.Cut, cancellation);
            switch (indexed.Status)
            {
                case CatalogWriteStatus.Committed:
                case CatalogWriteStatus.Existing:
                    break;
                case CatalogWriteStatus.Conflict: return Refused(null, RefusalExplanation.Conflict);
                case CatalogWriteStatus.EndedUnestablished: return Answer(ActivateStatus.Uncertain, null);
                case CatalogWriteStatus.Closed: return Answer(ActivateStatus.StaleAuthority, null);
                case CatalogWriteStatus.Expired: return Answer(ActivateStatus.Expired, null);
                default: return Answer(cancellation.IsCancellationRequested ? ActivateStatus.Cancelled : ActivateStatus.Unavailable, null);
            }

            var snapshot = new ActivationSnapshot(binding, request.InvocationId, request.ExternalReferences, request.Settings, request.Policy, request.Deadline, request.Observed, 0, ActivationIdentity.MeaningDigest(request), request.Grant.Epoch);
            ActivationCommitAnswer frozen = _commit.Freeze(new ActivationFreeze(request.Grant, snapshot, request.Cut), cancellation);
            switch (frozen.Status)
            {
                case ActivationCommitStatus.Committed: return Answer(ActivateStatus.Accepted, frozen.Existing);
                case ActivationCommitStatus.Existing:
                case ActivationCommitStatus.Conflict:
                    return Decided(frozen.Existing, request);
                case ActivationCommitStatus.Uncertain: return Answer(ActivateStatus.Uncertain, null);
                case ActivationCommitStatus.StaleAuthority: return Answer(ActivateStatus.StaleAuthority, null);
                case ActivationCommitStatus.Expired: return Answer(ActivateStatus.Expired, null);
                case ActivationCommitStatus.Cancelled: return Answer(ActivateStatus.Cancelled, null);
                default: return Answer(ActivateStatus.Unavailable, null);
            }
        }

        public ExecutionBinding BindInvocation(string invocationId) { return ActivationIdentity.Bind(_root, invocationId); }

        // [Constraint] reads only the history (IExecutionRead), never the catalog: a catalog fault cannot hide a frozen
        //   activation. A Changing read is repeated after one IChangingPause interval, elapsed time checked first each
        //   time, until the cut, which answers Expired; the frozen section never changes, so the first settled read
        //   answers.
        public ReadActivationResult ReadActivation(ReadActivationRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null) return new ReadActivationResult(ReadActivationStatus.Refused, null, RefusalExplanation.Invalid);
            while (true)
            {
                CutEnd end = End(request.Cut, cancellation);
                if (end == CutEnd.Expired) return new ReadActivationResult(ReadActivationStatus.Expired, null, RefusalExplanation.None);
                if (end == CutEnd.Withdrawn) return new ReadActivationResult(ReadActivationStatus.Cancelled, null, RefusalExplanation.None);
                ReadExecutionResult read = ReadFrozenSummary(request.Binding, request.Cut, cancellation);
                switch (read.Status)
                {
                    case ReadExecutionStatus.Changing: _pause.Pause(request.Cut, cancellation); continue;
                    case ReadExecutionStatus.Ready:
                        ActivationSnapshot activation = read.Page.Summary.Activation;
                        if (activation == null) return new ReadActivationResult(ReadActivationStatus.Refused, null, RefusalExplanation.Corrupt);
                        if (!string.IsNullOrEmpty(request.AssertedDigest) && !string.Equals(request.AssertedDigest, activation.MeaningDigest))
                            return new ReadActivationResult(ReadActivationStatus.Refused, null, RefusalExplanation.DigestMismatch);
                        return new ReadActivationResult(ReadActivationStatus.Found, activation, RefusalExplanation.None);
                    case ReadExecutionStatus.ExecutionAbsent: return new ReadActivationResult(ReadActivationStatus.Absent, null, RefusalExplanation.None);
                    case ReadExecutionStatus.Refused: return new ReadActivationResult(ReadActivationStatus.Refused, null, read.Refusal);
                    case ReadExecutionStatus.Expired: return new ReadActivationResult(ReadActivationStatus.Expired, null, RefusalExplanation.None);
                    case ReadExecutionStatus.Cancelled: return new ReadActivationResult(ReadActivationStatus.Cancelled, null, RefusalExplanation.None);
                    default: return new ReadActivationResult(ReadActivationStatus.Unavailable, null, RefusalExplanation.None);
                }
            }
        }

        // [Constraint] Refused before anything is listed: another root, a non-positive MaxItems, a MaxBytes below
        //   CatalogEntryFormat.MaxEntryBytes (the minimum budget, so every stored entry fits a page and each page
        //   progresses), or a continuation bound to another root, selector or limits.
        public EnumerateResult EnumerateExecutions(EnumerateRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Root == null || _root == null || !string.Equals(request.Root.Identity, _root.Identity) || request.MaxItems <= 0 || request.MaxBytes < CatalogEntryFormat.MaxEntryBytes || !CatalogPaging.ContinuationMatches(request))
                return new EnumerateResult(EnumerateStatus.Refused, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
            CutEnd before = End(request.Cut, cancellation);
            if (before != CutEnd.None)
                return new EnumerateResult(before == CutEnd.Expired ? EnumerateStatus.Expired : EnumerateStatus.Cancelled, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
            long? requestBytes = CatalogReadMemory.Request(request, _root);
            if (!requestBytes.HasValue || requestBytes.Value >= _catalogReads.PerReadBytes)
                return new EnumerateResult(EnumerateStatus.Unavailable, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
            if (!_catalogReads.TryEnter())
                return new EnumerateResult(EnumerateStatus.Unavailable, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
            try
            {
                CatalogRead read = _catalog.Read(request.Root, request.Continuation == null ? null : request.Continuation.AfterKey,
                    request.MaxItems, request.MaxBytes, _catalogReads.PerReadBytes - requestBytes.Value, request.Cut, cancellation);
                long? pageBytes = CatalogReadMemory.Page(read);
                bool fits = pageBytes.HasValue && pageBytes.Value <= _catalogReads.PerReadBytes - requestBytes.Value;
                EnumerateResult page = fits ? CatalogPaging.Page(request, read) :
                    new EnumerateResult(EnumerateStatus.Unavailable, ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
                CutEnd after = End(request.Cut, cancellation);
                if (after != CutEnd.None)
                    return new EnumerateResult(after == CutEnd.Expired ? EnumerateStatus.Expired : EnumerateStatus.Cancelled,
                        ImmutableArray<CatalogItem>.Empty, false, null, ImmutableArray<string>.Empty);
                return page;
            }
            finally { _catalogReads.Exit(); }
        }

        // [Constraint] an activation read uses Summary only. A scan neither permits a freeze nor certifies absence;
        //   its target stays stable, its original call cut/token remain, and every issued cursor is released here.
        private ReadExecutionResult ReadFrozenSummary(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            ExecutionReadCursor cursor = null;
            ExecutionHistoryPin captured = null;
            long passes = -1, offset = -1;
            try
            {
                while (true)
                {
                    CutEnd end = End(cut, cancellation);
                    if (end != CutEnd.None) return EndedRead(end);
                    ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding, null,
                        ExecutionReadSelection.ForSummary(), _pageBudget, _workBudget, cursor, cut), cancellation);
                    ExecutionReadProgress progress = read == null ? null : read.Progress;
                    if (progress != null && progress.Continuation != null) cursor = progress.Continuation;
                    end = End(cut, cancellation);
                    if (end != CutEnd.None) return EndedRead(end);
                    if (read == null) return Unread();
                    if (read.Status == ReadExecutionStatus.Scanning)
                    {
                        if (progress == null || cursor == null || string.IsNullOrEmpty(cursor.Token) || !PinFor(progress.CapturedPin, binding)
                            || captured != null && !SamePin(captured, progress.CapturedPin) || progress.CompletedPasses < 0
                            || progress.NextOffset < 0 || progress.NextOffset > progress.CapturedPin.CommittedEndOffset
                            || progress.CompletedPasses < passes || progress.CompletedPasses == passes && progress.NextOffset <= offset) return Unread();
                        captured = progress.CapturedPin;
                        passes = progress.CompletedPasses;
                        offset = progress.NextOffset;
                        continue;
                    }
                    if (read.Status == ReadExecutionStatus.Ready && (read.Page == null || read.Page.Summary == null
                        || read.Page.Selection == null || read.Page.Selection.Kind != ExecutionReadKind.Summary || !PinFor(read.Page.Pin, binding)
                        || captured != null && !SamePin(captured, read.Page.Pin))) return Unread();
                    if (read.Status == ReadExecutionStatus.ExecutionAbsent && captured != null && captured.Revision != 0) return Unread();
                    return read;
                }
            }
            finally { if (cursor != null) _history.ReleaseRead(cursor); }
        }

        private static ReadExecutionResult EndedRead(CutEnd end)
        { return new ReadExecutionResult(end == CutEnd.Expired ? ReadExecutionStatus.Expired : ReadExecutionStatus.Cancelled, ReadUnavailableReason.None, RefusalExplanation.None); }

        private static ReadExecutionResult Unread()
        { return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None); }

        private static bool PinFor(ExecutionHistoryPin pin, ExecutionBinding binding)
        {
            return pin != null && pin.Revision >= 0 && pin.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(pin.TailDigest)
                && SameBinding(pin.Binding, binding);
        }

        private static bool SamePin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return PinFor(a, b == null ? null : b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && string.Equals(a.TailDigest, b.TailDigest); }

        private static ActivateResult Decided(ActivationSnapshot existing, ActivateRequest request)
        {
            if (existing == null) return Answer(ActivateStatus.Unavailable, null);
            if (!ActivationIdentity.IsExactRetry(existing, request)) return Refused(existing, RefusalExplanation.Conflict);
            if (!ActivationIdentity.IsOriginalTenure(existing, request.Grant)) return Refused(existing, RefusalExplanation.OriginalTenureEnded);
            return Answer(ActivateStatus.Existing, existing);
        }

        private static ActivateResult Answer(ActivateStatus status, ActivationSnapshot activation) { return new ActivateResult(status, activation, RefusalExplanation.None); }
        private static ActivateResult Refused(ActivationSnapshot activation, RefusalExplanation refusal) { return new ActivateResult(ActivateStatus.Refused, activation, refusal); }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            if (first == null || second == null || first.Root == null || second.Root == null) return false;
            return string.Equals(first.Root.Identity, second.Root.Identity) && SameExecutionId(first.ExecutionId, second.ExecutionId) && string.Equals(first.ActivationId, second.ActivationId);
        }

        private static bool SameExecutionId(string a, string b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char x = a[i], y = b[i];
                if (x >= 'A' && x <= 'Z') x = (char)(x + ('a' - 'A'));
                if (y >= 'A' && y <= 'Z') y = (char)(y + ('a' - 'A'));
                if (x != y) return false;
            }
            return true;
        }
    }
}
