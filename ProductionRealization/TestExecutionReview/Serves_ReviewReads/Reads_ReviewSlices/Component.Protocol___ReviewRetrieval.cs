//◆ Scope: Project bounded views from one selected fact-prefix pair.
//◆ Best-known arts: sequential folds; least authority; immutable selection.
//◇ Minimal sufficiency: no bundle store, history copies, generic uses or genesis scan for every returned row.
using System;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReviewRetrieval : IReviewRead, IReviewRetirement
    {
        //◆ Invariant:    A continuation entering Evidence starts at sequence zero, inclusively.
        private const int CommandsStream = 0;
        private const int EvidenceStream = 1;
        //◆ Invariant:    A continuation belongs to one view. A rows position cannot bind to failure items or series.
        private const int RowsView = 0;
        private const int FailuresView = 1;
        private const int SeriesView = 2;
        //◆ Scope:        Artifact lookup returns one answer without a page or continuation.
        private const int NoPagedView = -1;
        //◆ Invariant:    Overview includes at most twenty failure items from the same fold. A short fold does not
        //◆               establish the whole-source total. Total and After disclose established remainder.
        private const int OverviewFailurePage = 20;

        private readonly StorageRoot readRoot;
        private readonly IRecordRead record;
        private readonly IQualifiedPayloadFiles payloads;
        private readonly ReadAdmission admission;
        private readonly IEvidenceCompleteness completeness;
        private readonly IReadinessRules readiness;
        private readonly ReviewReadLimits limits;

        public ReviewRetrieval(StorageRoot readRoot, IRecordRead record, IQualifiedPayloadFiles payloads, ReadAdmission admission,
            IEvidenceCompleteness completeness, IReadinessRules readiness, ReviewReadLimits limits)
        {
            this.readRoot = readRoot;
            this.record = record;
            this.payloads = payloads;
            this.admission = admission;
            this.completeness = completeness;
            this.readiness = readiness;
            this.limits = limits;
            if (this.readRoot == null) throw new ArgumentNullException("readRoot");
            if (this.record == null) throw new ArgumentNullException("record");
            if (this.payloads == null) throw new ArgumentNullException("payloads");
            if (this.admission == null) throw new ArgumentNullException("admission");
            if (this.completeness == null) throw new ArgumentNullException("completeness");
            if (this.readiness == null) throw new ArgumentNullException("readiness");
            if (this.limits == null) throw new ArgumentNullException("limits");
        }
        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null)
                return NoOverview(ReviewStatus.Refused, ReviewFault.Invalid,
                    "an overview read needs a binding", null, null);
            if (!this.admission.TryEnter())
                return NoOverview(ReviewStatus.Refused, ReviewFault.Capacity,
                    "no read slot is admitted: the configured concurrency is taken, admission is closed or a reader close is unobserved",
                    null, null);
            try
            {
                return Overview(request, cancellation);
            }
            finally
            {
                this.admission.Leave();
            }
        }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Filter == null
                || request.MaximumItems <= 0 || request.MaximumBytes <= 0)
                return Empty(ReviewStatus.Refused, ReviewFault.Invalid,
                    "a rows read needs a binding, a filter and positive item and byte bounds", null,
                    request == null ? null : request.Filter);
            if (!this.admission.TryEnter())
                return Empty(ReviewStatus.Refused, ReviewFault.Capacity,
                    "no read slot is admitted: the configured concurrency is taken, admission is closed or a reader close is unobserved",
                    null, request.Filter);
            try
            {
                return Read(request, cancellation);
            }
            finally
            {
                this.admission.Leave();
            }
        }
        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Source == null
                || request.MaximumItems <= 0 || request.MaximumBytes <= 0)
                return NoFailures(ReviewStatus.Refused, ReviewFault.Invalid,
                    "a failure-items read needs a binding, the source it was selected from and positive item and byte bounds",
                    request == null ? null : request.Source);
            if (!this.admission.TryEnter())
                return NoFailures(ReviewStatus.Refused, ReviewFault.Capacity,
                    "no read slot is admitted: the configured concurrency is taken, admission is closed or a reader close is unobserved",
                    request.Source);
            try
            {
                return Failures(request, cancellation);
            }
            finally
            {
                this.admission.Leave();
            }
        }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Source == null
                || request.MaximumItems <= 0 || request.MaximumBytes <= 0)
                return NoSeries(ReviewStatus.Refused, ReviewFault.Invalid,
                    "a series read needs a binding, the source it was selected from and positive item and byte bounds",
                    request == null ? null : request.Source);
            if (!this.admission.TryEnter())
                return NoSeries(ReviewStatus.Refused, ReviewFault.Capacity,
                    "no read slot is admitted: the configured concurrency is taken, admission is closed or a reader close is unobserved",
                    request.Source);
            try
            {
                return Series(request, cancellation);
            }
            finally
            {
                this.admission.Leave();
            }
        }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        {
            //◆ Precondition: The offset is a nonnegative Int64 and the byte bound is a positive Int64. Both are checked
            //◆               before admission.
            if (request == null || request.Artifact == null || request.Artifact.Binding == null
                || string.IsNullOrEmpty(request.Artifact.Identity) || request.Offset < 0L || request.MaximumBytes <= 0L)
                return NoEvidence(PayloadReadStatus.Refused, ReviewFault.Invalid,
                    "an evidence read needs an artifact of this execution, a nonnegative offset and a positive byte bound");
            if (!this.admission.TryEnter())
                return NoEvidence(PayloadReadStatus.Refused, ReviewFault.Capacity,
                    "no read slot is admitted: the configured concurrency is taken, admission is closed or a reader close is unobserved");
            try
            {
                return Evidence(request, cancellation);
            }
            finally
            {
                this.admission.Leave();
            }
        }
        //◆ Duty:
        //◆   Actor:      ReviewRetrieval.
        //◆   Do:         Close admission, retry retained readers outside the admission gate, then ask the payload owner
        //◆               to retire.
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   Admission is closed and the actual custody joined.
        //◇ CiteReliedOnFact:
        //◇   Source:     A32 and the owned cleanup admission rule in CONVENTIONS.md.
        //◇   Fact:       An admitted storage operation may finish after the cut. Cleanup still owns actual close.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            this.admission.CloseAdmission();
            RecordFault owedFault = RecordFault.None;
            for (int i = this.admission.OwedCommandReaderCount() - 1; i >= 0; i--)
            {
                ICommandFactReader owed = this.admission.OwedCommandReaderAt(i);
                if (owed == null) continue;
                ReaderCloseAnswer retry = owed.Close(cut, cancellation);
                if (retry != null && retry.Status == ReaderCloseStatus.Retired) { this.admission.ReleaseOwedReader(owed); continue; }
                if (owedFault == RecordFault.None && retry != null) owedFault = retry.Fault;
            }
            for (int i = this.admission.OwedEvidenceReaderCount() - 1; i >= 0; i--)
            {
                IEvidenceFactReader owed = this.admission.OwedEvidenceReaderAt(i);
                if (owed == null) continue;
                ReaderCloseAnswer retry = owed.Close(cut, cancellation);
                if (retry != null && retry.Status == ReaderCloseStatus.Retired) { this.admission.ReleaseOwedReader(owed); continue; }
                if (owedFault == RecordFault.None && retry != null) owedFault = retry.Fault;
            }
            ReaderCloseAnswer payload = this.payloads.Retire(cut, cancellation);
            bool drained = this.admission.IsDrained();
            if (payload == null) return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Unestablished);
            if (payload.Status == ReaderCloseStatus.Retired && drained) return payload;
            if (payload.Status != ReaderCloseStatus.Retired && payload.Status != ReaderCloseStatus.Owed) return payload;
            return new ReaderCloseAnswer(ReaderCloseStatus.Owed, owedFault == RecordFault.None ? payload.Fault : owedFault);
        }

        private ReviewSlice Read(ReadReviewRequest request, CancellationToken cancellation)
        {
            if (!PositiveLimits())
                return Empty(ReviewStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive", null, request.Filter);
            SourceRead sources = this.record.ReadSources(this.readRoot, request.Binding, request.Cut, cancellation);
            if (sources == null)
                return Empty(ReviewStatus.Unavailable, ReviewFault.Unknown,
                    "the record returned no source answer", null, request.Filter);
            ReviewSource source = Selected(sources);
            //◆ Invariant:    Source damage can coexist with a usable Commands prefix. Keep those Commands rows and
            //◆               disclose the Evidence fault.
            if (!CommandsUsable(sources, source))
                return Empty(SourceStatus(sources.Status), SourceFault(sources.Status, sources.Fault),
                    "the bound source is not readable: " + sources.Status, source, request.Filter);

            int resumeStream = CommandsStream;
            long resumeSequence = 0;
            long resumeOrdinal = 0;
            if (!string.IsNullOrEmpty(request.After))
            {
                int start = ReviewSelection.CursorStart(request.After, RowsView, source, request.Filter);
                long stream = ReviewSelection.CursorField(request.After, start, 0);
                long sequence = ReviewSelection.CursorField(request.After, start, 1);
                long ordinal = ReviewSelection.CursorField(request.After, start, 2);
                if (start < 0 || stream < CommandsStream || stream > EvidenceStream || sequence < 0 || ordinal < 0)
                    return Empty(ReviewStatus.Unavailable, ReviewFault.Changed,
                        "the continuation does not name this exact bound source, filter and keyset position",
                        source, request.Filter);
                resumeStream = (int)stream;
                resumeSequence = sequence;
                resumeOrdinal = ordinal;
            }

            long rows = request.MaximumItems < this.limits.MaximumPageItems ? request.MaximumItems : this.limits.MaximumPageItems;
            long bytes = request.MaximumBytes < this.limits.MaximumPageBytes ? request.MaximumBytes : this.limits.MaximumPageBytes;
            Page page = new Page(this.limits.MaximumFoldEntries, rows, bytes, this.limits.SourcePageFacts, this.limits.SourcePageBytes);

            if (resumeStream == CommandsStream) FoldCommands(source, request, page, resumeSequence, resumeOrdinal, cancellation);
            if (sources.Status != RecordReadStatus.Read) page.Stop(sources.Status, sources.Fault);
            else if (Continues(page) && source.Evidence != null)
            {
                //◆ Invariant:    If Commands ends as the page fills, the continuation starts at Evidence without
                //◆               opening it.
                if (page.Full) page.Truncate(EvidenceStream, 0, 0);
                else FoldEvidence(source, request, page,
                    resumeStream == EvidenceStream ? resumeSequence : 0,
                    resumeStream == EvidenceStream ? resumeOrdinal : 0, cancellation);
            }
            return Build(source, request.Filter, page);
        }

        private void FoldCommands(ReviewSource source, ReadReviewRequest request, Page page, long resume, long resumeOrdinal, CancellationToken cancellation)
        {
            ICommandFactReader reader;
            RecordReadStatus opened = this.record.OpenCommands(this.readRoot, source.Commands, out reader, request.Cut, cancellation);
            try
            {
                if (opened != RecordReadStatus.Read) { page.Stop(opened, RecordFault.Unestablished); return; }
                if (reader == null) { page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                //◆ BoundInference:
                //◆   From:       Pending position.
                //◆   Warrants:   This names the first item not yet examined. Reader progress is a separate forward
                //◆               position.
                long pending = resume;
                long pendingOrdinal = resumeOrdinal;
                long progress = -1;
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Read frozen soft-failure settings before the output skip.
                //◇   Because:    The Commands replay reaches the original Activation row even on a continuation.
                int frozenMaximum = 0;
                bool frozenKnown = false;
                while (true)
                {
                    if (cancellation.IsCancellationRequested)
                    {
                        page.Stop(RecordReadStatus.Cancelled, RecordFault.None);
                        if (page.HasRows) page.Truncate(CommandsStream, pending, pendingOrdinal);
                        return;
                    }
                    int facts;
                    long bytes;
                    if (!page.OfferBudget(out facts, out bytes)) { page.Truncate(CommandsStream, pending, pendingOrdinal); return; }
                    CommandPage next = reader.ReadNext(facts, bytes, request.Cut, cancellation);
                    if (next == null) { page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    if (next.Status == RecordReadStatus.End) { page.NoteCommandsFolded(); return; }
                    if (next.Status != RecordReadStatus.Read)
                    {
                        //◆ BoundInference:
                        //◆   From:       A source page cannot fit its next fact.
                        //◆   Warrants:   A reduced remaining allowance can stop the current page after usable progress.
                        //◆               A full source ask refusing that fact is the configured source page's own
                        //◆               no-fit.
                        if (next.Fault == RecordFault.Capacity && bytes < this.limits.SourcePageBytes)
                        {
                            if (page.HasRows) { page.Truncate(CommandsStream, pending, pendingOrdinal); return; }
                            page.NoteCallerByteBound();
                        }
                        page.Stop(next.Status, next.Fault);
                        //◆ Invariant:    Expiry or withdrawal over an established prefix preserves already folded rows
                        //◆               and the position for a fresh cut.
                        if (page.HasRows && (next.Status == RecordReadStatus.Expired || next.Status == RecordReadStatus.Cancelled))
                            page.Truncate(CommandsStream, pending, pendingOrdinal);
                        return;
                    }
                    if (next.Facts.IsDefaultOrEmpty)
                    {
                        //◆ BoundInference:
                        //◆   From:       An empty Read page.
                        //◆   Warrants:   The stream end is unestablished. Only End establishes it.
                        page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished);
                        if (page.HasRows) page.Truncate(CommandsStream, pending, pendingOrdinal);
                        return;
                    }
                    page.NoteCommandsFolded();
                    bool delivered = false;
                    for (int i = 0; i < next.Facts.Length; i++)
                    {
                        RecordedCommand fact = next.Facts[i];
                        if (fact == null) continue;
                        if (fact.Kind == CommandFactKind.Activation && fact.Activation != null && fact.Activation.Settings != null)
                        {
                            frozenMaximum = fact.Activation.Settings.SoftFailureMaximum;
                            frozenKnown = true;
                        }
                        if (fact.Sequence < resume) continue;
                        if (!delivered) { delivered = true; page.ChargeBudget(bytes); }
                        if (!Within(request.Filter, fact.Sequence)) continue;
                        if (!Project(fact, request.Filter, page, fact.Sequence == resume ? resumeOrdinal : 0, frozenMaximum, frozenKnown)) return;
                    }
                    //◆ Precondition: A reader must advance before another page can be folded.
                    if (next.NextSequence <= progress) { page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    progress = next.NextSequence;
                    if (progress > pending) { pending = progress; pendingOrdinal = 0; }
                }
            }
            finally
            {
                if (reader != null)
                {
                    ReaderCloseAnswer closed = reader.Close(request.Cut, cancellation);
                    if (closed == null || closed.Status != ReaderCloseStatus.Retired)
                    {
                        page.NoteCustodyOwed();
                        //◆ Duty:
                        //◆   Actor:      ReviewRetrieval.
                        //◆   Do:         Retain the exact reader when its close remains owed.
                        this.admission.RetainOwedReader(reader);
                    }
                }
            }
        }

        private void FoldEvidence(ReviewSource source, ReadReviewRequest request, Page page, long resume, long resumeOrdinal, CancellationToken cancellation)
        {
            IEvidenceFactReader reader;
            RecordReadStatus opened = this.record.OpenEvidence(this.readRoot, source.Evidence, out reader, out _, out _, request.Cut, cancellation);
            try
            {
                if (opened != RecordReadStatus.Read) { page.Stop(opened, RecordFault.Unestablished); return; }
                if (reader == null) { page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                long pending = resume;
                long pendingOrdinal = resumeOrdinal;
                long progress = -1;
                while (true)
                {
                    if (cancellation.IsCancellationRequested)
                    {
                        page.Stop(RecordReadStatus.Cancelled, RecordFault.None);
                        if (page.HasRows) page.Truncate(EvidenceStream, pending, pendingOrdinal);
                        return;
                    }
                    int facts;
                    long bytes;
                    if (!page.OfferBudget(out facts, out bytes)) { page.Truncate(EvidenceStream, pending, pendingOrdinal); return; }
                    EvidencePage next = reader.ReadNext(facts, bytes, request.Cut, cancellation);
                    if (next == null) { page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    if (next.Status == RecordReadStatus.End) { page.NoteEvidenceFolded(); return; }
                    if (next.Status != RecordReadStatus.Read)
                    {
                        if (next.Fault == RecordFault.Capacity && bytes < this.limits.SourcePageBytes)
                        {
                            if (page.HasRows) { page.Truncate(EvidenceStream, pending, pendingOrdinal); return; }
                            page.NoteCallerByteBound();
                        }
                        page.Stop(next.Status, next.Fault);
                        if (page.HasRows && (next.Status == RecordReadStatus.Expired || next.Status == RecordReadStatus.Cancelled))
                            page.Truncate(EvidenceStream, pending, pendingOrdinal);
                        return;
                    }
                    if (next.Facts.IsDefaultOrEmpty)
                    {
                        page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished);
                        if (page.HasRows) page.Truncate(EvidenceStream, pending, pendingOrdinal);
                        return;
                    }
                    page.NoteEvidenceFolded();
                    bool delivered = false;
                    for (int i = 0; i < next.Facts.Length; i++)
                    {
                        RecordedEvidence fact = next.Facts[i];
                        if (fact == null || fact.Sequence < resume) continue;
                        if (!delivered) { delivered = true; page.ChargeBudget(bytes); }
                        if (!Within(request.Filter, fact.Sequence)) continue;
                        if (!ProjectEvidence(fact, request.Filter, page, fact.Sequence == resume ? resumeOrdinal : 0)) return;
                    }
                    if (next.NextSequence <= progress) { page.Stop(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    progress = next.NextSequence;
                    if (progress > pending) { pending = progress; pendingOrdinal = 0; }
                }
            }
            finally
            {
                if (reader != null)
                {
                    ReaderCloseAnswer closed = reader.Close(request.Cut, cancellation);
                    if (closed == null || closed.Status != ReaderCloseStatus.Retired)
                    {
                        page.NoteCustodyOwed();
                        this.admission.RetainOwedReader(reader);
                    }
                }
            }
        }

        //◆ Invariant:    A final selection uses the accepted Finalized Commands and Evidence pair. Its current Commands
        //◆               prefix is a separate operational bound. A nonfinal selection uses the observed pair and has no
        //◆               separate operational bound.
        private static ReviewSource Selected(SourceRead sources)
        {
            FinalizedFact finalized = sources.Finalized;
            if (finalized != null && sources.FinalizedCommands != null)
                return new ReviewSource(sources.FinalizedCommands, finalized.Evidence, true, sources.Commands);
            return new ReviewSource(sources.Commands, sources.Evidence, false);
        }

        //◆ BoundInference:
        //◆   From:       A nonpositive bound in this filter.
        //◆   Warrants:   It leaves that dimension unconstrained.
        private static bool Within(ReviewFilter filter, long sequence)
        {
            if (filter.FromSequence > 0 && sequence < filter.FromSequence) return false;
            return !(filter.ToSequence > 0 && sequence > filter.ToSequence);
        }

        //◆ Invariant:    Open no second reader while a prior close is owed or the page already stopped.
        private static bool Continues(Page page)
        {
            return !page.Overflowed && !page.Truncated && !page.CustodyOwed && page.Stopped == RecordReadStatus.Read;
        }

        private static bool IsTimelineKind(CommandFactKind kind)
        {
            return kind == CommandFactKind.Admission || kind == CommandFactKind.Issuance || kind == CommandFactKind.Result
                || kind == CommandFactKind.Uncertainty || kind == CommandFactKind.Lifecycle;
        }

        //◆ Invariant:    Timeline keeps the command aggregate and original lifecycle and diagnostics rows. A qualifying
        //◆               command's derived trigger is a separate item, so a one-item page can split the pair.
        private static bool Project(RecordedCommand fact, ReviewFilter filter, Page page, long from, int frozenMaximum, bool frozenKnown)
        {
            //◆ Invariant:    GapsOnly selects only the Gaps group in both streams.
            if (filter.GapsOnly) return true;
            long ordinal = 0;
            if (IsTimelineKind(fact.Kind))
            {
                if (from <= ordinal)
                {
                    if (!page.Admits(CommandsStream, fact.Sequence, ordinal)) return false;
                    KeepTimeline(fact, filter, page);
                }
                ordinal = ordinal + 1;
            }
            bool unclassified = false;
            TriggerClass? derived = fact.Kind == CommandFactKind.Lifecycle
                ? LifecycleTriggerClass(fact.Lifecycle)
                : ResultTriggerClass(fact, frozenMaximum, frozenKnown, out unclassified);
            if (unclassified) page.NoteUnclassifiedTrigger();
            if (derived.HasValue && from <= ordinal)
            {
                if (!page.Admits(CommandsStream, fact.Sequence, ordinal)) return false;
                KeepTrigger(CommandTrigger(fact, derived.Value), filter, page);
            }
            return true;
        }

        //◆ Invariant:    Only an actual Failed or WaitExpired result can qualify. Blocking qualifies directly.
        //◆               ContinuationPermitted uses the frozen maximum. Neutral and unknown classifications are not
        //◆               inferred. A missing maximum leaves the trigger class unestablished and disclosed.
        private static TriggerClass? ResultTriggerClass(RecordedCommand fact, int frozenMaximum, bool frozenKnown,
            out bool unclassified)
        {
            unclassified = false;
            if (fact.Kind != CommandFactKind.Result) return null;
            CommandFact command = fact.Command;
            if (command == null || command.Result == null || command.Admission == null) return null;
            if (command.Result.Kind != ObjectiveResultKind.Failed && command.Result.Kind != ObjectiveResultKind.WaitExpired) return null;
            if (command.Admission.Classification == EffectiveClassification.Blocking) return TriggerClass.BlockingFailure;
            if (command.Admission.Classification != EffectiveClassification.ContinuationPermitted) return null;
            if (!frozenKnown) { unclassified = true; return null; }
            return command.SoftFailureCount > frozenMaximum ? TriggerClass.ContinuationThreshold : TriggerClass.ContinuedFailure;
        }

        //◆ Invariant:    A recorded deadline gives execution timeout. Original boundary loss requires a confirmed
        //◆               disconnect or exit at a qualifying boundary without own closure. Cleanup, normal end,
        //◆               intervention, ended live ownership, uncertain observations and worker or encoder exit remain
        //◆               timeline context without an inferred loss.
        private static TriggerClass? LifecycleTriggerClass(LifecycleFact lifecycle)
        {
            if (lifecycle == null) return null;
            if (lifecycle.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            if (lifecycle.Kind != LifecycleFactKind.BoundaryObservation) return null;
            if (lifecycle.ClosureScope != OwnClosureScope.None || lifecycle.OwnClosureBegan != null) return null;
            if (lifecycle.Boundary != BoundaryKind.Runner && lifecycle.Boundary != BoundaryKind.RuntimeHost
                && lifecycle.Boundary != BoundaryKind.PageLifecycle && lifecycle.Boundary != BoundaryKind.Chrome) return null;
            if (lifecycle.Observation != BoundaryObservationKind.Disconnected
                && lifecycle.Observation != BoundaryObservationKind.StopObserved
                && lifecycle.Observation != BoundaryObservationKind.ProcessExitObserved
                && lifecycle.Observation != BoundaryObservationKind.ProcessNotPresent) return null;
            return TriggerClass.InterruptionOrBoundaryLoss;
        }

        //◆ BoundInference:
        //◆   From:       A qualifying recorded Gap.
        //◆   Warrants:   It supplies an actual recorded loss. Its origin is established independently of Kind. Derived
        //◆               shortage, unmet coverage, Unknown and Withdrawn alone establish no degradation.
        private static TriggerClass? GapTriggerClass(GapFact gap)
        {
            if (gap.Kind != GapKind.Missing && gap.Kind != GapKind.Unavailable && gap.Kind != GapKind.Truncated) return null;
            return TriggerClass.EvidenceDegradation;
        }

        //◆ Invariant:    Only irrecoverable processing contributes an evidence-processing loss. Pending and Processing
        //◆               are deferrals. Completed and a worker exit alone contribute none.
        private static TriggerClass? JobTriggerClass(JobProgress progress)
        {
            if (progress.Standing != JobStanding.Irrecoverable) return null;
            return TriggerClass.EvidenceDegradation;
        }

        //◆ Invariant:    A trigger preserves the source coordinate, recorded command reference or lifecycle identity,
        //◆               and actual observation time. Missing links and time stay unestablished.
        private static TriggerFact CommandTrigger(RecordedCommand fact, TriggerClass derived)
        {
            string identity = ReviewSelection.SourceAddress(CommandsStream, fact.Sequence);
            if (fact.Kind == CommandFactKind.Lifecycle)
                return new TriggerFact(identity, derived, fact.Lifecycle.Command, fact.Lifecycle.Identity,
                    fact.Lifecycle.Observed, default(ImmutableArray<string>), default(ImmutableArray<string>),
                    default(ImmutableArray<string>));
            CommandObservations observations = fact.Command.Observations;
            return new TriggerFact(identity, derived, fact.Command.Admission.Reference, null,
                observations == null ? null : observations.Observed,
                default(ImmutableArray<string>), default(ImmutableArray<string>), default(ImmutableArray<string>));
        }

        private static bool ProjectEvidence(RecordedEvidence fact, ReviewFilter filter, Page page, long from)
        {
            if (fact.Kind == EvidenceFactKind.Window) return ProjectWindow(fact.Window, fact.Sequence, filter, page, from);
            if (fact.Kind == EvidenceFactKind.Gap) return ProjectGap(fact.Gap, fact.Sequence, filter, page, from);
            if (fact.Kind == EvidenceFactKind.JobProgress) return ProjectJobProgress(fact.JobProgress, fact.Sequence, filter, page, from);
            if (filter.GapsOnly || from > 0) return true;
            if (fact.Kind == EvidenceFactKind.Still) return ProjectStill(fact.Still, fact.Sequence, filter, page);
            if (fact.Kind == EvidenceFactKind.QualifiedArtifact) return ProjectArtifact(fact.Artifact, fact.Sequence, filter, page);
            if (fact.Kind == EvidenceFactKind.Job)
                return fact.Job == null || page.AddJob(EvidenceStream, fact.Sequence, fact.Job.JobId, fact.Job, null);
            if (fact.Kind == EvidenceFactKind.SessionDiagnostics)
                return ProjectSessionDiagnostics(fact.SessionDiagnostics, fact.Sequence, filter, page);
            return true;
        }

        //◆ Invariant:    Session diagnostics occupies one Evidence timeline item at its own sequence and ordinal zero.
        private static bool ProjectSessionDiagnostics(UnassignedDiagnostics diagnostics, long sequence,
            ReviewFilter filter, Page page)
        {
            if (diagnostics == null) return true;
            if (!page.Admits(EvidenceStream, sequence, 0)) return false;
            KeepEvidenceTimeline(diagnostics, sequence, filter, page);
            return true;
        }

        //◆ Invariant:    A gap and its derived trigger occupy separate ordinals. Keep only their recorded identity and
        //◆               window link.
        private static bool ProjectGap(GapFact gap, long sequence, ReviewFilter filter, Page page, long from)
        {
            if (gap == null) return true;
            long ordinal = 0;
            if (from <= ordinal)
            {
                if (!page.Admits(EvidenceStream, sequence, ordinal)) return false;
                KeepGap(gap, filter, page);
            }
            ordinal = ordinal + 1;
            if (filter.GapsOnly) return true;
            TriggerClass? derived = GapTriggerClass(gap);
            if (derived.HasValue && from <= ordinal)
            {
                if (!page.Admits(EvidenceStream, sequence, ordinal)) return false;
                KeepTrigger(new TriggerFact(ReviewSelection.SourceAddress(EvidenceStream, sequence), derived.Value,
                    gap.Command, null, gap.Observed,
                    gap.WindowId == null ? default(ImmutableArray<string>) : ImmutableArray.Create(gap.WindowId),
                    default(ImmutableArray<string>), ImmutableArray.Create(gap.Identity)), filter, page);
            }
            return true;
        }

        private static bool ProjectJobProgress(JobProgress progress, long sequence, ReviewFilter filter, Page page, long from)
        {
            if (progress == null || filter.GapsOnly) return true;
            long ordinal = 0;
            if (from <= ordinal && !page.AddJob(EvidenceStream, sequence, progress.JobId, null, progress)) return false;
            ordinal = ordinal + 1;
            TriggerClass? derived = JobTriggerClass(progress);
            if (derived.HasValue && from <= ordinal)
            {
                if (!page.Admits(EvidenceStream, sequence, ordinal)) return false;
                KeepTrigger(new TriggerFact(ReviewSelection.SourceAddress(EvidenceStream, sequence), derived.Value,
                    null, null, progress.Observed, default(ImmutableArray<string>),
                    string.IsNullOrEmpty(progress.JobId) ? default(ImmutableArray<string>) : ImmutableArray.Create(progress.JobId),
                    default(ImmutableArray<string>)), filter, page);
            }
            return true;
        }

        //◆ BoundInference:
        //◆   From:       A window's raw frame metadata.
        //◆   Warrants:   Each frame is one index item, so a page can resume within a window. Materialize only
        //◆               admitted frames and link them by WindowId. Raw metadata grants no byte authority or
        //◆               trigger identity. WindowFact.Missing supplies no trigger.
        private static bool ProjectWindow(WindowFact window, long sequence, ReviewFilter filter, Page page, long from)
        {
            if (window == null || window.Frames.IsDefault || filter.GapsOnly) return true;
            ImmutableArray<string> windowIds = window.WindowId == null
                ? default(ImmutableArray<string>) : ImmutableArray.Create(window.WindowId);
            for (long ordinal = from; ordinal < window.Frames.Length; ordinal++)
            {
                FrameReference frame = window.Frames[(int)ordinal];
                if (frame == null) continue;
                if (!page.Admits(EvidenceStream, sequence, ordinal)) return false;
                Keep(new IndexEntry(ArtifactRole.VideoInput, frame.Identity, null, frame, ArtifactAvailability.Unqualified,
                    Attribution(window.Command), windowIds, default(ImmutableArray<string>),
                    default(ImmutableArray<string>)), filter, page);
            }
            return true;
        }

        //◆ BoundInference:
        //◆   From:       An admitted still's recorded frame.
        //◆   Warrants:   It carries raw metadata. Accepted bytes arrive as a separate qualified artifact. Unread
        //◆               window, job and trigger links stay unknown.
        private static bool ProjectStill(StillFact still, long sequence, ReviewFilter filter, Page page)
        {
            if (still == null) return true;
            if (!page.Admits(EvidenceStream, sequence, 0)) return false;
            Keep(new IndexEntry(ArtifactRole.AdmittedStill, still.StillId, null, still.Frame, ArtifactAvailability.Unqualified,
                Attribution(still.Command), default(ImmutableArray<string>), default(ImmutableArray<string>),
                default(ImmutableArray<string>)), filter, page);
            return true;
        }

        //◆ BoundInference:
        //◆   From:       The recorded artifact's JobId.
        //◆   Warrants:   Present names a video output. Absent identifies a still. Rows leaves physical availability
        //◆               unknown because it does not open the payload.
        private static bool ProjectArtifact(QualifiedArtifact artifact, long sequence, ReviewFilter filter, Page page)
        {
            if (artifact == null) return true;
            if (!page.Admits(EvidenceStream, sequence, 0)) return false;
            bool video = !string.IsNullOrEmpty(artifact.JobId);
            Keep(new IndexEntry(video ? ArtifactRole.VideoOutput : ArtifactRole.AdmittedStill, artifact.ArtifactId,
                artifact, null, ArtifactAvailability.Unknown, Attribution(artifact.Command),
                default(ImmutableArray<string>), video ? ImmutableArray.Create(artifact.JobId) : ImmutableArray.Create<string>(),
                default(ImmutableArray<string>)), filter, page);
            return true;
        }

        private static void Keep(IndexEntry entry, ReviewFilter filter, Page page)
        {
            if (ReviewSelection.Matches(filter, entry)) page.AddIndex(entry);
            else if (ReviewSelection.Unknown(filter, entry)) page.NoteUnknown();
        }

        private static void KeepTrigger(TriggerFact trigger, ReviewFilter filter, Page page)
        {
            if (ReviewSelection.MatchesTrigger(filter, trigger)) page.AddTrigger(trigger);
            else if (ReviewSelection.UnknownTrigger(filter, trigger)) page.NoteUnknown();
        }

        //◆ Invariant:    Gap filtering applies only to its own recorded window. A missing window is counted as an
        //◆               applicable unknown. A different known window is excluded without a count.
        private static void KeepGap(GapFact gap, ReviewFilter filter, Page page)
        {
            if (filter.WindowIds.IsDefaultOrEmpty) { page.AddGap(gap); return; }
            if (gap.WindowId == null) { page.NoteUnknown(); return; }
            if (ReviewSelection.Selects(filter.WindowIds, gap.WindowId)) page.AddGap(gap);
        }

        //◆ Invariant:    The session filter uses only this timeline row's own session.
        private static void KeepTimeline(RecordedCommand fact, ReviewFilter filter, Page page)
        {
            TimelineEntry entry = new TimelineEntry(fact.Sequence, RecordStream.Commands, fact.Command,
                fact.Lifecycle, fact.Terminal, null);
            if (filter.SessionIds.IsDefaultOrEmpty) { page.AddTimeline(entry); return; }
            ObservedSession session = OwnSession(fact);
            if (session == null || string.IsNullOrEmpty(session.SessionId)) { page.NoteUnknown(); return; }
            if (ReviewSelection.Selects(filter.SessionIds, session.SessionId)) page.AddTimeline(entry);
        }

        private static void KeepEvidenceTimeline(UnassignedDiagnostics diagnostics, long sequence,
            ReviewFilter filter, Page page)
        {
            TimelineEntry entry = new TimelineEntry(sequence, RecordStream.Evidence, null, null, null, diagnostics);
            if (filter.SessionIds.IsDefaultOrEmpty) { page.AddTimeline(entry); return; }
            ObservedSession session = diagnostics.Session;
            if (session == null || string.IsNullOrEmpty(session.SessionId)) { page.NoteUnknown(); return; }
            if (ReviewSelection.Selects(filter.SessionIds, session.SessionId)) page.AddTimeline(entry);
        }

        //◆ Invariant:    Use the lifecycle row's own session or the command row's result observations. Evidence session
        //◆               diagnostics supplies its session directly.
        private static ObservedSession OwnSession(RecordedCommand fact)
        {
            if (fact.Kind == CommandFactKind.Lifecycle)
                return fact.Lifecycle == null ? null : fact.Lifecycle.Session;
            return fact.Command == null || fact.Command.Observations == null ? null : fact.Command.Observations.Session;
        }

        //◆ BoundInference:
        //◆   From:       Command attribution array.
        //◆   Warrants:   Empty means established absence. A null reference leaves the array uninitialised.
        private static ImmutableArray<CommandReference> Attribution(CommandReference command)
        {
            return command == null ? default(ImmutableArray<CommandReference>) : ImmutableArray.Create(command);
        }

        //◆ Invariant:    Leave an unestablished group uninitialised and name it in the reason. A known absent source is
        //◆               distinct from an unread one.
        private const string UnreadCommands = "the Commands source was not read here, so the timeline group is unestablished";
        //◆ Invariant:    An unread Evidence group cannot withhold timeline rows already established from Commands.
        private const string UnreadEvidence = "the Evidence source exists but was not read here, so the index, job and gap groups are unestablished";
        private const string UnclassifiedTrigger = "a continuation-permitted failure was reached with no frozen soft-failure maximum recorded, so its trigger class stays unknown: no allowance is assumed";
        private const string NoRows = "the retained metadata fold passed the configured maximum: no partial rows are returned, and the continuation names the exact item that could not be charged";
        private const string SourceNoFit = "a bound source page could not fit one fact in the configured source page: no partial rows are returned, and no continuation is handed back because the same configured page would refuse the same fact";
        private const string CallerNoFit = "this read's own byte bound is below one recorded fact of the bound source: no partial rows are returned, and no continuation is handed back because a larger bound, not a later position, is what this read needs";

        private static ReviewSlice Build(ReviewSource source, ReviewFilter filter, Page page)
        {
            //◆ BoundInference:
            //◆   From:       A configured source page could not fit the next fact.
            //◆   Warrants:   The read establishes no usable partial rows or safe continuation.
            bool sourceCapacity = !page.Overflowed && page.StopFault == RecordFault.Capacity;
            bool nothingEstablished = page.Overflowed || sourceCapacity;
            bool evidenceKnown = !nothingEstablished && (source.Evidence == null || page.EvidenceFolded);
            bool triggersKnown = !nothingEstablished && (page.CommandsFolded || page.EvidenceFolded);
            //◆ Invariant:    Timeline and Triggers can use facts established by either stream. Preserve those rows when
            //◆               the other stream is unestablished and disclose the pair's standing separately.
            bool timelineKnown = triggersKnown;
            string reason = null;
            if (!nothingEstablished)
            {
                if (page.TriggerUnclassified) reason = UnclassifiedTrigger;
                if (!evidenceKnown) reason = reason == null ? UnreadEvidence : UnreadEvidence + "; " + reason;
                if (!timelineKnown) reason = reason == null ? UnreadCommands : UnreadCommands + "; " + reason;
            }
            ReviewStatus status;
            ReviewFault fault;
            if (page.Overflowed)
            { status = ReviewStatus.Unavailable; fault = ReviewFault.Capacity; reason = NoRows; }
            else if (sourceCapacity)
            { status = ReviewStatus.Unavailable; fault = ReviewFault.Capacity; reason = page.CallerByteBound ? CallerNoFit : SourceNoFit; }
            else if (page.Stopped == RecordReadStatus.Expired)
            { status = ReviewStatus.Expired; fault = Mapped(page.StopFault); reason = Prefixed("the operation cut ended before the fold completed", reason); }
            else if (page.Stopped == RecordReadStatus.Cancelled)
            { status = ReviewStatus.Cancelled; fault = Mapped(page.StopFault); reason = Prefixed("the caller withdrew before the fold completed", reason); }
            else if (page.CustodyOwed)
            { status = ReviewStatus.Partial; fault = ReviewFault.IoFailure; reason = Prefixed("a source reader close was not observed; its native custody is retained until retirement", reason); }
            else if (page.Stopped != RecordReadStatus.Read)
            { status = ReviewStatus.Partial; fault = SourceFault(page.Stopped, page.StopFault); reason = Prefixed("the fold stopped on the bound source: " + page.Stopped, reason); }
            else if (reason != null)
            { status = ReviewStatus.Partial; fault = ReviewFault.None; }
            else
            { status = ReviewStatus.Found; fault = ReviewFault.None; }
            //◆ BoundInference:
            //◆   From:       Fold-entry overflow.
            //◆   Warrants:   A continuation can preserve the next item. Configured source no-fit cannot offer an
            //◆               advancing position.
            string after = page.Truncated && !sourceCapacity
                ? ReviewSelection.EncodeAfter(RowsView, source, filter, page.CursorStream, page.CursorSequence, page.CursorOrdinal)
                : null;
            return new ReviewSlice(status, fault, reason, source, filter,
                timelineKnown ? page.Timeline() : default(ImmutableArray<TimelineEntry>),
                evidenceKnown ? page.Index() : default(ImmutableArray<IndexEntry>),
                evidenceKnown ? page.Jobs() : default(ImmutableArray<JobEntry>),
                triggersKnown ? page.Triggers() : default(ImmutableArray<TriggerFact>),
                evidenceKnown ? page.Gaps() : default(ImmutableArray<GapFact>),
                page.Overflowed ? 0 : page.UnknownExcluded, after);
        }

        private static string Prefixed(string head, string tail)
        {
            return tail == null ? head : head + "; " + tail;
        }

        //◆ BoundInference:
        //◆   From:       No source folded.
        //◆   Warrants:   The answer establishes no groups or continuation.
        private static ReviewSlice Empty(ReviewStatus status, ReviewFault fault, string reason, ReviewSource source, ReviewFilter filter)
        {
            return new ReviewSlice(status, fault, reason, source, filter,
                default(ImmutableArray<TimelineEntry>), default(ImmutableArray<IndexEntry>), default(ImmutableArray<JobEntry>),
                default(ImmutableArray<TriggerFact>), default(ImmutableArray<GapFact>), 0, null);
        }

        private static ReviewStatus SourceStatus(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Absent || status == RecordReadStatus.NoActivation) return ReviewStatus.Absent;
            if (status == RecordReadStatus.Incomplete) return ReviewStatus.Partial;
            if (status == RecordReadStatus.Expired) return ReviewStatus.Expired;
            if (status == RecordReadStatus.Cancelled) return ReviewStatus.Cancelled;
            if (status == RecordReadStatus.Refused) return ReviewStatus.Refused;
            return ReviewStatus.Unavailable;
        }
        private static ReviewFault SourceFault(RecordReadStatus status, RecordFault fault)
        {
            if (status == RecordReadStatus.Changed) return ReviewFault.Changed;
            if (status == RecordReadStatus.Incomplete) return ReviewFault.Incomplete;
            if (status == RecordReadStatus.Absent || status == RecordReadStatus.NoActivation) return ReviewFault.Missing;
            return Mapped(fault);
        }
        private static ReviewFault Mapped(RecordFault fault)
        {
            switch (fault)
            {
                case RecordFault.None: return ReviewFault.None;
                case RecordFault.Invalid: return ReviewFault.Invalid;
                case RecordFault.ForeignBinding: return ReviewFault.Invalid;
                case RecordFault.IncompleteTail: return ReviewFault.Incomplete;
                case RecordFault.Corrupt: return ReviewFault.Corrupt;
                case RecordFault.Missing: return ReviewFault.Missing;
                case RecordFault.Capacity: return ReviewFault.Capacity;
                case RecordFault.IoFailure: return ReviewFault.IoFailure;
                default: return ReviewFault.Unknown;
            }
        }

        private bool PositiveLimits()
        {
            return this.limits.MaximumFoldEntries > 0 && this.limits.MaximumPageItems > 0
                && this.limits.MaximumPageBytes > 0 && this.limits.SourcePageFacts > 0
                && this.limits.SourcePageBytes > 0;
        }

        private static bool CommandsUsable(SourceRead sources, ReviewSource source)
        {
            return source.Commands != null
                && (sources.Status == RecordReadStatus.Read || sources.Status == RecordReadStatus.Incomplete
                    || sources.Status == RecordReadStatus.Unavailable);
        }

        //◆ BoundInference:
        //◆   From:       SourcesComplete.
        //◆   Warrants:   True is an undamaged complete source read. False discloses observed damage. Other standings
        //◆               remain unknown.
        private static bool? SourcesComplete(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Read) return true;
            if (status == RecordReadStatus.Incomplete || status == RecordReadStatus.Unavailable
                || status == RecordReadStatus.Changed) return false;
            return null;
        }

        //◆ Scope:        Sweep the fixed pair once for an overview, keeping bounded per-entity facts and constant-space
        //◆               category tallies.
        private ReviewAnswer Overview(OpenReviewRequest request, CancellationToken cancellation)
        {
            if (!PositiveLimits())
                return NoOverview(ReviewStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive", null, null);
            SourceRead sources = this.record.ReadSources(this.readRoot, request.Binding, request.Cut, cancellation);
            if (sources == null)
                return NoOverview(ReviewStatus.Unavailable, ReviewFault.Unknown,
                    "the record returned no source answer", null, null);
            ReviewSource source = Selected(sources);
            if (!CommandsUsable(sources, source))
                return NoOverview(SourceStatus(sources.Status), SourceFault(sources.Status, sources.Fault),
                    "the bound source is not readable: " + sources.Status, source,
                    Standing(sources, source, null, null));

            int page = OverviewFailurePage < this.limits.MaximumPageItems
                ? OverviewFailurePage : this.limits.MaximumPageItems;
            OverviewFold fold = new OverviewFold(this.limits.MaximumFoldEntries, true, page, FailuresView, null,
                CommandsStream, 0);
            Sweep sweep = new Sweep(this.limits.MaximumPageBytes, this.limits.SourcePageFacts,
                this.limits.SourcePageBytes, CommandsStream, 0);
            SweepSource(source, sources, request.Cut, fold, sweep, cancellation);

            //◆ BoundInference:
            //◆   From:       Fold-entry capacity exhausted.
            //◆   Warrants:   The overview establishes no partial total or coverage assessment.
            if (fold.Overflowed)
                return NoOverview(ReviewStatus.Unavailable, ReviewFault.Capacity,
                    "the retained per-entity metadata passed the configured maximum; no overview is returned",
                    source, null);
            //◆ BoundInference:
            //◆   From:       Source capacity exhausted.
            //◆   Warrants:   A short fold establishes no complete total or coverage assessment.
            if (sweep.BudgetExhausted || sweep.StopFault == RecordFault.Capacity)
                return NoOverview(ReviewStatus.Unavailable, ReviewFault.Capacity,
                    sweep.BudgetExhausted
                        ? "the configured page byte bound could not read the whole fixed source; no partial overview is returned"
                        : "a bound source page could not fit one fact, so the fold never reached the end of the pair; no partial overview is returned",
                    source, null);
            if (sweep.Stopped == RecordReadStatus.Expired || sweep.Stopped == RecordReadStatus.Cancelled)
                return NoOverview(SourceStatus(sweep.Stopped), Mapped(sweep.StopFault),
                    "the fold did not complete: " + sweep.Stopped, source, Standing(sources, source, fold, sweep));

            Readiness readiness = Standing(sources, source, fold, sweep);
            ReviewOverview overview = new ReviewOverview(fold.Activation, fold.Terminal, readiness.Completeness,
                fold.Counts(), source, fold.LocalPublication, fold.ConfiguredPublication);
            ReviewStatus status = ReviewStatus.Found;
            ReviewFault fault = ReviewFault.None;
            string reason = null;
            if (sweep.CustodyOwed)
            {
                status = ReviewStatus.Partial;
                fault = ReviewFault.IoFailure;
                reason = "a source reader close was not observed; its native custody is retained until retirement";
            }
            else if (sweep.Stopped != RecordReadStatus.Read)
            {
                status = ReviewStatus.Partial;
                fault = SourceFault(sweep.Stopped, sweep.StopFault);
                reason = "the fold stopped on the bound source: " + sweep.Stopped;
            }
            else if (sources.Status != RecordReadStatus.Read)
            {
                status = ReviewStatus.Partial;
                fault = SourceFault(sources.Status, sources.Fault);
                reason = "the bound source reported damage beside its readable Commands prefix: " + sources.Status;
            }
            //◆ Invariant:    The nested failure total is established only when the fold reached the end of the
            //◆               bound pair with its reader custody retired, the same completeness the dedicated
            //◆               Failures read uses. A retained custody or a traversal stopped before Evidence keeps
            //◆               the already folded rows and their source while leaving the total unestablished.
            bool failuresWhole = !sweep.CustodyOwed && sweep.Stopped == RecordReadStatus.Read;
            ReviewFailureItemsPage failures = new ReviewFailureItemsPage(status, fault, reason, source,
                failuresWhole ? (long?)fold.FailureTotal : null, fold.FailurePage(),
                fold.HasAfter ? ReviewSelection.EncodeAfter(FailuresView, source, null, fold.AfterStream,
                    fold.AfterSequence, 0) : null);
            return new ReviewAnswer(status, fault, reason, readiness, overview, failures, source.Final);
        }

        //◆ Invariant:    Walk Commands then Evidence with one bounded page and one reader at a time. Observe a reader's
        //◆               close before the next opens.
        private void SweepSource(ReviewSource source, SourceRead sources, MonotonicCut cut, OverviewFold fold,
            Sweep sweep, CancellationToken cancellation)
        {
            SweepCommands(source, cut, fold, sweep, cancellation);
            //◆ BoundInference:
            //◆   From:       Evidence prefix absent or not reached.
            //◆   Warrants:   Absence is a recorded source standing. An unreached stream remains unread.
            if (source.Evidence == null) { sweep.NoteEvidenceAbsent(); return; }
            if (!sweep.Continues || fold.Overflowed) { sweep.NoteEvidenceUnread(); return; }
            if (sources.Status != RecordReadStatus.Read)
            {
                sweep.StopEvidence(sources.Status, sources.Fault);
                return;
            }
            SweepEvidence(source, cut, fold, sweep, cancellation);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the current Commands prefix as the operational bound for the same forward fold.
        //◇   Because:    Handoff, finalization and publication can establish operational facts after the stable
        //◇               boundary. The Record closure gate keeps those rows from changing timeline, command coverage,
        //◇               triggers or failure identities. Evidence remains fixed.
        private void SweepCommands(ReviewSource source, MonotonicCut cut, OverviewFold fold, Sweep sweep,
            CancellationToken cancellation)
        {
            ICommandFactReader reader;
            RecordPrefix walked = source.OperationalCommands ?? source.Commands;
            RecordReadStatus opened = this.record.OpenCommands(this.readRoot, walked, out reader, cut, cancellation);
            try
            {
                if (opened != RecordReadStatus.Read) { sweep.StopCommands(opened, RecordFault.Unestablished); return; }
                if (reader == null) { sweep.StopCommands(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                long progress = -1;
                long resume = sweep.Resume(CommandsStream);
                int frozenMaximum = 0;
                bool frozenKnown = false;
                while (true)
                {
                    if (cancellation.IsCancellationRequested) { sweep.StopCommands(RecordReadStatus.Cancelled, RecordFault.None); return; }
                    int facts;
                    long bytes;
                    if (!sweep.OfferBudget(out facts, out bytes)) return;
                    CommandPage next = reader.ReadNext(facts, bytes, cut, cancellation);
                    if (next == null) { sweep.StopCommands(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    if (next.Status == RecordReadStatus.End) { sweep.NoteCommandsEnded(); return; }
                    if (next.Status != RecordReadStatus.Read) { sweep.StopCommands(next.Status, next.Fault); return; }
                    if (next.Facts.IsDefaultOrEmpty)
                    { sweep.StopCommands(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    bool delivered = false;
                    for (int i = 0; i < next.Facts.Length; i++)
                    {
                        RecordedCommand fact = next.Facts[i];
                        if (fact == null) continue;
                        if (fact.Kind == CommandFactKind.Activation && fact.Activation != null)
                        {
                            fold.NoteActivation(fact.Activation);
                            if (fact.Activation.Settings != null)
                            {
                                frozenMaximum = fact.Activation.Settings.SoftFailureMaximum;
                                frozenKnown = true;
                            }
                        }
                        if (!delivered && fact.Sequence >= resume) { delivered = true; sweep.ChargeBudget(bytes); }
                        if (!Gather(fact, fold, frozenMaximum, frozenKnown, source)) return;
                    }
                    if (next.NextSequence <= progress)
                    { sweep.StopCommands(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    progress = next.NextSequence;
                    sweep.NoteFrontier(CommandsStream, next.NextSequence);
                }
            }
            finally
            {
                if (reader != null)
                {
                    ReaderCloseAnswer closed = reader.Close(cut, cancellation);
                    if (closed == null || closed.Status != ReaderCloseStatus.Retired)
                    {
                        sweep.NoteCustodyOwed();
                        this.admission.RetainOwedReader(reader);
                    }
                }
            }
        }

        private void SweepEvidence(ReviewSource source, MonotonicCut cut, OverviewFold fold, Sweep sweep,
            CancellationToken cancellation)
        {
            IEvidenceFactReader reader;
            RecordReadStatus opened = this.record.OpenEvidence(this.readRoot, source.Evidence, out reader, out _, out _, cut, cancellation);
            try
            {
                if (opened != RecordReadStatus.Read) { sweep.StopEvidence(opened, RecordFault.Unestablished); return; }
                if (reader == null) { sweep.StopEvidence(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                long progress = -1;
                long resume = sweep.Resume(EvidenceStream);
                while (true)
                {
                    if (cancellation.IsCancellationRequested) { sweep.StopEvidence(RecordReadStatus.Cancelled, RecordFault.None); return; }
                    int facts;
                    long bytes;
                    if (!sweep.OfferBudget(out facts, out bytes)) return;
                    EvidencePage next = reader.ReadNext(facts, bytes, cut, cancellation);
                    if (next == null) { sweep.StopEvidence(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    if (next.Status == RecordReadStatus.End) return;
                    if (next.Status != RecordReadStatus.Read) { sweep.StopEvidence(next.Status, next.Fault); return; }
                    if (next.Facts.IsDefaultOrEmpty)
                    { sweep.StopEvidence(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    bool delivered = false;
                    for (int i = 0; i < next.Facts.Length; i++)
                    {
                        RecordedEvidence fact = next.Facts[i];
                        if (fact == null) continue;
                        if (!delivered && fact.Sequence >= resume) { delivered = true; sweep.ChargeBudget(bytes); }
                        if (!GatherEvidence(fact, fold)) return;
                    }
                    if (next.NextSequence <= progress)
                    { sweep.StopEvidence(RecordReadStatus.Unavailable, RecordFault.Unestablished); return; }
                    progress = next.NextSequence;
                    sweep.NoteFrontier(EvidenceStream, next.NextSequence);
                }
            }
            finally
            {
                if (reader != null)
                {
                    ReaderCloseAnswer closed = reader.Close(cut, cancellation);
                    if (closed == null || closed.Status != ReaderCloseStatus.Retired)
                    {
                        sweep.NoteCustodyOwed();
                        this.admission.RetainOwedReader(reader);
                    }
                }
            }
        }

        //◆ Invariant:    A publication report belongs only to the exact stable finalized Commands and Evidence pair.
        //◆               The frame authenticates the report bytes. Both nested prefix claims, including a lawful
        //◆               null Evidence, must match the selection; an identical Commands prefix with a foreign
        //◆               Evidence prefix is neither proof nor a failure of publication, so it is simply not noted.
        private static bool Gather(RecordedCommand fact, OverviewFold fold, int frozenMaximum, bool frozenKnown,
            ReviewSource selected)
        {
            if (fact.Terminal != null) fold.NoteTerminal(fact.Terminal);
            if (fact.Handoff != null) fold.NoteHandoff(fact.Handoff);
            if (fact.Finalized != null) fold.NoteFinalized(fact.Finalized);
            if (fact.Publication != null && selected != null && selected.Final
                && SamePrefix(fact.Publication.Commands, selected.Commands)
                && SamePrefix(fact.Publication.Evidence, selected.Evidence))
                fold.NotePublication(fact.Publication);
            if (!IsTimelineKind(fact.Kind)) return !fold.Overflowed;
            fold.CountTimeline();
            if (fact.Kind == CommandFactKind.Lifecycle)
            {
                if (!fold.NoteLifecycle(fact.Lifecycle)) return false;
                if (LifecycleTriggerClass(fact.Lifecycle).HasValue) fold.CountTrigger();
                return true;
            }
            CommandFact command = fact.Command;
            if (command == null || command.Admission == null || command.Admission.Reference == null) return true;
            if (!fold.NoteCommand(command.Admission.Reference.AdmissionId, CoverageOf(fact))) return false;
            bool unclassified;
            if (ResultTriggerClass(fact, frozenMaximum, frozenKnown, out unclassified).HasValue) fold.CountTrigger();
            FailureItem failure = FailureOf(fact);
            if (failure != null) fold.NoteFailure(CommandsStream, fact.Sequence, failure);
            return true;
        }

        //◆ Invariant:    Only command result or uncertainty establishes continuation and soft-failure count. An
        //◆               admission or issuance leaves these values unknown.
        private static CommandCoverage CoverageOf(RecordedCommand fact)
        {
            CommandFact command = fact.Command;
            bool concluded = fact.Kind == CommandFactKind.Result || fact.Kind == CommandFactKind.Uncertainty;
            CommandObservations observations = command.Observations;
            return new CommandCoverage(command.Admission.Reference,
                command.Admission.Meaning == null ? CommandIntent.EstablishSession : command.Admission.Meaning.Intent,
                command.Admission.Meaning == null ? WaitIntent.NotAWait : command.Admission.Meaning.WaitIntent,
                command.Admission.Classification, command.Stage, command.Uncertainty,
                command.Result == null ? (ObjectiveResultKind?)null : command.Result.Kind,
                concluded ? (ContinuationKind?)command.Continuation : null,
                concluded ? (int?)command.SoftFailureCount : null,
                observations == null ? DiagnosticsCollection.NotApplicable : observations.DiagnosticsCollection,
                observations == null ? null : observations.Observed);
        }

        //◆ BoundInference:
        //◆   From:       A supported command failure.
        //◆   Warrants:   The failure item uses the actual result time if established. Derived shortfalls stay in
        //◆               coverage.
        private static FailureItem FailureOf(RecordedCommand fact)
        {
            CommandFact command = fact.Command;
            if (fact.Kind != CommandFactKind.Result || command.Result == null) return null;
            if (command.Result.Kind != ObjectiveResultKind.Failed
                && command.Result.Kind != ObjectiveResultKind.WaitExpired) return null;
            return new FailureItem(command.Admission.Reference, null,
                command.Result.Kind == ObjectiveResultKind.Failed ? "command-failed" : "command-wait-expired", null,
                command.Observations == null ? null : command.Observations.Observed);
        }

        //◆ Invariant:    One window uses one retained entry. Its frames are counted in constant space.
        private static bool GatherEvidence(RecordedEvidence fact, OverviewFold fold)
        {
            if (fact.Kind == EvidenceFactKind.CaptureClosed) { fold.NoteCaptureClosed(fact.CaptureClosed); return true; }
            if (fact.Kind == EvidenceFactKind.ResourceSample)
            {
                fold.CountResourceSample();
                fold.NoteSeriesSample(EvidenceStream, fact.Sequence, fact.ResourceSample);
                return true;
            }
            if (fact.Kind == EvidenceFactKind.Window)
            {
                WindowFact window = fact.Window;
                if (window == null) return true;
                if (!window.Frames.IsDefault) fold.CountIndex(window.Frames.Length);
                return fold.NoteWindow(window.WindowId, CoverageOf(window));
            }
            if (fact.Kind == EvidenceFactKind.Still)
            {
                if (fact.Still == null) return true;
                fold.CountIndex(1);
                return fold.NoteStill(fact.Still);
            }
            if (fact.Kind == EvidenceFactKind.QualifiedArtifact)
            {
                if (fact.Artifact == null) return true;
                fold.CountIndex(1);
                fold.NoteWantedArtifact(fact.Artifact);
                return fold.NoteArtifact(fact.Artifact);
            }
            if (fact.Kind == EvidenceFactKind.Job) return fold.NoteJob(fact.Job);
            if (fact.Kind == EvidenceFactKind.JobProgress)
            {
                JobProgress progress = fact.JobProgress;
                if (progress == null) return true;
                if (!fold.NoteProgress(progress)) return false;
                if (JobTriggerClass(progress).HasValue) fold.CountTrigger();
                //◆ Invariant:    Record's one terminal job slot prevents a later terminal row from superseding the
                //◆               accepted standing.
                if (progress.Standing == JobStanding.Irrecoverable)
                    fold.NoteFailure(EvidenceStream, fact.Sequence, new FailureItem(null, null,
                        "job-irrecoverable", progress.Reason, progress.Observed));
                return true;
            }
            if (fact.Kind == EvidenceFactKind.Gap)
            {
                GapFact gap = fact.Gap;
                if (gap == null) return true;
                if (!fold.NoteGap(gap)) return false;
                fold.NoteSeriesGap(EvidenceStream, fact.Sequence, gap);
                if (GapTriggerClass(gap).HasValue) fold.CountTrigger();
                //◆ BoundInference:
                //◆   From:       A recorded required gap.
                //◆   Warrants:   It is a shortfall of promised evidence. Optional gaps remain observations without
                //◆               becoming failure items.
                if (gap.Obligation != null && gap.Obligation.Requirement == EvidenceRequirement.Required)
                    fold.NoteFailure(EvidenceStream, fact.Sequence, new FailureItem(gap.Command, null,
                        "required-evidence-gap", gap.Reason, gap.Observed));
                return true;
            }
            //◆ Invariant:    The compact diagnostics row carries the observer's own scalars and the original Evidence
            //◆               sequence.
            if (fact.Kind == EvidenceFactKind.SessionDiagnostics)
            {
                fold.CountTimeline();
                UnassignedDiagnostics diagnostics = fact.SessionDiagnostics;
                if (diagnostics == null) return true;
                return fold.NoteDiagnostics(diagnostics.Identity, new UnassignedDiagnosticCoverage(
                    diagnostics.Session, diagnostics.Observed, diagnostics.Collection,
                    diagnostics.Diagnostics.IsDefault ? (long?)null : diagnostics.Diagnostics.Length,
                    diagnostics.Dropped, diagnostics.DroppedBytes, diagnostics.CountsExact,
                    diagnostics.CallbacksActing, fact.Sequence));
            }
            return true;
        }

        //◆ Invariant:    Preserve window bounds, frame counts and recorded cause. Omission remains unestablished.
        private static WindowCoverage CoverageOf(WindowFact window)
        {
            return new WindowCoverage(window.WindowId, window.Command, window.Obligation,
                window.Frames.IsDefault ? (long?)null : window.Frames.Length, window.From, window.To,
                default(ImmutableArray<string>), window.LifecycleFactIdentity);
        }

        //◆ Scope:        Pass actual fold or source standing to the readiness owner without classifying it in the
        //◆               retrieval protocol.
        private Readiness Standing(SourceRead sources, ReviewSource source, OverviewFold fold, Sweep sweep)
        {
            RecordReadStatus commandsStatus = sweep == null ? sources.Status : sweep.CommandsStatus;
            RecordFault commandsFault = sweep == null ? sources.Fault : sweep.CommandsFault;
            RecordReadStatus evidenceStatus = sweep == null ? sources.Status : sweep.EvidenceStatus;
            RecordFault evidenceFault = sweep == null ? sources.Fault : sweep.EvidenceFault;
            //◆ Invariant:    Supply empty fact collections when no fold ran. Unresolved policy and source standing
            //◆               carry unknown coverage.
            CompletenessFacts coverage = fold == null
                ? new CompletenessFacts(null, ImmutableArray.Create<CommandCoverage>(),
                    ImmutableArray.Create<LifecycleFact>(), ImmutableArray.Create<UnassignedDiagnosticCoverage>(),
                    ImmutableArray.Create<WindowCoverage>(), ImmutableArray.Create<StillFact>(),
                    ImmutableArray.Create<VideoJob>(), ImmutableArray.Create<JobProgress>(),
                    ImmutableArray.Create<QualifiedArtifact>(), ImmutableArray.Create<GapFact>(),
                    null, null, SourcesComplete(sources.Status), ObservedEffect.Unknown, null, finalized: false)
                : fold.Coverage(SourcesComplete(sources.Status), sweep.FrontierStream == EvidenceStream);
            CompletenessAssessment assessed = this.completeness.Assess(coverage);
            return this.readiness.Derive(new ReadinessFacts(commandsStatus, commandsFault, evidenceStatus,
                evidenceFault, fold == null ? null : fold.Activation, fold == null ? null : fold.Terminal,
                fold == null ? null : fold.Handoff, fold == null ? null : fold.CaptureClosed,
                fold == null ? ImmutableArray.Create<PendingJob>()
                    : fold.PendingJobs(!sweep.BudgetExhausted && sweep.Stopped == RecordReadStatus.Read
                        && evidenceStatus == RecordReadStatus.Read), assessed,
                fold == null ? null : fold.Finalized, fold == null ? null : fold.LocalPublication,
                fold == null ? null : fold.ConfiguredPublication,
                fold == null ? ObservedEffect.Unknown : fold.Cleanup,
                //◆ Invariant:    Readiness receives the configured physical root of this read so it can distinguish the
                //◆               origin from a copy.
                this.readRoot));
        }

        //◆ Invariant:    Failure paging replays the discarded prefix in bounded source pages. The replay spends none of
        //◆               the allowance for new ground. A whole fold establishes the total.
        private ReviewFailureItemsPage Failures(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        {
            if (!PositiveLimits())
                return NoFailures(ReviewStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive", request.Source);
            SourceRead sources = this.record.ReadSources(this.readRoot, request.Binding, request.Cut, cancellation);
            if (sources == null)
                return NoFailures(ReviewStatus.Unavailable, ReviewFault.Unknown,
                    "the record returned no source answer", request.Source);
            ReviewSource source = Selected(sources);
            if (!CommandsUsable(sources, source))
                return NoFailures(SourceStatus(sources.Status), SourceFault(sources.Status, sources.Fault),
                    "the bound source is not readable: " + sources.Status, source);
            //◆ Precondition: The selected pair must still be the exact original pair.
            if (!SamePair(request.Source, source))
                return NoFailures(ReviewStatus.Unavailable, ReviewFault.Changed,
                    "the selected source is no longer the bound original pair", source);

            int skipStream = CommandsStream;
            long skipSequence = 0;
            if (!string.IsNullOrEmpty(request.After))
            {
                int start = ReviewSelection.CursorStart(request.After, FailuresView, source, null);
                long stream = ReviewSelection.CursorField(request.After, start, 0);
                long sequence = ReviewSelection.CursorField(request.After, start, 1);
                long ordinal = ReviewSelection.CursorField(request.After, start, 2);
                if (start < 0 || stream < CommandsStream || stream > EvidenceStream || sequence < 0 || ordinal != 0)
                    return NoFailures(ReviewStatus.Unavailable, ReviewFault.Changed,
                        "the continuation does not name this exact bound source and failure-items position", source);
                skipStream = (int)stream;
                skipSequence = sequence;
            }

            int page = request.MaximumItems < this.limits.MaximumPageItems
                ? request.MaximumItems : this.limits.MaximumPageItems;
            long bytes = request.MaximumBytes < this.limits.MaximumPageBytes
                ? request.MaximumBytes : this.limits.MaximumPageBytes;
            //◆ Scope:        Return failure items, total and continuation without retaining per-entity coverage facts.
            OverviewFold fold = new OverviewFold(0, false, page, FailuresView, null, skipStream, skipSequence);
            Sweep sweep = new Sweep(bytes, this.limits.SourcePageFacts, this.limits.SourcePageBytes,
                skipStream, skipSequence);
            SweepSource(source, sources, request.Cut, fold, sweep, cancellation);

            //◆ BoundInference:
            //◆   From:       A short failure fold.
            //◆   Warrants:   The total is unestablished.
            bool whole = !sweep.BudgetExhausted && sweep.Stopped == RecordReadStatus.Read && !sweep.CustodyOwed;
            //◆ Invariant:    A short call with no new ground returns no continuation.
            bool stalled = !whole && !fold.HasAfter && !sweep.Advanced;
            ReviewFault fault = ReviewFault.None;
            string reason = null;
            bool damaged = false;
            if (sweep.CustodyOwed)
            { fault = ReviewFault.IoFailure; reason = "a source reader close was not observed; its native custody is retained until retirement"; }
            else if (sweep.BudgetExhausted)
            {
                fault = ReviewFault.Capacity;
                reason = stalled
                    ? "this page's byte bound reached no item past the continuation, so nothing is established"
                    : "the page byte bound ended the fold before the whole source was counted, so the total is unknown and the continuation names the next unscanned address";
            }
            else if (sweep.Stopped != RecordReadStatus.Read)
            { fault = SourceFault(sweep.Stopped, sweep.StopFault); reason = "the fold stopped on the bound source: " + sweep.Stopped; }
            else if (sources.Status != RecordReadStatus.Read)
            {
                damaged = true;
                fault = SourceFault(sources.Status, sources.Fault);
                reason = "the bound source reported damage beside its readable Commands prefix: " + sources.Status;
            }

            //◆ BoundInference:
            //◆   From:       No item and no position.
            //◆   Warrants:   The answer establishes no page and preserves the actual shortfall reason, including cut,
            //◆               custody or damage.
            if (stalled)
                return NoFailures(
                    sweep.Stopped == RecordReadStatus.Expired || sweep.Stopped == RecordReadStatus.Cancelled
                        ? SourceStatus(sweep.Stopped) : ReviewStatus.Unavailable,
                    fault, reason + "; no item and no further position are offered", source);

            //◆ BoundInference:
            //◆   From:       After.
            //◆   Warrants:   A full page names its first untaken item. A short advancing fold names the next unscanned
            //◆               address.
            string after = fold.HasAfter
                ? ReviewSelection.EncodeAfter(FailuresView, source, null, fold.AfterStream, fold.AfterSequence, 0)
                : whole ? null
                    : ReviewSelection.EncodeAfter(FailuresView, source, null, sweep.FrontierStream,
                        sweep.FrontierSequence, 0);
            return new ReviewFailureItemsPage(whole && !damaged ? ReviewStatus.Found : ReviewStatus.Partial, fault,
                reason, source, whole ? (long?)fold.FailureTotal : null, fold.FailurePage(), after);
        }

        //◆ Invariant:    Series uses the failure page's continuation and replay law. Samples and gaps share one bound
        //◆               in source order.
        private SeriesAnswer Series(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (!PositiveLimits())
                return NoSeries(ReviewStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive", request.Source);
            SourceRead sources = this.record.ReadSources(this.readRoot, request.Binding, request.Cut, cancellation);
            if (sources == null)
                return NoSeries(ReviewStatus.Unavailable, ReviewFault.Unknown,
                    "the record returned no source answer", request.Source);
            ReviewSource source = Selected(sources);
            if (!CommandsUsable(sources, source))
                return NoSeries(SourceStatus(sources.Status), SourceFault(sources.Status, sources.Fault),
                    "the bound source is not readable: " + sources.Status, source);
            if (!SamePair(request.Source, source))
                return NoSeries(ReviewStatus.Unavailable, ReviewFault.Changed,
                    "the selected source is no longer the bound original pair", source);

            int skipStream = CommandsStream;
            long skipSequence = 0;
            if (!string.IsNullOrEmpty(request.After))
            {
                int start = ReviewSelection.CursorStart(request.After, SeriesView, source, null);
                long stream = ReviewSelection.CursorField(request.After, start, 0);
                long sequence = ReviewSelection.CursorField(request.After, start, 1);
                long ordinal = ReviewSelection.CursorField(request.After, start, 2);
                if (start < 0 || stream < CommandsStream || stream > EvidenceStream || sequence < 0 || ordinal != 0)
                    return NoSeries(ReviewStatus.Unavailable, ReviewFault.Changed,
                        "the continuation does not name this exact bound source and series position", source);
                skipStream = (int)stream;
                skipSequence = sequence;
            }

            int page = request.MaximumItems < this.limits.MaximumPageItems
                ? request.MaximumItems : this.limits.MaximumPageItems;
            long bytes = request.MaximumBytes < this.limits.MaximumPageBytes
                ? request.MaximumBytes : this.limits.MaximumPageBytes;
            OverviewFold fold = new OverviewFold(0, false, page, SeriesView, null, skipStream, skipSequence);
            Sweep sweep = new Sweep(bytes, this.limits.SourcePageFacts, this.limits.SourcePageBytes,
                skipStream, skipSequence);
            SweepSource(source, sources, request.Cut, fold, sweep, cancellation);

            bool whole = !sweep.BudgetExhausted && sweep.Stopped == RecordReadStatus.Read && !sweep.CustodyOwed;
            bool stalled = !whole && !fold.HasAfter && !sweep.Advanced;
            ReviewFault fault = ReviewFault.None;
            string reason = null;
            bool damaged = false;
            if (sweep.CustodyOwed)
            { fault = ReviewFault.IoFailure; reason = "a source reader close was not observed; its native custody is retained until retirement"; }
            else if (sweep.BudgetExhausted)
            {
                fault = ReviewFault.Capacity;
                reason = stalled
                    ? "this page's byte bound reached no item past the continuation, so nothing is established"
                    : "the page byte bound ended the fold early, and the continuation names the next unscanned address";
            }
            else if (sweep.Stopped != RecordReadStatus.Read)
            { fault = SourceFault(sweep.Stopped, sweep.StopFault); reason = "the fold stopped on the bound source: " + sweep.Stopped; }
            else if (sources.Status != RecordReadStatus.Read)
            {
                damaged = true;
                fault = SourceFault(sources.Status, sources.Fault);
                reason = "the bound source reported damage beside its readable Commands prefix: " + sources.Status;
            }
            if (stalled)
                return NoSeries(
                    sweep.Stopped == RecordReadStatus.Expired || sweep.Stopped == RecordReadStatus.Cancelled
                        ? SourceStatus(sweep.Stopped) : ReviewStatus.Unavailable,
                    fault, reason + "; no item and no further position are offered", source);
            string after = fold.HasAfter
                ? ReviewSelection.EncodeAfter(SeriesView, source, null, fold.AfterStream, fold.AfterSequence, 0)
                : whole ? null
                    : ReviewSelection.EncodeAfter(SeriesView, source, null, sweep.FrontierStream,
                        sweep.FrontierSequence, 0);
            return new SeriesAnswer(whole && !damaged ? ReviewStatus.Found : ReviewStatus.Partial, fault, reason,
                source, fold.SamplePage(), fold.SeriesGapPage(), after);
        }

        //◆ Scope:
        //◆   Covers:     Find one accepted artifact in the fixed pair and delegate its bounded range to the file owner.
        //◆   Excludes:   Requalification, raw frame substitution and writes.
        //◆ Precondition: A damaged or lapsed scan submits no payload read.
        private ReviewEvidenceAnswer Evidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        {
            if (!PositiveLimits())
                return NoEvidence(PayloadReadStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive");
            if (request.Artifact.Role == ArtifactRole.VideoInput)
                return NoEvidence(PayloadReadStatus.Unqualified, ReviewFault.None,
                    "a raw video input frame is never served as qualified evidence");
            SourceRead sources = this.record.ReadSources(this.readRoot, request.Artifact.Binding, request.Cut,
                cancellation);
            if (sources == null)
                return NoEvidence(PayloadReadStatus.Unavailable, ReviewFault.Unknown,
                    "the record returned no source answer");
            ReviewSource source = Selected(sources);
            if (!CommandsUsable(sources, source))
                return NoEvidence(PayloadStatus(sources.Status), SourceFault(sources.Status, sources.Fault),
                    "the bound source is not readable: " + sources.Status);
            //◆ BoundInference:
            //◆   From:       An aggregate source answer that is not Read.
            //◆   Warrants:   The Evidence standing is damaged or unknown, so no fold over this pair can establish
            //◆               that an artifact identity is absent. A usable Commands prefix is not an observation of
            //◆               Evidence.
            //◆ Invariant:    A lawfully unwritten Evidence stream answers Read with a Missing fault, so it still
            //◆               reaches the fold and a complete walk can establish an absent artifact.
            if (sources.Status != RecordReadStatus.Read)
                return NoEvidence(PayloadStatus(sources.Status), SourceFault(sources.Status, sources.Fault),
                    "the bound source reported damage beside its readable Commands prefix: " + sources.Status);

            //◆ Invariant:    Artifact lookup has no replay. Each ask uses the page byte allowance, and exhaustion
            //◆               refuses the lookup.
            OverviewFold fold = new OverviewFold(0, false, 0, NoPagedView, request.Artifact.Identity,
                CommandsStream, 0);
            Sweep sweep = new Sweep(this.limits.MaximumPageBytes, this.limits.SourcePageFacts,
                this.limits.SourcePageBytes, CommandsStream, 0);
            SweepSource(source, sources, request.Cut, fold, sweep, cancellation);

            if (sweep.Stopped == RecordReadStatus.Expired || sweep.Stopped == RecordReadStatus.Cancelled)
                return NoEvidence(PayloadStatus(sweep.Stopped), Mapped(sweep.StopFault),
                    "the fold did not complete: " + sweep.Stopped);
            if (sweep.BudgetExhausted)
                return NoEvidence(PayloadReadStatus.Unavailable, ReviewFault.Capacity,
                    "the configured page byte bound could not read the whole pair, so this artifact is unestablished");
            if (sweep.CustodyOwed)
                return NoEvidence(PayloadReadStatus.Unavailable, ReviewFault.IoFailure,
                    "a source reader close was not observed; its native custody is retained until retirement");
            if (sweep.Stopped != RecordReadStatus.Read)
                return NoEvidence(PayloadStatus(sweep.Stopped), SourceFault(sweep.Stopped, sweep.StopFault),
                    "the fold stopped on the bound source: " + sweep.Stopped);

            //◆ BoundInference:
            //◆   From:       Absent artifact.
            //◆   Warrants:   The selected pair was wholly readable and recorded no such identity. A failed or cut-short
            //◆               read cannot establish absence.
            QualifiedArtifact accepted = fold.FoundArtifact;
            if (accepted == null)
                return NoEvidence(PayloadReadStatus.Absent, ReviewFault.Missing,
                    "the bound source recorded no accepted artifact of that identity");
            if (string.IsNullOrEmpty(accepted.QualificationRule) || string.IsNullOrEmpty(accepted.RelativePath)
                || accepted.Content == null || string.IsNullOrEmpty(accepted.Content.Sha256))
                return NoEvidence(PayloadReadStatus.Unqualified, ReviewFault.None,
                    "that recorded artifact carries no admitted qualification rule, own path and content binding");
            //◆ Precondition: The requested length and SHA-256 must match the accepted output binding. The digest of
            //◆               encoded input frames cannot stand for output content.
            if (!SameContent(request.Artifact.Content, accepted.Content))
                return NoEvidence(PayloadReadStatus.Changed, ReviewFault.Changed,
                    "the requested content binding is not the one this source accepted for that artifact");
            if (request.Offset > accepted.Content.Length)
                return NoEvidence(PayloadReadStatus.Refused, ReviewFault.Invalid,
                    "the requested offset is past the accepted length of that artifact");

            PayloadRead read = this.payloads.Read(this.readRoot, request.Artifact.Binding, accepted.RelativePath,
                accepted.Content, request.Offset, request.MaximumBytes, request.Cut, cancellation);
            if (read == null)
                return NoEvidence(PayloadReadStatus.Unavailable, ReviewFault.Unknown,
                    "the payload owner returned no read answer");
            //◆ Invariant:    Return only bytes, observed binding and digest comparison actually established by the
            //◆               payload owner. Null bytes differ from an established empty array.
            return new ReviewEvidenceAnswer(read.Status, PayloadFault(read.Status),
                read.Bytes == null ? default(ImmutableArray<byte>) : ImmutableArray.Create(read.Bytes),
                read.Actual, request.Offset, read.WholeDigestMatched, null);
        }

        private static bool SameContent(ContentBinding requested, ContentBinding accepted)
        {
            if (requested == null || accepted == null) return false;
            return requested.Length == accepted.Length && string.Equals(requested.Sha256, accepted.Sha256);
        }

        private static PayloadReadStatus PayloadStatus(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Absent || status == RecordReadStatus.NoActivation) return PayloadReadStatus.Absent;
            if (status == RecordReadStatus.Changed) return PayloadReadStatus.Changed;
            if (status == RecordReadStatus.Expired) return PayloadReadStatus.Expired;
            if (status == RecordReadStatus.Cancelled) return PayloadReadStatus.Cancelled;
            if (status == RecordReadStatus.Refused) return PayloadReadStatus.Refused;
            return PayloadReadStatus.Unavailable;
        }

        //◆ BoundInference:
        //◆   From:       Unqualified or lapsed payload answer.
        //◆   Warrants:   The status carries the reason without an additional read fault.
        private static ReviewFault PayloadFault(PayloadReadStatus status)
        {
            switch (status)
            {
                case PayloadReadStatus.Absent: return ReviewFault.Missing;
                case PayloadReadStatus.Changed: return ReviewFault.Changed;
                case PayloadReadStatus.Unavailable: return ReviewFault.IoFailure;
                case PayloadReadStatus.Refused: return ReviewFault.Invalid;
                default: return ReviewFault.None;
            }
        }

        //◆ Precondition: Both selected prefixes must match the pair bound by this read.
        private static bool SamePair(ReviewSource selected, ReviewSource bound)
        {
            return selected.Final == bound.Final && SamePrefix(selected.Commands, bound.Commands)
                && SamePrefix(selected.Evidence, bound.Evidence);
        }
        private static bool SamePrefix(RecordPrefix selected, RecordPrefix bound)
        {
            if (selected == null || bound == null) return selected == null && bound == null;
            return selected.Stream == bound.Stream && selected.End == bound.End
                && selected.LastSequence == bound.LastSequence
                && string.Equals(selected.SourceId, bound.SourceId)
                && string.Equals(selected.ChainDigest, bound.ChainDigest);
        }

        private static ReviewAnswer NoOverview(ReviewStatus status, ReviewFault fault, string reason,
            ReviewSource source, Readiness readiness)
        {
            return new ReviewAnswer(status, fault, reason, readiness, null, null, source != null && source.Final);
        }

        private static ReviewFailureItemsPage NoFailures(ReviewStatus status, ReviewFault fault, string reason,
            ReviewSource source)
        {
            return new ReviewFailureItemsPage(status, fault, reason, source, null,
                default(ImmutableArray<FailureItem>), null);
        }

        //◆ BoundInference:
        //◆   From:       A refusal before any page is established.
        //◆   Warrants:   Items are unknown and there is no continuation. The refusal establishes neither series
        //◆               exhaustion nor an empty artifact.
        private static SeriesAnswer NoSeries(ReviewStatus status, ReviewFault fault, string reason,
            ReviewSource source)
        {
            return new SeriesAnswer(status, fault, reason, source, default(ImmutableArray<ResourceSample>),
                default(ImmutableArray<GapFact>), null);
        }

        private static ReviewEvidenceAnswer NoEvidence(PayloadReadStatus status, ReviewFault fault, string reason)
        {
            return new ReviewEvidenceAnswer(status, fault, default(ImmutableArray<byte>), null, 0L, null, reason);
        }

        //◆ Invariant:    Charge one retained entry per distinct recorded entity. Category tallies and the failure page
        //◆               stay bounded for this call.
        private sealed class OverviewFold
        {
            private readonly Dictionary<string, int> commandSlots = new Dictionary<string, int>();
            private readonly List<CommandCoverage> commandList = new List<CommandCoverage>();
            private readonly Dictionary<string, int> lifecycleSlots = new Dictionary<string, int>();
            private readonly List<LifecycleFact> lifecycleList = new List<LifecycleFact>();
            private readonly Dictionary<string, int> diagnosticSlots = new Dictionary<string, int>();
            private readonly List<UnassignedDiagnosticCoverage> diagnosticList = new List<UnassignedDiagnosticCoverage>();
            private readonly Dictionary<string, int> windowSlots = new Dictionary<string, int>();
            private readonly List<WindowCoverage> windowList = new List<WindowCoverage>();
            private readonly Dictionary<string, int> stillSlots = new Dictionary<string, int>();
            private readonly List<StillFact> stillList = new List<StillFact>();
            private readonly Dictionary<string, int> jobSlots = new Dictionary<string, int>();
            private readonly List<VideoJob> jobList = new List<VideoJob>();
            private readonly Dictionary<string, int> progressSlots = new Dictionary<string, int>();
            private readonly List<JobProgress> progressList = new List<JobProgress>();
            private readonly Dictionary<string, int> artifactSlots = new Dictionary<string, int>();
            private readonly List<QualifiedArtifact> artifactList = new List<QualifiedArtifact>();
            private readonly Dictionary<string, int> gapSlots = new Dictionary<string, int>();
            private readonly List<GapFact> gapList = new List<GapFact>();
            private readonly List<FailureItem> failurePage = new List<FailureItem>();
            private readonly long maximumEntries;
            private readonly bool retainsEntities;
            private readonly int maximumPage;
            private readonly int pageView;
            private readonly string wantedArtifact;
            private readonly List<ResourceSample> samplePage = new List<ResourceSample>();
            private readonly List<GapFact> seriesGapPage = new List<GapFact>();
            private QualifiedArtifact foundArtifact;
            private readonly int skipStream;
            private readonly long skipSequence;
            private bool afterSet;
            private int afterStream;
            private long afterSequence;
            private long entries;
            private long timelineRows;
            private long indexRows;
            private long triggerRows;
            private long resourceSamples;
            private long failureTotal;
            private ActivationSnapshot activation;
            private TerminalSnapshot terminal;
            private HandoffFact handoff;
            private CaptureClosure captureClosed;
            private FinalizedFact finalized;
            private PublicationFact localPublication;
            private PublicationFact configuredPublication;
            private ObservedEffect cleanup;
            private bool overflowed;

            //◆ Invariant:    The failure skip is the first item address wanted. The same fold supplies overview and
            //◆               later failure pages. Failure-only reads retain no entities.
            public OverviewFold(long maximumEntries, bool retainsEntities, int maximumPage, int pageView,
                string wantedArtifact, int skipStream, long skipSequence)
            {
                this.maximumEntries = maximumEntries;
                this.retainsEntities = retainsEntities;
                this.maximumPage = maximumPage;
                this.pageView = pageView;
                this.wantedArtifact = wantedArtifact;
                this.skipStream = skipStream;
                this.skipSequence = skipSequence;
                this.cleanup = ObservedEffect.Unknown;
            }

            public bool Overflowed { get { return this.overflowed; } }
            public long FailureTotal { get { return this.failureTotal; } }
            public bool HasAfter { get { return this.afterSet; } }
            public int AfterStream { get { return this.afterStream; } }
            public long AfterSequence { get { return this.afterSequence; } }
            public ActivationSnapshot Activation { get { return this.activation; } }
            public TerminalSnapshot Terminal { get { return this.terminal; } }
            public HandoffFact Handoff { get { return this.handoff; } }
            public CaptureClosure CaptureClosed { get { return this.captureClosed; } }
            public FinalizedFact Finalized { get { return this.finalized; } }
            public PublicationFact LocalPublication { get { return this.localPublication; } }
            public PublicationFact ConfiguredPublication { get { return this.configuredPublication; } }
            public ObservedEffect Cleanup { get { return this.cleanup; } }

            //◆ Invariant:    An existing entity replaces its entry without another charge. An unestablished identity is
            //◆               never retained.
            private bool Charged()
            {
                this.entries = this.entries + 1;
                if (this.entries > this.maximumEntries) this.overflowed = true;
                return !this.overflowed;
            }

            public bool NoteCommand(string admissionId, CommandCoverage coverage)
            {
                if (!this.retainsEntities) return true;
                if (string.IsNullOrEmpty(admissionId)) return !this.overflowed;
                int slot;
                if (this.commandSlots.TryGetValue(admissionId, out slot)) { this.commandList[slot] = coverage; return true; }
                if (!Charged()) return false;
                this.commandList.Add(coverage);
                this.commandSlots[admissionId] = this.commandList.Count - 1;
                return true;
            }

            public bool NoteLifecycle(LifecycleFact fact)
            {
                if (!this.retainsEntities) return true;
                if (fact == null || string.IsNullOrEmpty(fact.Identity)) return !this.overflowed;
                int slot;
                if (this.lifecycleSlots.TryGetValue(fact.Identity, out slot)) { this.lifecycleList[slot] = fact; return true; }
                if (!Charged()) return false;
                this.lifecycleList.Add(fact);
                this.lifecycleSlots[fact.Identity] = this.lifecycleList.Count - 1;
                return true;
            }

            public bool NoteDiagnostics(string identity, UnassignedDiagnosticCoverage coverage)
            {
                if (!this.retainsEntities) return true;
                if (string.IsNullOrEmpty(identity)) return !this.overflowed;
                int slot;
                if (this.diagnosticSlots.TryGetValue(identity, out slot)) { this.diagnosticList[slot] = coverage; return true; }
                if (!Charged()) return false;
                this.diagnosticList.Add(coverage);
                this.diagnosticSlots[identity] = this.diagnosticList.Count - 1;
                return true;
            }

            public bool NoteWindow(string windowId, WindowCoverage coverage)
            {
                if (!this.retainsEntities) return true;
                if (string.IsNullOrEmpty(windowId)) return !this.overflowed;
                int slot;
                if (this.windowSlots.TryGetValue(windowId, out slot)) { this.windowList[slot] = coverage; return true; }
                if (!Charged()) return false;
                this.windowList.Add(coverage);
                this.windowSlots[windowId] = this.windowList.Count - 1;
                return true;
            }

            public bool NoteStill(StillFact still)
            {
                if (!this.retainsEntities) return true;
                if (still == null || string.IsNullOrEmpty(still.StillId)) return !this.overflowed;
                int slot;
                if (this.stillSlots.TryGetValue(still.StillId, out slot)) { this.stillList[slot] = still; return true; }
                if (!Charged()) return false;
                this.stillList.Add(still);
                this.stillSlots[still.StillId] = this.stillList.Count - 1;
                return true;
            }

            //◆ Precondition: Link a job to a window only by the recorded window key.
            public bool NoteJob(VideoJob job)
            {
                if (!this.retainsEntities) return true;
                if (job == null || string.IsNullOrEmpty(job.JobId)) return !this.overflowed;
                int slot;
                if (this.jobSlots.TryGetValue(job.JobId, out slot)) this.jobList[slot] = job;
                else
                {
                    if (!Charged()) return false;
                    this.jobList.Add(job);
                    this.jobSlots[job.JobId] = this.jobList.Count - 1;
                }
                if (job.WindowIds.IsDefault) return true;
                for (int i = 0; i < job.WindowIds.Length; i++)
                {
                    string windowId = job.WindowIds[i];
                    int window;
                    if (string.IsNullOrEmpty(windowId) || !this.windowSlots.TryGetValue(windowId, out window)) continue;
                    //◆ Invariant:    Replacing a retained entry when linking a job preserves its recorded bounds and
                    //◆               cause.
                    WindowCoverage held = this.windowList[window];
                    this.windowList[window] = new WindowCoverage(held.WindowId, held.Command, held.Obligation,
                        held.SelectedFrames, held.From, held.To, WithJob(held.JobIds, job.JobId),
                        held.LifecycleFactIdentity);
                }
                return true;
            }

            private static ImmutableArray<string> WithJob(ImmutableArray<string> held, string jobId)
            {
                if (held.IsDefault) return ImmutableArray.Create(jobId);
                for (int i = 0; i < held.Length; i++) if (string.Equals(held[i], jobId)) return held;
                List<string> joined = new List<string>();
                for (int i = 0; i < held.Length; i++) joined.Add(held[i]);
                joined.Add(jobId);
                return ImmutableArray.Create(joined.ToArray());
            }

            public bool NoteProgress(JobProgress progress)
            {
                if (!this.retainsEntities) return true;
                if (progress == null || string.IsNullOrEmpty(progress.JobId)) return !this.overflowed;
                int slot;
                if (this.progressSlots.TryGetValue(progress.JobId, out slot)) { this.progressList[slot] = progress; return true; }
                if (!Charged()) return false;
                this.progressList.Add(progress);
                this.progressSlots[progress.JobId] = this.progressList.Count - 1;
                return true;
            }

            public bool NoteArtifact(QualifiedArtifact artifact)
            {
                if (!this.retainsEntities) return true;
                if (artifact == null || string.IsNullOrEmpty(artifact.ArtifactId)) return !this.overflowed;
                int slot;
                if (this.artifactSlots.TryGetValue(artifact.ArtifactId, out slot)) { this.artifactList[slot] = artifact; return true; }
                if (!Charged()) return false;
                this.artifactList.Add(artifact);
                this.artifactSlots[artifact.ArtifactId] = this.artifactList.Count - 1;
                return true;
            }

            public bool NoteGap(GapFact gap)
            {
                if (!this.retainsEntities) return true;
                if (gap == null || string.IsNullOrEmpty(gap.Identity)) return !this.overflowed;
                int slot;
                if (this.gapSlots.TryGetValue(gap.Identity, out slot)) { this.gapList[slot] = gap; return true; }
                if (!Charged()) return false;
                this.gapList.Add(gap);
                this.gapSlots[gap.Identity] = this.gapList.Count - 1;
                return true;
            }

            public void CountTimeline() { this.timelineRows = this.timelineRows + 1; }
            public void CountIndex(long rows) { this.indexRows = this.indexRows + rows; }
            public void CountTrigger() { this.triggerRows = this.triggerRows + 1; }
            public void CountResourceSample() { this.resourceSamples = this.resourceSamples + 1; }

            //◆ Invariant:    Count every classified failure, including replay. Materialize only bounded items at or
            //◆               after the resume position, with the first untaken item as After.
            public void NoteFailure(int stream, long sequence, FailureItem item)
            {
                if (item == null) return;
                this.failureTotal = this.failureTotal + 1;
                if (this.pageView != FailuresView) return;
                if (Skipped(stream, sequence)) return;
                if (this.failurePage.Count < this.maximumPage) { this.failurePage.Add(item); return; }
                NoteUntaken(stream, sequence);
            }

            //◆ Invariant:    Samples and gaps share one item bound and source-ordered position.
            public void NoteSeriesSample(int stream, long sequence, ResourceSample sample)
            {
                if (sample == null || this.pageView != SeriesView || Skipped(stream, sequence)) return;
                if (SeriesPageOpen()) { this.samplePage.Add(sample); return; }
                NoteUntaken(stream, sequence);
            }
            public void NoteSeriesGap(int stream, long sequence, GapFact gap)
            {
                if (gap == null || this.pageView != SeriesView || Skipped(stream, sequence)) return;
                if (SeriesPageOpen()) { this.seriesGapPage.Add(gap); return; }
                NoteUntaken(stream, sequence);
            }
            private bool SeriesPageOpen()
            {
                return this.samplePage.Count + this.seriesGapPage.Count < this.maximumPage;
            }
            private bool Skipped(int stream, long sequence)
            {
                return stream < this.skipStream || (stream == this.skipStream && sequence < this.skipSequence);
            }
            private void NoteUntaken(int stream, long sequence)
            {
                if (this.afterSet) return;
                this.afterSet = true;
                this.afterStream = stream;
                this.afterSequence = sequence;
            }

            public void NoteWantedArtifact(QualifiedArtifact artifact)
            {
                if (artifact == null || this.wantedArtifact == null) return;
                if (artifact.ArtifactId == this.wantedArtifact) this.foundArtifact = artifact;
            }
            public QualifiedArtifact FoundArtifact { get { return this.foundArtifact; } }
            public ImmutableArray<ResourceSample> SamplePage()
            {
                return ImmutableArray.Create(this.samplePage.ToArray());
            }
            public ImmutableArray<GapFact> SeriesGapPage()
            {
                return ImmutableArray.Create(this.seriesGapPage.ToArray());
            }

            public void NoteActivation(ActivationSnapshot fact) { if (fact != null) this.activation = fact; }
            //◆ Invariant:    The first terminal latch survives later rows carrying its own later revision.
            public void NoteTerminal(TerminalSnapshot fact) { if (fact != null) this.terminal = fact; }
            public void NoteHandoff(HandoffFact fact)
            {
                if (fact == null) return;
                this.handoff = fact;
                if (fact.Capture != null) this.captureClosed = fact.Capture;
                if (fact.ForegroundCleanup != ObservedEffect.Unknown) this.cleanup = fact.ForegroundCleanup;
            }
            public void NoteCaptureClosed(CaptureClosure fact) { if (fact != null) this.captureClosed = fact; }
            public void NoteFinalized(FinalizedFact fact)
            {
                if (fact == null) return;
                this.finalized = fact;
                if (fact.RemainingCleanup != ObservedEffect.Unknown) this.cleanup = fact.RemainingCleanup;
            }
            //◆ Invariant:    The last publication fact is selected separately per scope. Configured never overwrites
            //◆               local.
            public void NotePublication(PublicationFact fact)
            {
                if (fact == null) return;
                if (fact.Scope == PublicationScope.Local) this.localPublication = fact;
                else this.configuredPublication = fact;
            }

            public CompletenessFacts Coverage(bool? sourcesComplete, bool commandsReachedEnd)
            {
                int? frozenSoftFailureMaximum = this.activation == null || this.activation.Settings == null
                    ? null : (int?)this.activation.Settings.SoftFailureMaximum;
                return new CompletenessFacts(this.activation == null ? null : this.activation.Policy,
                    ImmutableArray.Create(this.commandList.ToArray()),
                    ImmutableArray.Create(this.lifecycleList.ToArray()),
                    ImmutableArray.Create(this.diagnosticList.ToArray()),
                    ImmutableArray.Create(this.windowList.ToArray()),
                    ImmutableArray.Create(this.stillList.ToArray()),
                    ImmutableArray.Create(this.jobList.ToArray()),
                    ImmutableArray.Create(this.progressList.ToArray()),
                    ImmutableArray.Create(this.artifactList.ToArray()),
                    ImmutableArray.Create(this.gapList.ToArray()),
                    this.resourceSamples, this.captureClosed == null ? (bool?)null : true, sourcesComplete,
                    this.cleanup, frozenSoftFailureMaximum, this.finalized != null, commandsReachedEnd);
            }

            //◆ Invariant:    An irrecoverable job is settled and belongs in failures. A completed Evidence read
            //◆               establishes job membership independently of a later close answer.
            public ImmutableArray<PendingJob> PendingJobs(bool evidenceComplete)
            {
                List<PendingJob> pending = new List<PendingJob>();
                for (int i = 0; i < this.progressList.Count; i++)
                {
                    JobProgress progress = this.progressList[i];
                    if (progress.Standing != JobStanding.Pending && progress.Standing != JobStanding.Processing) continue;
                    pending.Add(new PendingJob(progress.JobId, progress.Standing, progress.Reason));
                }
                if (evidenceComplete)
                {
                    foreach (VideoJob job in this.jobList)
                    {
                        if (!this.progressSlots.ContainsKey(job.JobId))
                            pending.Add(new PendingJob(job.JobId, JobStanding.Pending,
                                "accepted; no progress recorded (no encode outcome or delay reason)"));
                    }
                }
                return ImmutableArray.Create(pending.ToArray());
            }

            public ReviewCounts Counts()
            {
                return new ReviewCounts(this.timelineRows, this.indexRows, this.jobList.Count, this.triggerRows,
                    this.gapList.Count, this.failureTotal);
            }

            public ImmutableArray<FailureItem> FailurePage()
            {
                return ImmutableArray.Create(this.failurePage.ToArray());
            }
        }

        //◆ Scope:        Track one fold's source standings, byte budget and reader custody.
        private sealed class Sweep
        {
            private readonly int sourcePageFacts;
            private readonly long sourcePageBytes;
            private readonly int skipStream;
            private readonly long skipSequence;
            private long remainingBytes;
            private int frontierStream;
            private long frontierSequence;
            private bool budgetExhausted;
            private bool custodyOwed;
            private RecordReadStatus commandsStatus;
            private RecordFault commandsFault;
            private RecordReadStatus evidenceStatus;
            private RecordFault evidenceFault;
            private RecordReadStatus stopped;
            private RecordFault stopFault;

            public Sweep(long maximumBytes, int sourcePageFacts, long sourcePageBytes, int skipStream, long skipSequence)
            {
                this.remainingBytes = maximumBytes;
                this.sourcePageFacts = sourcePageFacts;
                this.sourcePageBytes = sourcePageBytes;
                this.skipStream = skipStream;
                this.skipSequence = skipSequence;
                this.frontierStream = skipStream;
                this.frontierSequence = skipSequence;
                this.commandsStatus = RecordReadStatus.Read;
                this.evidenceStatus = RecordReadStatus.Read;
                this.stopped = RecordReadStatus.Read;
            }

            public int FrontierStream { get { return this.frontierStream; } }
            public long FrontierSequence { get { return this.frontierSequence; } }
            //◆ Invariant:    Offer no further position when the scan did not advance beyond its own resume point.
            public bool Advanced
            {
                get
                {
                    return this.frontierStream > this.skipStream
                        || (this.frontierStream == this.skipStream && this.frontierSequence > this.skipSequence);
                }
            }

            //◆ BoundInference:
            //◆   From:       New ground.
            //◆   Warrants:   It starts at the resume sequence in its own stream. Earlier streams are replay. Later
            //◆               streams are new ground.
            public long Resume(int stream)
            {
                if (stream == this.skipStream) return this.skipSequence;
                return stream < this.skipStream ? long.MaxValue : 0;
            }

            public void NoteFrontier(int stream, long next)
            {
                if (stream < this.frontierStream) return;
                if (stream == this.frontierStream && next <= this.frontierSequence) return;
                this.frontierStream = stream;
                this.frontierSequence = next;
            }
            public void NoteCommandsEnded() { NoteFrontier(EvidenceStream, 0); }

            public bool BudgetExhausted { get { return this.budgetExhausted; } }
            public bool CustodyOwed { get { return this.custodyOwed; } }
            public RecordReadStatus CommandsStatus { get { return this.commandsStatus; } }
            public RecordFault CommandsFault { get { return this.commandsFault; } }
            public RecordReadStatus EvidenceStatus { get { return this.evidenceStatus; } }
            public RecordFault EvidenceFault { get { return this.evidenceFault; } }
            public RecordReadStatus Stopped { get { return this.stopped; } }
            public RecordFault StopFault { get { return this.stopFault; } }
            public bool Continues { get { return !this.budgetExhausted && !this.custodyOwed && this.stopped == RecordReadStatus.Read; } }

            public void NoteCustodyOwed() { this.custodyOwed = true; }

            //◆ Invariant:    Replay is bounded by source page size and the original cut. Only newly scanned ground
            //◆               spends the page allowance.
            public bool OfferBudget(out int facts, out long bytes)
            {
                facts = this.sourcePageFacts;
                bytes = this.remainingBytes < this.sourcePageBytes ? this.remainingBytes : this.sourcePageBytes;
                if (bytes <= 0)
                {
                    facts = 0;
                    bytes = 0;
                    this.budgetExhausted = true;
                    return false;
                }
                return true;
            }
            //◆ BoundInference:
            //◆   From:       The allowance charged to an ask.
            //◆   Warrants:   It reserves the bytes that may be returned.
            //◆   LeavesOpen: How many bytes the read actually returned.
            public void ChargeBudget(long bytes) { this.remainingBytes = this.remainingBytes - bytes; }

            public void StopCommands(RecordReadStatus status, RecordFault fault)
            {
                this.commandsStatus = status;
                this.commandsFault = fault;
                Stop(status, fault);
            }
            public void StopEvidence(RecordReadStatus status, RecordFault fault)
            {
                this.evidenceStatus = status;
                this.evidenceFault = fault;
                Stop(status, fault);
            }
            public void NoteEvidenceAbsent()
            {
                this.evidenceStatus = RecordReadStatus.Absent;
                this.evidenceFault = RecordFault.Missing;
            }
            public void NoteEvidenceUnread()
            {
                this.evidenceStatus = RecordReadStatus.Unavailable;
                this.evidenceFault = RecordFault.Unestablished;
            }
            private void Stop(RecordReadStatus status, RecordFault fault)
            {
                if (this.stopped != RecordReadStatus.Read) return;
                this.stopped = status;
                this.stopFault = fault;
            }
        }

        //◆ Invariant:    Admit before materialization so pages respect the row bound and each within-fact position can
        //◆               resume without repetition or loss.
        private sealed class Page
        {
            private readonly List<TimelineEntry> timeline = new List<TimelineEntry>();
            private readonly List<IndexEntry> index = new List<IndexEntry>();
            private readonly List<JobEntry> jobs = new List<JobEntry>();
            private readonly List<TriggerFact> triggers = new List<TriggerFact>();
            private readonly List<GapFact> gaps = new List<GapFact>();
            private readonly Dictionary<string, int> jobSlots = new Dictionary<string, int>();
            private readonly long maximumFolded;
            private readonly long maximumRows;
            private readonly int sourcePageFacts;
            private readonly long sourcePageBytes;
            private long remainingBytes;
            private long folded;
            private long rows;
            private long unknownExcluded;
            private long cursorSequence;
            private long cursorOrdinal;
            private int cursorStream;
            private bool overflowed;
            private bool truncated;
            private bool custodyOwed;
            private bool commandsFolded;
            private bool evidenceFolded;
            private bool triggerUnclassified;
            private bool callerByteBound;
            private RecordReadStatus stopped;
            private RecordFault stopFault;

            public Page(long maximumFolded, long maximumRows, long maximumBytes, int sourcePageFacts, long sourcePageBytes)
            {
                this.maximumFolded = maximumFolded;
                this.maximumRows = maximumRows;
                this.remainingBytes = maximumBytes;
                this.sourcePageFacts = sourcePageFacts;
                this.sourcePageBytes = sourcePageBytes;
                this.stopped = RecordReadStatus.Read;
                this.stopFault = RecordFault.None;
            }
            public bool Overflowed { get { return this.overflowed; } }
            public bool Truncated { get { return this.truncated; } }
            public bool CustodyOwed { get { return this.custodyOwed; } }
            public bool CommandsFolded { get { return this.commandsFolded; } }
            public bool EvidenceFolded { get { return this.evidenceFolded; } }
            public bool TriggerUnclassified { get { return this.triggerUnclassified; } }
            public bool CallerByteBound { get { return this.callerByteBound; } }
            public bool Full { get { return this.rows >= this.maximumRows; } }
            public bool HasRows { get { return this.rows > 0; } }
            public long UnknownExcluded { get { return this.unknownExcluded; } }
            public int CursorStream { get { return this.cursorStream; } }
            public long CursorSequence { get { return this.cursorSequence; } }
            public long CursorOrdinal { get { return this.cursorOrdinal; } }
            public RecordReadStatus Stopped { get { return this.stopped; } }
            public RecordFault StopFault { get { return this.stopFault; } }

            public void NoteCustodyOwed() { this.custodyOwed = true; }
            public void NoteCommandsFolded() { this.commandsFolded = true; }
            public void NoteEvidenceFolded() { this.evidenceFolded = true; }
            public void NoteUnclassifiedTrigger() { this.triggerUnclassified = true; }
            public void NoteUnknown() { this.unknownExcluded = this.unknownExcluded + 1; }
            public void Truncate(int stream, long sequence, long ordinal)
            {
                this.truncated = true;
                this.cursorStream = stream;
                this.cursorSequence = sequence;
                this.cursorOrdinal = ordinal;
            }
            public void Stop(RecordReadStatus status, RecordFault fault)
            {
                if (this.stopped != RecordReadStatus.Read) return;
                this.stopped = status;
                this.stopFault = fault;
            }
            //◆ Invariant:    Asking does not debit the allowance. The first fact at or after resume charges that ask
            //◆               once. Earlier replay uses bounded source pages under the original cut without charge.
            public bool OfferBudget(out int facts, out long bytes)
            {
                facts = this.sourcePageFacts;
                bytes = this.remainingBytes < this.sourcePageBytes ? this.remainingBytes : this.sourcePageBytes;
                if (bytes <= 0)
                {
                    facts = 0;
                    bytes = 0;
                    return false;
                }
                return true;
            }
            public void ChargeBudget(long bytes)
            {
                this.remainingBytes = this.remainingBytes - bytes;
            }
            public void NoteCallerByteBound() { this.callerByteBound = true; }
            //◆ Invariant:    Charge excluded candidates against the fold. A full page or fold records the refused
            //◆               item's exact position for continuation.
            public bool Admits(int stream, long sequence, long ordinal)
            {
                if (this.Full) { this.Truncate(stream, sequence, ordinal); return false; }
                this.folded = this.folded + 1;
                if (this.folded > this.maximumFolded)
                {
                    this.overflowed = true;
                    this.Truncate(stream, sequence, ordinal);
                    return false;
                }
                return true;
            }
            public void AddTimeline(TimelineEntry entry) { this.timeline.Add(entry); this.rows = this.rows + 1; }
            public void AddIndex(IndexEntry entry) { this.index.Add(entry); this.rows = this.rows + 1; }
            public void AddTrigger(TriggerFact entry) { this.triggers.Add(entry); this.rows = this.rows + 1; }
            public void AddGap(GapFact entry) { this.gaps.Add(entry); this.rows = this.rows + 1; }
            //◆ Invariant:    Progress without a job in the page's own span leaves that job unknown.
            public bool AddJob(int stream, long sequence, string jobId, VideoJob job, JobProgress progress)
            {
                int slot;
                if (!string.IsNullOrEmpty(jobId) && this.jobSlots.TryGetValue(jobId, out slot))
                {
                    JobEntry held = this.jobs[slot];
                    this.jobs[slot] = new JobEntry(job == null ? held.Job : job, progress == null ? held.Progress : progress);
                    return true;
                }
                if (!this.Admits(stream, sequence, 0)) return false;
                this.jobs.Add(new JobEntry(job, progress));
                this.rows = this.rows + 1;
                if (!string.IsNullOrEmpty(jobId)) this.jobSlots[jobId] = this.jobs.Count - 1;
                return true;
            }
            public ImmutableArray<TimelineEntry> Timeline() { return ImmutableArray.Create(this.timeline.ToArray()); }
            public ImmutableArray<IndexEntry> Index() { return ImmutableArray.Create(this.index.ToArray()); }
            public ImmutableArray<JobEntry> Jobs() { return ImmutableArray.Create(this.jobs.ToArray()); }
            public ImmutableArray<TriggerFact> Triggers() { return ImmutableArray.Create(this.triggers.ToArray()); }
            public ImmutableArray<GapFact> Gaps() { return ImmutableArray.Create(this.gaps.ToArray()); }
        }
    }
}
