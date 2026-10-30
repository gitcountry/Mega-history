// ◆ Original source descriptors and rows retain their authenticated encoding, missing fields and immutable revision.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private SourceAnswer OpenSourceRows(OpenSourceRequest request, CancellationToken cancellation)
        {
            if (!InventoryReadQueries.Open(request) || request.Continuation != null &&
                string.IsNullOrEmpty(request.Continuation.Token))
                return new SourceAnswer(SourceStatus.Refused, null, null, SourceReadIssue.Invalid);
            var query = new InventoryCursorQuery(InventoryReadOperation.OpenSource, request.Binding, Genesis,
                null, null, null, default(SealedSourceList), null, request.ManifestDigest, 0, null);
            InventorySourceReadResult read = ReadSourceSelection(query, request.WorkBudget.MaxInputBytes,
                request.Continuation == null ? null : request.Continuation.Token, request.Cut, cancellation);
            Outcome late = Late(request.Cut, cancellation);
            if (late == Outcome.Done) return read.Opened;
            if (read.Progress != null) ReleaseSourceRead(read.Progress.Continuation);
            return new SourceAnswer(late == Outcome.Expired ? SourceStatus.Expired : SourceStatus.Cancelled,
                null, null, SourceReadIssue.None);
        }

        private SourcePageAnswer ReadSourceRows(ReadSourcePageRequest request, CancellationToken cancellation)
        {
            if (!InventoryReadQueries.SourcePage(request) || request.Continuation != null &&
                string.IsNullOrEmpty(request.Continuation.Token))
                return new SourcePageAnswer(SourcePageStatus.Refused, null, null, SourceReadIssue.Invalid);
            var query = new InventoryCursorQuery(InventoryReadOperation.Source, request.Source.Binding, Genesis,
                null, null, request.Source, request.List, request.ParentItem, null, request.FromIndex, request.PageBudget);
            InventorySourceReadResult read = ReadSourceSelection(query, request.WorkBudget.MaxInputBytes,
                request.Continuation == null ? null : request.Continuation.Token, request.Cut, cancellation);
            Outcome late = Late(request.Cut, cancellation);
            if (late == Outcome.Done) return read.Paged;
            if (read.Progress != null) ReleaseSourceRead(read.Progress.Continuation);
            if (read.Page != null && read.Page.Continuation != null) ReleaseSourceRead(read.Page.Continuation);
            return new SourcePageAnswer(late == Outcome.Expired ? SourcePageStatus.Expired : SourcePageStatus.Cancelled,
                null, null, SourceReadIssue.None);
        }

        private InventorySourceReadResult ReadSourceSelection(InventoryCursorQuery original, long work,
            string continuation, MonotonicCut cut, CancellationToken cancellation)
        {
            InventoryCursorEntry entry;
            if (continuation == null)
            {
                InventoryCursorStart start = StartCursor(original, work, cut, cancellation);
                if (start.Entry == null) return SourceStopped(start.Status, start.Issue, null);
                entry = start.Entry; work = start.RemainingWork; start = null;
            }
            else
            {
                DrainReadMemory();
                entry = _terms.EnterCursor(continuation, original.Operation);
                if (entry.Status != InventoryCursorEntryStatus.Entered)
                    return SourceStopped(entry.Status == InventoryCursorEntryStatus.Busy
                        ? InventoryCursorRunStatus.Unavailable : InventoryCursorRunStatus.Stale,
                        entry.Status == InventoryCursorEntryStatus.Busy ? SourceReadIssue.ReaderCapacity : SourceReadIssue.None, null);
            }
            long id = entry.Id;
            string token = entry.Token;
            bool keep = false;
            try
            {
                if (!InventoryReadQueries.Same(entry.Query, original))
                { keep = true; return SourceStopped(InventoryCursorRunStatus.Refused, SourceReadIssue.Invalid, null); }
                InventoryCursorQuery query = entry.Query;
                InventoryCursorState state = entry.State;
                entry = null; original = null;
                InventoryCursorRun run = WalkCursor(id, ref query, state, ref work, cut, cancellation);
                state = null;
                bool usable = _terms.UpdateCursor(id, run.State);
                Outcome late = Late(cut, cancellation);
                if (late != Outcome.Done)
                {
                    keep = usable;
                    return SourceStopped(late == Outcome.Expired ? InventoryCursorRunStatus.Expired :
                        InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, usable ? SourceProgress(run.State, token) : null);
                }
                if (!usable) return SourceStopped(InventoryCursorRunStatus.Stale, SourceReadIssue.None, null);
                keep = run.Status == InventoryCursorRunStatus.Scanning || run.Status == InventoryCursorRunStatus.Expired ||
                    run.Status == InventoryCursorRunStatus.Cancelled || run.Status == InventoryCursorRunStatus.Complete && run.State.More;
                if (run.Status != InventoryCursorRunStatus.Complete)
                    return SourceStopped(run.Status, run.Issue, keep ? SourceProgress(run.State, token) : null);
                InventorySourceHeader source = run.State.Census.Source;
                bool pinnedHistory = query.Operation == InventoryReadOperation.Source && source != null &&
                    source.Execution != null && source.Execution.Storage == SealedExecutionStorage.PinnedHistory &&
                    (query.List == SealedSourceList.Commands || query.List == SealedSourceList.Lifecycle);
                InventorySourceReadResult answer = pinnedHistory ? ReadPinnedSourceRows(id, query, run.State, token,
                    work, cut, cancellation) : SourceReady(query, run.State, token);
                keep = answer.Page != null && answer.Page.End == SourcePageEnd.More;
                keep |= answer.Status == InventoryCursorRunStatus.Scanning ||
                    (answer.Status == InventoryCursorRunStatus.Expired || answer.Status == InventoryCursorRunStatus.Cancelled) && answer.Progress != null;
                late = Late(cut, cancellation);
                if (late == Outcome.Done) return answer;
                if (pinnedHistory && answer.Status == InventoryCursorRunStatus.Complete)
                {
                    // [Constraint] a provider page may have advanced its own cursor, but no row is returned after this
                    //   cut. Restart ER at the same requested ordinal on a later legitimate retry, never skip that row.
                    ResetPinnedHistory(id);
                    _terms.UpdateCursor(id, HistoryCursorPosition(run.State, run.State.PageStart));
                }
                keep = true;
                return SourceStopped(late == Outcome.Expired ? InventoryCursorRunStatus.Expired :
                    InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, SourceProgress(run.State, token));
            }
            finally { _terms.LeaveCursor(id, !keep); DrainReadMemory(); }
        }

        private static SourceReadProgress SourceProgress(InventoryCursorState state, string token)
        { return new SourceReadProgress(state.CompletedPasses, state.InputOffset, new SourceReadCursor(token)); }

        // [Constraint] assemble the final public reply while the synchronous owner allowance is still held. The entry
        //   wrapper returns this already-built value after joined cleanup; it does not allocate the output graph after
        //   release.
        private static InventorySourceReadResult SourceValue(InventoryCursorRunStatus status, SourceReadIssue issue,
            SourceManifest manifest, SealedSourcePage page, SourceReadProgress progress, bool missing)
        {
            SourceStatus openStatus = status == InventoryCursorRunStatus.Complete ? SourceStatus.Opened :
                status == InventoryCursorRunStatus.Absent ? SourceStatus.NotSealed :
                status == InventoryCursorRunStatus.Scanning ? SourceStatus.Scanning :
                status == InventoryCursorRunStatus.Expired ? SourceStatus.Expired :
                status == InventoryCursorRunStatus.Cancelled ? SourceStatus.Cancelled :
                status == InventoryCursorRunStatus.Refused ? SourceStatus.Refused :
                status == InventoryCursorRunStatus.Stale ? SourceStatus.StaleContinuation : SourceStatus.Unavailable;
            SourcePageStatus pageStatus = status == InventoryCursorRunStatus.Complete ?
                missing ? SourcePageStatus.Missing : SourcePageStatus.Page :
                status == InventoryCursorRunStatus.Scanning ? SourcePageStatus.Scanning :
                status == InventoryCursorRunStatus.Expired ? SourcePageStatus.Expired :
                status == InventoryCursorRunStatus.Cancelled ? SourcePageStatus.Cancelled :
                status == InventoryCursorRunStatus.Refused ? SourcePageStatus.Refused :
                status == InventoryCursorRunStatus.Stale ? SourcePageStatus.StaleContinuation : SourcePageStatus.Unavailable;
            return new InventorySourceReadResult(status, issue, manifest, page, progress, missing,
                new SourceAnswer(openStatus, manifest, progress, issue), new SourcePageAnswer(pageStatus, page, progress, issue));
        }
        private static InventorySourceReadResult SourceStopped(InventoryCursorRunStatus status, SourceReadIssue issue,
            SourceReadProgress progress)
        { return SourceValue(status, issue, null, null, progress, false); }

        private static SourceManifest SourceDescriptor(InventoryCensus census)
        {
            InventorySourceHeader source = census.Source;
            if (source == null) return null;
            InventorySourceLedgerCounts original = source.OriginalCounts;
            var counts = new SealedSourceCounts(original.Commands < 0 ? (long?)null :
                source.Encoding == SealedSourceEncoding.PinnedManifest ? original.Commands : census.Commands,
                original.Lifecycle < 0 ? (long?)null : original.Lifecycle,
                original.Entries < 0 ? (long?)null : original.Entries, original.Jobs < 0 ? (long?)null : original.Jobs,
                original.Triggers < 0 ? (long?)null : original.Triggers, original.Gaps < 0 ? (long?)null : original.Gaps);
            var reference = new SealedSourceReference(source.Binding, source.ManifestDigest,
                source.InventoryRevision, source.Encoding);
            return new SourceManifest(reference, counts, source.Policy, source.Series, source.Completeness, source.Execution);
        }

        private static InventorySourceReadResult SourceReady(InventoryCursorQuery query, InventoryCursorState state, string token)
        {
            SourceManifest manifest = SourceDescriptor(state.Census);
            if (manifest == null) return SourceStopped(query.Operation == InventoryReadOperation.OpenSource
                ? InventoryCursorRunStatus.Absent : InventoryCursorRunStatus.Unavailable,
                query.Operation == InventoryReadOperation.OpenSource ? SourceReadIssue.None : SourceReadIssue.ExpectedDataMissing, null);
            if (query.Operation == InventoryReadOperation.OpenSource)
            {
                return query.Digest == null || string.Equals(query.Digest, manifest.Reference.ManifestDigest)
                    ? SourceValue(InventoryCursorRunStatus.Complete, SourceReadIssue.None, manifest, null, null, false)
                    : SourceStopped(InventoryCursorRunStatus.Refused, SourceReadIssue.DigestMismatch, null);
            }
            if (!InventoryReadQueries.SameSource(query.Source, manifest.Reference))
                return SourceStopped(InventoryCursorRunStatus.Refused, SourceReadIssue.DigestMismatch, null);
            bool missing;
            switch (query.List)
            {
                case SealedSourceList.Commands: missing = !manifest.Counts.Commands.HasValue; break;
                case SealedSourceList.Lifecycle: missing = !manifest.Counts.Lifecycle.HasValue; break;
                case SealedSourceList.Entries: missing = !manifest.Counts.Entries.HasValue; break;
                case SealedSourceList.Jobs: missing = !manifest.Counts.Jobs.HasValue; break;
                case SealedSourceList.Triggers: missing = !manifest.Counts.Triggers.HasValue; break;
                case SealedSourceList.Gaps: missing = !manifest.Counts.Gaps.HasValue; break;
                default:
                    if (state.SelectedParent == null)
                        return SourceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ExpectedDataMissing, null);
                    missing = !state.SelectedParent.EnumeratedUseCount.HasValue; break;
            }
            if (missing) return SourceValue(InventoryCursorRunStatus.Complete, SourceReadIssue.None, null, null, null, true);
            SourcePageEnd end = state.More ? SourcePageEnd.More : SourcePageEnd.Complete;
            SourceReadCursor continuation = state.More ? new SourceReadCursor(token) : null;
            InventoryLogRow row = state.Page.Length == 0 ? null : state.Page[0];
            SealedSourcePage page;
            switch (query.List)
            {
                case SealedSourceList.Commands:
                    page = new SealedSourcePage(query.Source, state.PageStart, row == null ? ImmutableArray<CommandFact>.Empty :
                        ImmutableArray.Create(row.Command), end, continuation); break;
                case SealedSourceList.Lifecycle:
                    page = new SealedSourcePage(query.Source, state.PageStart, row == null ? ImmutableArray<LifecycleFact>.Empty :
                        ImmutableArray.Create(row.Lifecycle), end, continuation); break;
                case SealedSourceList.Entries:
                    page = new SealedSourcePage(query.Source, state.PageStart, row == null ? ImmutableArray<ManifestEntry>.Empty :
                        ImmutableArray.Create(row.Entry), end, continuation); break;
                case SealedSourceList.Jobs:
                    page = new SealedSourcePage(query.Source, state.PageStart, row == null ? ImmutableArray<SealedJob>.Empty :
                        ImmutableArray.Create(row.SealedJob), end, continuation); break;
                case SealedSourceList.Triggers:
                    page = new SealedSourcePage(query.Source, state.PageStart, row == null ? ImmutableArray<TriggerFact>.Empty :
                        ImmutableArray.Create(row.Trigger), end, continuation); break;
                case SealedSourceList.Gaps:
                    page = new SealedSourcePage(query.Source, state.PageStart, row == null ? ImmutableArray<EvidenceGap>.Empty :
                        ImmutableArray.Create(row.Gap), end, continuation); break;
                default:
                    page = new SealedSourcePage(query.Source, query.Parent, state.PageStart, row == null ? ImmutableArray<ItemUse>.Empty :
                        ImmutableArray.Create(row.Use), end, continuation); break;
            }
            return SourceValue(InventoryCursorRunStatus.Complete, SourceReadIssue.None, null, page, null, false);
        }
    }
}
