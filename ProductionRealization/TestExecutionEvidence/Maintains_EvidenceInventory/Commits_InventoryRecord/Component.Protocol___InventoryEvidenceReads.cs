// ◆ Live evidence selections expose only fully qualified bounded rows or complete header knowledge.
using System.Collections.Immutable;
using System.Threading;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private EvidenceAnswer ReadEvidenceRows(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            if (!InventoryReadQueries.Evidence(request) || request.Continuation != null &&
                string.IsNullOrEmpty(request.Continuation.Token))
                return EvidenceStopped(InventoryCursorRunStatus.Refused, SourceReadIssue.Invalid, null);
            var original = new InventoryCursorQuery(InventoryReadOperation.Evidence, request.Binding, Genesis,
                request.Expected, request.Selection, null, default(SealedSourceList), null, null,
                request.FromIndex, request.PageBudget);
            InventoryCursorEntry entry;
            long work = request.WorkBudget.MaxInputBytes;
            if (request.Continuation == null)
            {
                InventoryCursorStart started = StartCursor(original, work, request.Cut, cancellation);
                if (started.Entry == null)
                    return started.Status == InventoryCursorRunStatus.Absent && NamesRecord(request.Selection) ?
                        EvidenceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ExpectedDataMissing, null) :
                        EvidenceStopped(started.Status, started.Issue, null);
                entry = started.Entry; work = started.RemainingWork; started = null;
            }
            else
            {
                DrainReadMemory();
                entry = _terms.EnterCursor(request.Continuation.Token, InventoryReadOperation.Evidence);
                if (entry.Status != InventoryCursorEntryStatus.Entered)
                    return EvidenceStopped(entry.Status == InventoryCursorEntryStatus.Busy
                        ? InventoryCursorRunStatus.Unavailable : InventoryCursorRunStatus.Stale,
                        entry.Status == InventoryCursorEntryStatus.Busy ? SourceReadIssue.ReaderCapacity : SourceReadIssue.None, null);
            }
            long id = entry.Id;
            string token = entry.Token;
            bool keep = false;
            try
            {
                if (!InventoryReadQueries.Same(entry.Query, original))
                { keep = true; return EvidenceStopped(InventoryCursorRunStatus.Refused, SourceReadIssue.Invalid, null); }
                InventoryCursorQuery query = entry.Query;
                InventoryCursorState state = entry.State;
                entry = null; original = null;
                InventoryCursorRun run = WalkCursor(id, ref query, state, ref work, request.Cut, cancellation);
                state = null;
                bool usable = _terms.UpdateCursor(id, run.State);
                Outcome late = Late(request.Cut, cancellation);
                if (late != Outcome.Done)
                {
                    keep = usable;
                    return EvidenceStopped(late == Outcome.Expired ? InventoryCursorRunStatus.Expired :
                        InventoryCursorRunStatus.Cancelled, SourceReadIssue.None,
                        usable ? EvidenceProgress(run.State, token) : null);
                }
                if (!usable) { keep = false; return EvidenceStopped(InventoryCursorRunStatus.Stale, SourceReadIssue.None, null); }
                keep = run.Status == InventoryCursorRunStatus.Scanning || run.Status == InventoryCursorRunStatus.Expired ||
                    run.Status == InventoryCursorRunStatus.Cancelled || run.Status == InventoryCursorRunStatus.Complete && run.State.More;
                if (run.Status != InventoryCursorRunStatus.Complete)
                    return EvidenceStopped(run.Status, run.Issue, keep ? EvidenceProgress(run.State, token) : null);
                EvidenceAnswer answer = EvidenceReady(query, run.State, token);
                keep = answer.Page != null && answer.Page.End == SourcePageEnd.More;
                late = Late(request.Cut, cancellation);
                if (late == Outcome.Done) return answer;
                keep = true;
                return EvidenceStopped(late == Outcome.Expired ? InventoryCursorRunStatus.Expired :
                    InventoryCursorRunStatus.Cancelled, SourceReadIssue.None, EvidenceProgress(run.State, token));
            }
            finally { _terms.LeaveCursor(id, !keep); DrainReadMemory(); }
        }

        private static InventoryReadPin CursorPin(InventoryCursorQuery query)
        {
            InventoryReadPin exact = query.Expected == null ? null : query.Expected.ExactPin;
            return exact ?? new InventoryReadPin(query.Binding, query.Head.Revision, query.Head.EndOffset, query.Head.TailDigest);
        }
        private static EvidenceReadProgress EvidenceProgress(InventoryCursorState state, string token)
        { return new EvidenceReadProgress(state.CompletedPasses, state.InputOffset, new EvidenceReadCursor(token)); }

        private static EvidenceAnswer EvidenceStopped(InventoryCursorRunStatus status, SourceReadIssue issue,
            EvidenceReadProgress progress)
        {
            EvidenceReadStatus mapped = status == InventoryCursorRunStatus.Scanning ? EvidenceReadStatus.Scanning :
                status == InventoryCursorRunStatus.Expired ? EvidenceReadStatus.Expired :
                status == InventoryCursorRunStatus.Cancelled ? EvidenceReadStatus.Cancelled :
                status == InventoryCursorRunStatus.Stale ? EvidenceReadStatus.StaleContinuation :
                status == InventoryCursorRunStatus.Refused ? EvidenceReadStatus.Refused :
                status == InventoryCursorRunStatus.Absent ? EvidenceReadStatus.Absent :
                status == InventoryCursorRunStatus.Changing ? EvidenceReadStatus.Changing : EvidenceReadStatus.Unavailable;
            return new EvidenceAnswer(mapped, null, null, progress, issue);
        }

        private static EvidenceAnswer EvidenceReady(InventoryCursorQuery query, InventoryCursorState state, string token)
        {
            InventoryReadPin pin = CursorPin(query);
            InventoryCensus census = state.Census;
            if (pin.Revision != census.Revision) return EvidenceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.Corrupt, null);
            EvidenceReadSelection selection = query.Selection;
            EvidenceReadKind kind = selection.Kind;
            EvidenceReadPage page;
            if (kind == EvidenceReadKind.Summary)
            {
                SampleSeriesReference series = census.Series == null ? null :
                    new SampleSeriesReference(census.Samples, census.Series.Digest, census.Series.Revision);
                InventorySourceHeader source = census.Source;
                var counts = new EvidenceReadCounts(census.Producers, census.Items, census.Gaps, census.Jobs,
                    census.PendingJobs, census.OpenCleanup);
                var summary = new EvidenceSummary(source != null ? EvidenceStage.Sealed : census.Handoff != null
                    ? EvidenceStage.HandoffBound : EvidenceStage.Open, series, census.Handoff,
                    source == null ? null : source.ManifestDigest, source == null ? Completeness.Unknown : source.Completeness, counts);
                page = new EvidenceReadPage(pin, selection, summary);
            }
            else
            {
                bool exact = kind == EvidenceReadKind.Item || kind == EvidenceReadKind.Job || kind == EvidenceReadKind.JobCleanup;
                if (kind == EvidenceReadKind.ItemUsesPage && (state.SelectedParent == null ||
                    !state.SelectedParent.EnumeratedUseCount.HasValue))
                {
                    InventoryUseCensus uses = state.SelectedParent == null ? null : state.SelectedParent.UseFacts;
                    if (uses != null && uses.HeaderSeen && !uses.LedgerPresent && (uses.LegacyMissing ||
                        uses.Summary != null && uses.Summary.Standing == ItemUseSetStanding.Missing))
                    {
                        return new EvidenceAnswer(EvidenceReadStatus.Ready,
                            new EvidenceReadPage(pin, selection, state.PageStart, default(ImmutableArray<ItemUse>),
                                SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
                    }
                    if (state.SelectedParent != null || !census.Items.HasValue)
                        return EvidenceUnknown(pin, selection);
                    return EvidenceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ExpectedDataMissing, null);
                }
                if (exact && state.Page.Length == 0)
                {
                    bool known = kind == EvidenceReadKind.Item ? census.Items.HasValue :
                        kind == EvidenceReadKind.Job ? census.Jobs.HasValue : census.OpenCleanup.HasValue;
                    if (!known) return EvidenceUnknown(pin, selection);
                    if (kind != EvidenceReadKind.JobCleanup)
                        return EvidenceStopped(InventoryCursorRunStatus.Unavailable, SourceReadIssue.ExpectedDataMissing, null);
                    return new EvidenceAnswer(EvidenceReadStatus.SelectionAbsent, null,
                        new EvidenceReadConclusion(pin, selection, EvidenceSelectionIssue.None), null, SourceReadIssue.None);
                }
                SourcePageEnd end = exact || !state.More ? SourcePageEnd.Complete : SourcePageEnd.More;
                EvidenceReadCursor continuation = end == SourcePageEnd.More ? new EvidenceReadCursor(token) : null;
                long from = exact ? 0 : state.PageStart;
                InventoryLogRow row = state.Page.Length == 0 ? null : state.Page[0];
                switch (kind)
                {
                    case EvidenceReadKind.ProducersPage:
                        page = new EvidenceReadPage(pin, selection, from, row == null ? ImmutableArray<ProducerSummary>.Empty :
                            ImmutableArray.Create(row.Producer), end, continuation); break;
                    case EvidenceReadKind.Item:
                    case EvidenceReadKind.ItemsPage:
                        page = new EvidenceReadPage(pin, selection, from, row == null ? ImmutableArray<ItemSummary>.Empty :
                            ImmutableArray.Create(row.Item), end, continuation); break;
                    case EvidenceReadKind.GapsPage:
                        page = new EvidenceReadPage(pin, selection, from, row == null ? ImmutableArray<EvidenceGap>.Empty :
                            ImmutableArray.Create(row.Gap), end, continuation); break;
                    case EvidenceReadKind.Job:
                    case EvidenceReadKind.JobsPage:
                        page = new EvidenceReadPage(pin, selection, from, row == null ? ImmutableArray<JobSummary>.Empty :
                            ImmutableArray.Create(row.Job), end, continuation); break;
                    case EvidenceReadKind.JobCleanup:
                    case EvidenceReadKind.OpenCleanupPage:
                        page = new EvidenceReadPage(pin, selection, from, row == null ? ImmutableArray<CleanupDuty>.Empty :
                            ImmutableArray.Create(row.Cleanup), end, continuation); break;
                    default:
                        page = new EvidenceReadPage(pin, selection, from, row == null ? ImmutableArray<ItemUse>.Empty :
                            ImmutableArray.Create(row.Use), end, continuation); break;
                }
            }
            return new EvidenceAnswer(EvidenceReadStatus.Ready, page, null, null, SourceReadIssue.None);
        }

        private static EvidenceAnswer EvidenceUnknown(InventoryReadPin pin, EvidenceReadSelection selection)
        {
            return new EvidenceAnswer(EvidenceReadStatus.SelectionUnknown, null,
                new EvidenceReadConclusion(pin, selection, EvidenceSelectionIssue.KeyUnavailable), null, SourceReadIssue.None);
        }

        // The selections a present genesis head answers ExpectedDataMissing when their record is not found.
        private static bool NamesRecord(EvidenceReadSelection selection)
        {
            return selection.Kind == EvidenceReadKind.Item || selection.Kind == EvidenceReadKind.Job ||
                selection.Kind == EvidenceReadKind.ItemUsesPage;
        }
    }
}
