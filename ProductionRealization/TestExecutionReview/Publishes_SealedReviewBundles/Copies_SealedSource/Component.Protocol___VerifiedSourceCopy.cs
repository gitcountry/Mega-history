// ◆ Streams exact qualified source pages into one owned publication scope; no whole history/file buffers.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class VerifiedSourceCopy : IReviewPublication
    {
        private readonly IEvidenceRead _evidence;
        private readonly IProjectionRules _projection;
        private readonly IPublicationStore _store;
        private readonly SourceReadPageBudget _sourcePageBudget;
        private readonly SourceReadWorkBudget _sourceWorkBudget;
        private readonly long _maxSourceReturnedDecodedBytes;
        private readonly int _maxTimelineRunRows;

        internal VerifiedSourceCopy(IEvidenceRead evidence, IProjectionRules projection, IPublicationStore store,
            SourceReadPageBudget sourcePageBudget, SourceReadWorkBudget sourceWorkBudget,
            long maxSourceReturnedDecodedBytes, int maxTimelineRunRows)
        {
            _evidence = evidence; _projection = projection; _store = store;
            _sourcePageBudget = sourcePageBudget; _sourceWorkBudget = sourceWorkBudget;
            _maxSourceReturnedDecodedBytes = maxSourceReturnedDecodedBytes; _maxTimelineRunRows = maxTimelineRunRows;
        }

        public PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Grant == null || request.Grant.Binding == null
                || string.IsNullOrEmpty(request.ManifestDigest) || _evidence == null || _projection == null || _store == null
                || _sourcePageBudget == null || _sourcePageBudget.MaxItems < 1 || _sourcePageBudget.MaxPayloadBytes < 1
                || _sourceWorkBudget == null || _sourceWorkBudget.MaxInputBytes < 1
                || _maxSourceReturnedDecodedBytes < 1 || _maxTimelineRunRows < 1) return Result(PublicationStatus.Unavailable);
            PublicationResult existing = ReadStanding(request, cancellation);
            if (existing != null) return existing;
            IPublicationStage stage;
            PublicationStageAdmission admission = _store.Admit(request.Grant, _maxSourceReturnedDecodedBytes,
                _maxTimelineRunRows, _sourcePageBudget.MaxPayloadBytes, request.Cut, cancellation, out stage);
            if (admission != PublicationStageAdmission.Admitted || stage == null) return Result(AdmissionStatus(admission));
            PublicationResult result;
            bool closed = false;
            try { result = Copy(request, stage, cancellation); }
            catch (Exception invalid) when (invalid is ArgumentException || invalid is OverflowException)
            { result = Result(PublicationStatus.Unavailable); }
            finally { closed = stage.Close(); }
            if (result == null) result = Result(PublicationStatus.Unavailable);
            bool uncertainCommit = result.Status == PublicationStatus.Uncertain;
            if (!closed && (result.Status == PublicationStatus.Completed || result.Status == PublicationStatus.Existing))
                result = new PublicationResult(PublicationStatus.Uncertain, result.Publication, null);
            PublicationStatus? ended = stage.Checkpoint();
            return ended.HasValue && !uncertainCommit ? Result(ended.Value) : result;
        }

        private PublicationResult Copy(PublishRequest request, IPublicationStage stage, CancellationToken cancellation)
        {
            PublicationStatus? stopped = null;
            SourceManifest source = OpenSource(request, stage, cancellation, ref stopped);
            if (stopped.HasValue) return Result(stopped.Value);
            ExecutionSpine spine = _projection.ProjectSpine(source);
            ContentKind content = _projection.SelectContent(spine.Terminal);
            string policy = _projection.PolicyLimit(source.Policy);
            bool transient = false;
            for (int pass = 0; pass < 2; pass++)
            {
                bool writing = pass == 1;
                if ((stopped = stage.Header(source, content, spine)).HasValue) return Result(stopped.Value);
                Walk(source, SealedSourceList.Commands, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue) return Result(stopped.Value);
                Walk(source, SealedSourceList.Lifecycle, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue || (stopped = stage.EndList(PublishedReviewList.Timeline)).HasValue) return Result(stopped.Value);
                transient |= Walk(source, SealedSourceList.Entries, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue || (stopped = stage.EndList(PublishedReviewList.Index)).HasValue) return Result(stopped.Value);
                Walk(source, SealedSourceList.Jobs, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue || (stopped = stage.EndList(PublishedReviewList.Jobs)).HasValue) return Result(stopped.Value);
                Walk(source, SealedSourceList.Triggers, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue || (stopped = stage.EndList(PublishedReviewList.Triggers)).HasValue) return Result(stopped.Value);
                if (policy != null && (stopped = stage.Coverage(policy)).HasValue) return Result(stopped.Value);
                Walk(source, SealedSourceList.Gaps, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue || (stopped = stage.EndList(PublishedReviewList.Gaps)).HasValue) return Result(stopped.Value);
                if ((stopped = stage.EndList(PublishedReviewList.CoverageLimits)).HasValue) return Result(stopped.Value);
                transient |= CopySeries(source, stage, writing, request.Cut, cancellation, ref stopped);
                if (stopped.HasValue) return Result(stopped.Value);
                if (!writing && (stopped = stage.BeginWrite()).HasValue) return Result(stopped.Value);
            }
            return stage.Complete(transient);
        }

        private PublicationResult ReadStanding(PublishRequest request, CancellationToken cancellation)
        {
            PublicationReadCursor cursor = null; PublicationReadProgress previous = null;
            try
            {
                while (true)
                {
                    PublicationAnswer answer = _store.ReadPublication(new ReadPublicationRequest(request.Grant.Binding,
                        new PublicationReadWorkBudget(_sourceWorkBudget.MaxInputBytes), cursor, request.Cut), cancellation);
                    if (answer == null) return Result(PublicationStatus.Unavailable);
                    cursor = answer.Progress?.Continuation ?? cursor;
                    if (answer.Status == PublicationReadStatus.Scanning)
                    {
                        if (!Advances(answer.Progress, previous)) return Result(PublicationStatus.Unavailable);
                        previous = answer.Progress; continue;
                    }
                    switch (answer.Status)
                    {
                        case PublicationReadStatus.Absent: return null;
                        case PublicationReadStatus.Found:
                            return answer.Publication != null && string.Equals(answer.Publication.ManifestDigest, request.ManifestDigest, StringComparison.Ordinal)
                                ? new PublicationResult(PublicationStatus.Existing, answer.Publication, null) : Result(PublicationStatus.Unavailable);
                        case PublicationReadStatus.Failed:
                            return answer.Failure != null && string.Equals(answer.Failure.ManifestDigest, request.ManifestDigest, StringComparison.Ordinal)
                                ? new PublicationResult(PublicationStatus.Failed, null, answer.Failure) : Result(PublicationStatus.Unavailable);
                        case PublicationReadStatus.Incomplete: return Result(PublicationStatus.Incomplete);
                        case PublicationReadStatus.Expired: return Result(PublicationStatus.Expired);
                        case PublicationReadStatus.Cancelled: return Result(PublicationStatus.Cancelled);
                        default: return Result(PublicationStatus.Unavailable);
                    }
                }
            }
            finally { _store.ReleasePublicationRead(cursor); }
        }

        private SourceManifest OpenSource(PublishRequest request, IPublicationStage stage, CancellationToken cancellation, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return null;
            SourceReadCursor cursor = null; SourceReadProgress previous = null;
            try
            {
                while (true)
                {
                    if ((stopped = stage.Checkpoint()).HasValue) return null;
                    SourceAnswer answer = _evidence.OpenSource(new OpenSourceRequest(request.Grant.Binding,
                        request.ManifestDigest, _sourceWorkBudget, cursor, request.Cut), cancellation);
                    if (answer == null) { stopped = PublicationStatus.Unavailable; return null; }
                    cursor = answer.Progress?.Continuation ?? cursor;
                    if (answer.Status == SourceStatus.Scanning)
                    {
                        if (!Advances(answer.Progress, previous)) { stopped = PublicationStatus.Unavailable; return null; }
                        previous = answer.Progress; continue;
                    }
                    if (answer.Status == SourceStatus.Expired) { stopped = PublicationStatus.Expired; return null; }
                    if (answer.Status == SourceStatus.Cancelled) { stopped = PublicationStatus.Cancelled; return null; }
                    SourceManifest source = answer.Manifest;
                    if (answer.Status != SourceStatus.Opened || source == null || source.Reference == null
                        || !SameBinding(source.Reference.Binding, request.Grant.Binding)
                        || !string.Equals(source.Reference.ManifestDigest, request.ManifestDigest, StringComparison.Ordinal)) { stopped = PublicationStatus.Unavailable; return null; }
                    return source;
                }
            }
            finally { _evidence.ReleaseSourceRead(cursor); }
        }

        private bool Walk(SourceManifest source, SealedSourceList list, IPublicationStage stage, bool writing,
            MonotonicCut cut, CancellationToken cancellation, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return false;
            const long queryStart = 0;
            long expectedOrdinal = queryStart; SourceReadCursor cursor = null; SourceReadProgress previous = null; bool transient = false;
            int maxItems = list == SealedSourceList.Commands || list == SealedSourceList.Lifecycle
                ? Math.Min(_sourcePageBudget.MaxItems, _maxTimelineRunRows) : _sourcePageBudget.MaxItems;
            var budget = new SourceReadPageBudget(maxItems, _sourcePageBudget.MaxPayloadBytes);
            try
            {
                while (true)
                {
                    if ((stopped = stage.Checkpoint()).HasValue) return false;
                    SourcePageAnswer answer = _evidence.ReadSourcePage(new ReadSourcePageRequest(source.Reference,
                        list, queryStart, budget, _sourceWorkBudget, cursor, cut), cancellation);
                    if (answer == null) { stopped = PublicationStatus.Unavailable; return false; }
                    cursor = answer.Page?.Continuation ?? answer.Progress?.Continuation ?? cursor;
                    if (answer.Status == SourcePageStatus.Scanning)
                    {
                        if (!Advances(answer.Progress, previous)) { stopped = PublicationStatus.Unavailable; return false; }
                        previous = answer.Progress; continue;
                    }
                    if (answer.Status == SourcePageStatus.Expired || answer.Status == SourcePageStatus.Cancelled)
                    { stopped = answer.Status == SourcePageStatus.Expired ? PublicationStatus.Expired : PublicationStatus.Cancelled; return false; }
                    SealedSourcePage page = answer.Page;
                    if (answer.Status != SourcePageStatus.Page || page == null || !SameSource(page.Source, source.Reference)
                        || page.List != list || page.FromIndex != expectedOrdinal || page.ParentItem != null) { stopped = PublicationStatus.Unavailable; return false; }
                    int count = PageCount(page);
                    if (count < 0 || count > maxItems || page.End != SourcePageEnd.More && page.End != SourcePageEnd.Complete
                        || page.End == SourcePageEnd.More && (count == 0 || page.Continuation == null)
                        || page.End == SourcePageEnd.Complete && page.Continuation != null) { stopped = PublicationStatus.Unavailable; return false; }
                    switch (list)
                    {
                        case SealedSourceList.Commands: CommandRun(page, stage, ref stopped); if (stopped.HasValue) return false; break;
                        case SealedSourceList.Lifecycle: LifecycleRun(page, stage, ref stopped); if (stopped.HasValue) return false; break;
                        case SealedSourceList.Entries:
                            foreach (ManifestEntry entry in page.Entries)
                            {
                                if (entry == null || entry.Item == null) { stopped = PublicationStatus.Unavailable; return false; }
                                if ((stopped = stage.Index(new IndexEntry(entry.Item, entry.Producer, entry.Occurrence, entry.UseSummary, entry.Payload, entry.ReviewCopy))).HasValue) return false;
                                long? uses = entry.UseSummary != null && entry.UseSummary.Standing == ItemUseSetStanding.Present
                                    ? entry.UseSummary.Count : null;
                                if (!uses.HasValue) uses = WalkUses(source.Reference, entry.Item, stage, false, cut, cancellation, ref stopped);
                                if (stopped.HasValue) return false;
                                if (entry.UseSummary != null && entry.UseSummary.Standing == ItemUseSetStanding.Missing && uses.HasValue) { stopped = PublicationStatus.Unavailable; return false; }
                                if ((stopped = stage.BeginUses(uses)).HasValue) return false;
                                if (uses.HasValue)
                                {
                                    long? copied = WalkUses(source.Reference, entry.Item, stage, true, cut, cancellation, ref stopped);
                                if (stopped.HasValue) return false;
                                    if (copied != uses) { stopped = PublicationStatus.Unavailable; return false; }
                                }
                                if ((stopped = stage.EndIndex()).HasValue) return false;
                                if (entry.ReviewCopy && entry.Payload == SealedPayload.Present)
                                {
                                    if ((stopped = stage.BeginPayload(entry.Item)).HasValue) return false;
                                    bool uncertain = writing && CopyPayload(source.Reference.Binding, entry.Item, stage, cut, cancellation, ref stopped);
                                if (stopped.HasValue) return false;
                                    transient |= uncertain; if ((stopped = stage.EndPayload(writing && !uncertain)).HasValue) return false;
                                }
                            }
                            break;
                        case SealedSourceList.Jobs: foreach (SealedJob job in page.Jobs) if ((stopped = stage.Job(job)).HasValue) return false; break;
                        case SealedSourceList.Triggers: foreach (TriggerFact trigger in page.Triggers) if ((stopped = stage.Trigger(trigger)).HasValue) return false; break;
                        case SealedSourceList.Gaps:
                            foreach (EvidenceGap gap in page.Gaps) { if ((stopped = stage.Gap(gap)).HasValue) return false; if ((stopped = stage.Coverage(_projection.GapLimit(gap))).HasValue) return false; }
                            break;
                        default: stopped = PublicationStatus.Unavailable; return false;
                    }
                    expectedOrdinal = checked(expectedOrdinal + count);
                    if (page.End == SourcePageEnd.Complete)
                    {
                        long? declared = DeclaredCount(source.Counts, list);
                        if (declared.HasValue && declared.Value != expectedOrdinal) { stopped = PublicationStatus.Unavailable; return false; }
                        return transient;
                    }
                    cursor = page.Continuation; previous = null;
                }
            }
            finally { _evidence.ReleaseSourceRead(cursor); }
        }

        private long? WalkUses(SealedSourceReference source, EvidenceReference parent, IPublicationStage stage, bool emit,
            MonotonicCut cut, CancellationToken cancellation, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return null;
            const long queryStart = 0;
            long expectedOrdinal = queryStart; SourceReadCursor cursor = null; SourceReadProgress previous = null;
            try
            {
                while (true)
                {
                    if ((stopped = stage.Checkpoint()).HasValue) return null;
                    SourcePageAnswer answer = _evidence.ReadSourcePage(new ReadSourcePageRequest(source, parent, queryStart,
                        _sourcePageBudget, _sourceWorkBudget, cursor, cut), cancellation);
                    if (answer == null) { stopped = PublicationStatus.Unavailable; return null; }
                    cursor = answer.Page?.Continuation ?? answer.Progress?.Continuation ?? cursor;
                    if (answer.Status == SourcePageStatus.Scanning)
                    {
                        if (!Advances(answer.Progress, previous)) { stopped = PublicationStatus.Unavailable; return null; }
                        previous = answer.Progress; continue;
                    }
                    if (answer.Status == SourcePageStatus.Expired || answer.Status == SourcePageStatus.Cancelled)
                    { stopped = answer.Status == SourcePageStatus.Expired ? PublicationStatus.Expired : PublicationStatus.Cancelled; return null; }
                    if (answer.Status == SourcePageStatus.Missing)
                    { if (expectedOrdinal != queryStart) { stopped = PublicationStatus.Unavailable; return null; } return null; }
                    SealedSourcePage page = answer.Page;
                    if (answer.Status != SourcePageStatus.Page || page == null || !SameSource(source, page.Source)
                        || !SameItem(parent, page.ParentItem) || page.List != SealedSourceList.ItemUses
                        || page.FromIndex != expectedOrdinal || page.ItemUses.IsDefault || page.ItemUses.Length > _sourcePageBudget.MaxItems
                        || page.End != SourcePageEnd.More && page.End != SourcePageEnd.Complete
                        || page.End == SourcePageEnd.More && (page.ItemUses.Length == 0 || page.Continuation == null)
                        || page.End == SourcePageEnd.Complete && page.Continuation != null) { stopped = PublicationStatus.Unavailable; return null; }
                    if (emit) foreach (ItemUse use in page.ItemUses) if ((stopped = stage.Use(use)).HasValue) return null;
                    expectedOrdinal = checked(expectedOrdinal + page.ItemUses.Length);
                    if (page.End == SourcePageEnd.Complete) return expectedOrdinal;
                    cursor = page.Continuation; previous = null;
                }
            }
            finally { _evidence.ReleaseSourceRead(cursor); }
        }

        private void CommandRun(SealedSourcePage page, IPublicationStage stage, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return;
            var rows = new TimelineEntry[page.Commands.Length]; var keys = new TimelineOrderKey[rows.Length];
            for (int at = 0; at < rows.Length; at++)
            {
                CommandFact command = page.Commands[at];
                if (command == null || command.Admission == null) { stopped = PublicationStatus.Unavailable; return; }
                rows[at] = new TimelineEntry(TimelineEntryKind.Command, command, null);
                keys[at] = new TimelineOrderKey(command.Admission.Revision, TimelineEntryKind.Command, checked(page.FromIndex + at));
            }
            ImmutableArray<TimelineOrderKey> frozen = ImmutableArray.Create(keys);
            if ((stopped = stage.TimelineRun(ImmutableArray.Create(rows), frozen, _projection.OrderRun(frozen, _maxTimelineRunRows))).HasValue) return;
        }
        private void LifecycleRun(SealedSourcePage page, IPublicationStage stage, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return;
            var rows = new TimelineEntry[page.Lifecycle.Length]; var keys = new TimelineOrderKey[rows.Length];
            for (int at = 0; at < rows.Length; at++)
            {
                LifecycleFact fact = page.Lifecycle[at]; if (fact == null) { stopped = PublicationStatus.Unavailable; return; }
                rows[at] = new TimelineEntry(TimelineEntryKind.Lifecycle, null, fact);
                keys[at] = new TimelineOrderKey(fact.Revision, TimelineEntryKind.Lifecycle, checked(page.FromIndex + at));
            }
            ImmutableArray<TimelineOrderKey> frozen = ImmutableArray.Create(keys);
            if ((stopped = stage.TimelineRun(ImmutableArray.Create(rows), frozen, _projection.OrderRun(frozen, _maxTimelineRunRows))).HasValue) return;
        }

        private bool CopyPayload(ExecutionBinding binding, EvidenceReference item, IPublicationStage stage,
            MonotonicCut cut, CancellationToken cancellation, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return false;
            long from = 0;
            do
            {
                if ((stopped = stage.Checkpoint()).HasValue) return false;
                PayloadAnswer answer = _evidence.ReadPayload(new PayloadRequest(binding, item, from,
                    Math.Min(_sourcePageBudget.MaxPayloadBytes, Math.Max(1, item.Length - from)), cut), cancellation);
                if (answer == null) return true;
                if (answer.Status == PayloadStatus.Expired) { stopped = PublicationStatus.Expired; return false; }
                if (answer.Status == PayloadStatus.Cancelled) { stopped = PublicationStatus.Cancelled; return false; }
                if (answer.Status == PayloadStatus.Missing || answer.Status == PayloadStatus.Retired
                    || answer.Status == PayloadStatus.Unavailable && answer.Unavailable == RetainedDataUnavailableReason.ExpectedDataMissing)
                { if ((stopped = stage.LostPayload(item, PublicationFailureReason.SourcePayloadLost)).HasValue) return false; return false; }
                if (answer.Status == PayloadStatus.Unavailable && answer.Unavailable == RetainedDataUnavailableReason.DigestMismatch)
                { if ((stopped = stage.LostPayload(item, PublicationFailureReason.SourcePayloadMismatch)).HasValue) return false; return false; }
                if (answer.Status != PayloadStatus.Bytes) return true;
                if (answer.TotalLength != item.Length || !string.Equals(answer.Sha256, item.Sha256, StringComparison.Ordinal))
                { if ((stopped = stage.LostPayload(item, PublicationFailureReason.SourcePayloadMismatch)).HasValue) return false; return false; }
                if (answer.Bytes.IsDefault || answer.Bytes.Length > item.Length - from
                    || answer.Bytes.Length > _sourcePageBudget.MaxPayloadBytes || answer.Bytes.Length == 0 && from < item.Length) return true;
                if ((stopped = stage.Payload(answer.Bytes)).HasValue) return false; from += answer.Bytes.Length;
            }
            while (from < item.Length);
            return false;
        }

        private bool CopySeries(SourceManifest source, IPublicationStage stage, bool writing,
            MonotonicCut cut, CancellationToken cancellation, ref PublicationStatus? stopped)
        {
            if (stopped.HasValue) return false;
            SampleSeriesReference expected = source.Series; if (expected == null) return false;
            if ((stopped = stage.BeginSeries(expected)).HasValue) return false; long from = 0;
            do
            {
                if ((stopped = stage.Checkpoint()).HasValue) return false;
                SeriesAnswer answer = _evidence.ReadSeries(new ReadSeriesRequest(source.Reference.Binding, expected,
                    from, _sourcePageBudget.MaxItems, cut), cancellation);
                if (answer == null) { if ((stopped = stage.EndSeries(false)).HasValue) return false; return true; }
                if (answer.Status == SeriesReadStatus.Expired) { stopped = PublicationStatus.Expired; return false; }
                if (answer.Status == SeriesReadStatus.Cancelled) { stopped = PublicationStatus.Cancelled; return false; }
                if (answer.Status == SeriesReadStatus.Unavailable && answer.Unavailable == RetainedDataUnavailableReason.DigestMismatch)
                { if (writing) if ((stopped = stage.LostSeries(PublicationFailureReason.SeriesMismatch)).HasValue) return false; if ((stopped = stage.EndSeries(false)).HasValue) return false; return !writing; }
                if (answer.Status == SeriesReadStatus.Unavailable && answer.Unavailable == RetainedDataUnavailableReason.ExpectedDataMissing)
                { if (writing) if ((stopped = stage.LostSeries(PublicationFailureReason.SeriesUnreadable)).HasValue) return false; if ((stopped = stage.EndSeries(false)).HasValue) return false; return !writing; }
                if (answer.Status != SeriesReadStatus.Read || answer.Samples.IsDefault || answer.Total != expected.Count
                    || answer.Samples.Length > _sourcePageBudget.MaxItems || answer.Samples.Length > expected.Count - from
                    || answer.Samples.Length == 0 && from < expected.Count)
                { if ((stopped = stage.EndSeries(false)).HasValue) return false; return true; }
                foreach (Mega.TestExecution.Observes_HostMachine.MachineSample sample in answer.Samples) if ((stopped = stage.Sample(sample)).HasValue) return false;
                from += answer.Samples.Length;
                if (answer.Exhausted != (from == expected.Count)) { if ((stopped = stage.EndSeries(false)).HasValue) return false; return true; }
            }
            while (from < expected.Count);
            if ((stopped = stage.EndSeries(true)).HasValue) return false; return false;
        }

        private static int PageCount(SealedSourcePage page)
        {
            switch (page.List)
            {
                case SealedSourceList.Commands: return page.Commands.IsDefault ? -1 : page.Commands.Length;
                case SealedSourceList.Lifecycle: return page.Lifecycle.IsDefault ? -1 : page.Lifecycle.Length;
                case SealedSourceList.Entries: return page.Entries.IsDefault ? -1 : page.Entries.Length;
                case SealedSourceList.Jobs: return page.Jobs.IsDefault ? -1 : page.Jobs.Length;
                case SealedSourceList.Triggers: return page.Triggers.IsDefault ? -1 : page.Triggers.Length;
                case SealedSourceList.Gaps: return page.Gaps.IsDefault ? -1 : page.Gaps.Length;
                default: return -1;
            }
        }
        private static long? DeclaredCount(SealedSourceCounts counts, SealedSourceList list)
        {
            if (counts == null) return null;
            switch (list)
            {
                case SealedSourceList.Commands: return counts.Commands; case SealedSourceList.Lifecycle: return counts.Lifecycle;
                case SealedSourceList.Entries: return counts.Entries; case SealedSourceList.Jobs: return counts.Jobs;
                case SealedSourceList.Triggers: return counts.Triggers; case SealedSourceList.Gaps: return counts.Gaps;
                default: return null;
            }
        }
        private static bool Advances(SourceReadProgress next, SourceReadProgress previous)
        { return next != null && next.Continuation != null && next.CompletedPasses >= 0 && next.NextInputOffset >= 0
            && (previous == null ? next.CompletedPasses > 0 || next.NextInputOffset > 0
                : next.CompletedPasses > previous.CompletedPasses || next.CompletedPasses == previous.CompletedPasses && next.NextInputOffset > previous.NextInputOffset); }
        private static bool Advances(PublicationReadProgress next, PublicationReadProgress previous)
        { return next != null && next.Continuation != null && next.CompletedPasses >= 0 && next.NextInputOffset >= 0
            && (previous == null ? next.CompletedPasses > 0 || next.NextInputOffset > 0
                : next.CompletedPasses > previous.CompletedPasses || next.CompletedPasses == previous.CompletedPasses && next.NextInputOffset > previous.NextInputOffset); }
        private static bool SameSource(SealedSourceReference left, SealedSourceReference right)
        { return left != null && right != null && SameBinding(left.Binding, right.Binding) && left.InventoryRevision == right.InventoryRevision
            && left.ManifestEncoding == right.ManifestEncoding && string.Equals(left.ManifestDigest, right.ManifestDigest, StringComparison.Ordinal); }
        private static bool SameBinding(ExecutionBinding left, ExecutionBinding right)
        { return left != null && right != null && left.Root != null && right.Root != null
            && string.Equals(left.Root.Identity, right.Root.Identity, StringComparison.Ordinal)
            && SameExecution(left.ExecutionId, right.ExecutionId)
            && string.Equals(left.ActivationId, right.ActivationId, StringComparison.Ordinal); }
        private static bool SameItem(EvidenceReference left, EvidenceReference right)
        { return left != null && right != null && left.InventoryRevision == right.InventoryRevision && left.Length == right.Length
            && SameExecution(left.ExecutionId, right.ExecutionId) && string.Equals(left.ItemId, right.ItemId, StringComparison.Ordinal)
            && string.Equals(left.Generation, right.Generation, StringComparison.Ordinal) && string.Equals(left.Sha256, right.Sha256, StringComparison.Ordinal); }
        private static bool SameExecution(string left, string right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int at = 0; at < left.Length; at++)
            {
                char first = left[at], second = right[at];
                if (first >= 'A' && first <= 'Z') first = (char)(first + ('a' - 'A'));
                if (second >= 'A' && second <= 'Z') second = (char)(second + ('a' - 'A'));
                if (first != second) return false;
            }
            return true;
        }
        private static PublicationStatus AdmissionStatus(PublicationStageAdmission answer)
        {
            switch (answer)
            {
                case PublicationStageAdmission.StaleAuthority: return PublicationStatus.StaleAuthority;
                case PublicationStageAdmission.Expired: return PublicationStatus.Expired;
                case PublicationStageAdmission.Cancelled: return PublicationStatus.Cancelled;
                default: return PublicationStatus.Unavailable;
            }
        }
        private static PublicationResult Result(PublicationStatus status) { return new PublicationResult(status, null, null); }
    }
}
