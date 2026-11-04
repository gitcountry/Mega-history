//◆ Project bounded views from one selected fact-prefix pair.
//◆ Best-known arts: sequential folds; least authority; immutable selection.
//◇ Minimal sufficiency: no bundle store, history copies, generic uses or genesis scan for every returned row.
using System;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReviewRetrieval : IReviewRead, IReviewRetirement
    {
        //◆ The two read streams, as a continuation names them. The Evidence fold always starts at sequence zero,
        //◆ which is inclusive, so a continuation that reaches Evidence never skips its first fact.
        private const int CommandsStream = 0;
        private const int EvidenceStream = 1;
        //◆ A continuation names its own view, so a rows position can never bind to a failure-items or series read.
        private const int RowsView = 0;
        private const int FailuresView = 1;
        private const int SeriesView = 2;
        //◆ An artifact lookup returns no page and mints no continuation, so its fold names no paging view at all.
        private const int NoPagedView = -1;
        //◆ FORMAT-JSON-V2: the overview carries the first bounded failure page of at most twenty rows, and its own
        //◆ total and continuation disclose the rest; a full page never means the complete case.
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
            //◆ The owed overview read needs the injected pure assessments, so a missing port is refused at
            //◆ construction rather than discovered by one operation.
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
            //◆ A negative offset or a nonpositive byte bound is refused before anything is admitted or allocated,
            //◆ and both travel as the Int64 the request states: no narrowing cast and no second coordinate space.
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
        //◆ Retirement is owned cleanup. Admission closes first, so no further read can start; then every retained
        //◆ handle is asked again outside the admission owner's critical section; then the payload owner. Retired
        //◆ requires admission closed and that actual custody joined, and the number of handles is bounded by the
        //◆ admitted slots. The cut travels to each collaborator, but an owned reader close deliberately runs after a
        //◆ lapsed cut and answers only Retired or Owed, so this loop obtains no deadline of its own; native
        //◆ completion may still stall under the accepted platform limit.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            this.admission.CloseAdmission();
            RecordFault owedFault = RecordFault.None;
            //◆ Backwards, so releasing a drained handle cannot skip one still to be asked. Every retained handle is
            //◆ asked on every retirement: none is left unasked because an earlier one was still owed.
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
            //◆ The payload owner answers under its own law; anything short of a joined custody here is owed.
            if (payload.Status != ReaderCloseStatus.Retired && payload.Status != ReaderCloseStatus.Owed) return payload;
            return new ReaderCloseAnswer(ReaderCloseStatus.Owed, owedFault == RecordFault.None ? payload.Fault : owedFault);
        }

        private ReviewSlice Read(ReadReviewRequest request, CancellationToken cancellation)
        {
            if (this.limits.MaximumFoldEntries <= 0 || this.limits.MaximumPageItems <= 0
                || this.limits.MaximumPageBytes <= 0 || this.limits.SourcePageFacts <= 0 || this.limits.SourcePageBytes <= 0)
                return Empty(ReviewStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive", null, request.Filter);
            SourceRead sources = this.record.ReadSources(this.readRoot, request.Binding, request.Cut, cancellation);
            if (sources == null)
                return Empty(ReviewStatus.Unavailable, ReviewFault.Unknown,
                    "the record returned no source answer", null, request.Filter);
            ReviewSource source = Selected(sources);
            //◆ Damage reported beside a readable Commands prefix keeps the Commands rows: it is reported as the
            //◆ fold's stop reason below, never as an empty healthy Evidence source.
            bool commandsUsable = source.Commands != null
                && (sources.Status == RecordReadStatus.Read || sources.Status == RecordReadStatus.Incomplete
                    || sources.Status == RecordReadStatus.Unavailable);
            if (!commandsUsable)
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
                //◆ Commands ended exactly as the page filled: name the head of Evidence rather than open a reader
                //◆ only to discover the first sequence it would refuse to fold.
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
                //◆ pending/pendingOrdinal is the first item not yet examined, so exhausting the byte budget, the cut
                //◆ or the caller's patience names a position that never re-delivers an item. progress is the
                //◆ reader's own forward position, which a continuation's resume point must not be mistaken for.
                long pending = resume;
                long pendingOrdinal = resumeOrdinal;
                long progress = -1;
                //◆ The frozen soft-failure allowance a command classification needs, taken from the Activation row
                //◆ this same forward pass already delivers. One local immutable reference per read: no cache, and no
                //◆ second activation read merely because a continuation skipped that row's output.
                //◆ Trap: this holds only because every page walks the prefix from genesis. A resume-seek primitive
                //◆ that skipped that walk must still establish the actual frozen Activation for the page, or every
                //◆ ContinuationPermitted failure after the first page silently loses its class.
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
                    //◆ The Commands source was actually read, so the timeline is established for the examined span
                    //◆ rather than unknown.
                    if (next.Status == RecordReadStatus.End) { page.NoteCommandsFolded(); return; }
                    if (next.Status != RecordReadStatus.Read)
                    {
                        //◆ A source page that could not fit one fact. A reduced remainder is this page's own byte
                        //◆ allowance running out: after actual progress the rows stand and the cursor advances
                        //◆ strictly past them, and with no progress the caller's bound is itself below one fact. A
                        //◆ full configured page that cannot hold one fact is the configured page's own no-fit.
                        if (next.Fault == RecordFault.Capacity && bytes < this.limits.SourcePageBytes)
                        {
                            if (page.HasRows) { page.Truncate(CommandsStream, pending, pendingOrdinal); return; }
                            page.NoteCallerByteBound();
                        }
                        page.Stop(next.Status, next.Fault);
                        //◆ A cut that ended or a withdrawal over an established prefix loses no resume position:
                        //◆ the rows already folded keep their exact continuation for a fresh budget.
                        if (page.HasRows && (next.Status == RecordReadStatus.Expired || next.Status == RecordReadStatus.Cancelled))
                            page.Truncate(CommandsStream, pending, pendingOrdinal);
                        return;
                    }
                    if (next.Facts.IsDefaultOrEmpty)
                    {
                        //◆ Only End ends a stream. A read page carrying no facts is an unestablished answer, so it
                        //◆ is charged into nothing and never reported as a complete read.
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
                        //◆ Captured before the output skip and before the sequence filter: the frozen settings are a
                        //◆ source fact this classification needs, not a row this page returns.
                        if (fact.Kind == CommandFactKind.Activation && fact.Activation != null && fact.Activation.Settings != null)
                        {
                            frozenMaximum = fact.Activation.Settings.SoftFailureMaximum;
                            frozenKnown = true;
                        }
                        if (fact.Sequence < resume) continue;
                        //◆ This ask reached new ground, so this is where it is charged.
                        if (!delivered) { delivered = true; page.ChargeBudget(bytes); }
                        if (!Within(request.Filter, fact.Sequence)) continue;
                        if (!Project(fact, request.Filter, page, fact.Sequence == resume ? resumeOrdinal : 0, frozenMaximum, frozenKnown)) return;
                    }
                    //◆ A reader that does not move forward is refused rather than folded again.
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
                        //◆ The handle itself is retained, not a count: retirement must be able to ask this exact
                        //◆ reader again when its native tail ends.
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

        //◆ FORMAT-JSON-V2: Final selects the accepted Finalized row's exact Commands prefix and that row's fixed
        //◆ Evidence prefix; a live view labels itself nonfinal over one actual observed pair.
        //◆ The finalized selection also carries the record's own current Commands prefix as its operational bound,
        //◆  because the operational tail the record appends after that boundary -- the publication reports this
        //◆  execution exists to produce -- lies past it and is otherwise unreachable to every reader. The stable
        //◆  pair above is unchanged by this, so no returned row, continuation or source check moves.
        //◆ A nonfinal view already binds the current prefix, so it states no separate operational bound.
        private static ReviewSource Selected(SourceRead sources)
        {
            FinalizedFact finalized = sources.Finalized;
            if (finalized != null && sources.FinalizedCommands != null)
                return new ReviewSource(sources.FinalizedCommands, finalized.Evidence, true, sources.Commands);
            return new ReviewSource(sources.Commands, sources.Evidence, false);
        }

        //◆ A nonpositive bound is no bound: a default filter selects the whole fixed prefix.
        private static bool Within(ReviewFilter filter, long sequence)
        {
            if (filter.FromSequence > 0 && sequence < filter.FromSequence) return false;
            return !(filter.ToSequence > 0 && sequence > filter.ToSequence);
        }

        //◆ No second reader is opened while the previous close is unobserved, the fold overflowed, the page already
        //◆ names its continuation or the source already stopped it.
        private static bool Continues(Page page)
        {
            return !page.Overflowed && !page.Truncated && !page.CustodyOwed && page.Stopped == RecordReadStatus.Read;
        }

        private static bool IsTimelineKind(CommandFactKind kind)
        {
            return kind == CommandFactKind.Admission || kind == CommandFactKind.Issuance || kind == CommandFactKind.Result
                || kind == CommandFactKind.Uncertainty || kind == CommandFactKind.Lifecycle;
        }

        //◆ Timeline keeps the command aggregate and the original lifecycle and unassigned-diagnostic rows exactly as
        //◆ the record returned them; the source and overview facts of the same stream are not timeline rows. One
        //◆ command row can also qualify as one derived trigger, and each of those is admitted on its own ordinal, so
        //◆ a page of one item delivers the timeline row and the next page the trigger.
        private static bool Project(RecordedCommand fact, ReviewFilter filter, Page page, long from, int frozenMaximum, bool frozenKnown)
        {
            //◆ A gaps-only selection asks for the Gaps group alone, in both streams.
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

        //◆ Only a Result row with an actual Failed or WaitExpired conclusion qualifies, and its class comes from the
        //◆ recorded effective classification: Blocking blocks, and ContinuationPermitted is compared against the
        //◆ frozen soft-failure maximum. Neutral and an unrecorded classification are never guessed, and a missing
        //◆ frozen maximum yields no trigger and no default allowance: it is disclosed instead.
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

        //◆ A recorded deadline is the execution timeout. A boundary observation is an original loss only when its
        //◆ explicit boundary and observation both confirm one and no own-closure context is recorded; an own
        //◆ closure, an unknown, ambiguous or identity-only observation, and an encoder or shared-worker exit are
        //◆ each not a confirmed source loss. Cleanup, normal end, intervention and ended live ownership are
        //◆ timeline facts, not original losses, and nothing is inferred from the order of timestamps.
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

        //◆ Origin comes from IRecordCapture.RecordGap's caller obligation: a recorded Gap is one actual observed
        //◆ source or evidence-loss observation, appended once. Derived per-window shortage lives in
        //◆ WindowFact.Missing and unmet required coverage in the readiness assessment; neither is a source here.
        //◆ Unknown and Withdrawn establish no original degradation, and origin is never read off Kind alone.
        private static TriggerClass? GapTriggerClass(GapFact gap)
        {
            if (gap.Kind != GapKind.Missing && gap.Kind != GapKind.Unavailable && gap.Kind != GapKind.Truncated) return null;
            return TriggerClass.EvidenceDegradation;
        }

        //◆ Only a known unfulfillable processing standing is an evidence-processing loss. Pending and Processing are
        //◆ deferrals, Completed is none, and a worker exit on its own is ordinary shutdown.
        private static TriggerClass? JobTriggerClass(JobProgress progress)
        {
            if (progress.Standing != JobStanding.Irrecoverable) return null;
            return TriggerClass.EvidenceDegradation;
        }

        //◆ The derived view of a qualifying command row. Its identity is the source coordinate; the recorded
        //◆ CommandReference, Lifecycle identity and actual observation time are preserved exactly, a missing
        //◆ observation stays null rather than borrowing the admission's own start time, and every relation this row
        //◆ does not record stays unestablished.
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
            //◆ The three kinds that can carry more than one item are routed before the single-item skip, so a
            //◆ continuation can resume inside one of them.
            if (fact.Kind == EvidenceFactKind.Window) return ProjectWindow(fact.Window, fact.Sequence, filter, page, from);
            if (fact.Kind == EvidenceFactKind.Gap) return ProjectGap(fact.Gap, fact.Sequence, filter, page, from);
            if (fact.Kind == EvidenceFactKind.JobProgress) return ProjectJobProgress(fact.JobProgress, fact.Sequence, filter, page, from);
            if (filter.GapsOnly || from > 0) return true;
            if (fact.Kind == EvidenceFactKind.Still) return ProjectStill(fact.Still, fact.Sequence, filter, page);
            if (fact.Kind == EvidenceFactKind.QualifiedArtifact) return ProjectArtifact(fact.Artifact, fact.Sequence, filter, page);
            if (fact.Kind == EvidenceFactKind.Job)
                return fact.Job == null || page.AddJob(EvidenceStream, fact.Sequence, fact.Job.JobId, fact.Job, null);
            //◆ Moved here from the retired Commands kind: an original session diagnostics row is one timeline
            //◆  item, keyed by its own Evidence sequence, never a Commands one.
            if (fact.Kind == EvidenceFactKind.SessionDiagnostics)
                return ProjectSessionDiagnostics(fact.SessionDiagnostics, fact.Sequence, filter, page);
            return true;
        }

        //◆ A session diagnostics row's own single timeline item, admitted on the Evidence stream's own ordinal
        //◆  zero: the row carries no window, no trigger and no second addressable member.
        private static bool ProjectSessionDiagnostics(UnassignedDiagnostics diagnostics, long sequence,
            ReviewFilter filter, Page page)
        {
            if (diagnostics == null) return true;
            if (!page.Admits(EvidenceStream, sequence, 0)) return false;
            KeepEvidenceTimeline(diagnostics, sequence, filter, page);
            return true;
        }

        //◆ The gap row, then its derived degradation trigger on its own ordinal. Gap.Identity and a recorded
        //◆ WindowId are preserved as the explicit recorded keys they are; nothing else is linked.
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

        //◆ A window's own frames are the promised unqualified raw-input metadata of the evidence index, never an
        //◆ authority to fetch bytes. Each frame is one addressable item of this fact, so a window wider than the
        //◆ page spans continuations and only the frames this page admits are ever materialized. The recorded
        //◆ WindowId is a window link only, not a trigger identity, and WindowFact.Missing is a derived shortage, so
        //◆ no window fact yields a trigger row.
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

        //◆ An admitted still's recorded frame is raw metadata: its accepted bytes arrive as their own qualified
        //◆ artifact fact, never as a fallback from this row. Its window, job and trigger links stay unestablished:
        //◆ one forward fold has not read them, and not having read a link is not a recorded absence of one.
        private static bool ProjectStill(StillFact still, long sequence, ReviewFilter filter, Page page)
        {
            if (still == null) return true;
            if (!page.Admits(EvidenceStream, sequence, 0)) return false;
            Keep(new IndexEntry(ArtifactRole.AdmittedStill, still.StillId, null, still.Frame, ArtifactAvailability.Unqualified,
                Attribution(still.Command), default(ImmutableArray<string>), default(ImmutableArray<string>),
                default(ImmutableArray<string>)), filter, page);
            return true;
        }

        //◆ The recorded JobId is the artifact's own fact: present it names an encoded video output, absent it is an
        //◆ accepted still. Availability stays Unknown because a rows read never stats or fetches a payload. JobIds
        //◆ is read straight off this fact, so an empty one is the record's own absence of a job, not an unread link.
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

        //◆ A gap row carries one recorded window member, so only that dimension applies to it: the recorded id is
        //◆ compared, a different recorded id is a known nonmatch excluded uncounted, and no recorded id at all is an
        //◆ unknown applicable member, excluded and counted. Every other dimension leaves this group as context.
        private static void KeepGap(GapFact gap, ReviewFilter filter, Page page)
        {
            if (filter.WindowIds.IsDefaultOrEmpty) { page.AddGap(gap); return; }
            if (gap.WindowId == null) { page.NoteUnknown(); return; }
            if (ReviewSelection.Selects(filter.WindowIds, gap.WindowId)) page.AddGap(gap);
        }

        //◆ A timeline row carries its own recorded session, so only that dimension applies to it, under the same
        //◆ three-way rule. Nothing is borrowed from another row or from the order of timestamps.
        private static void KeepTimeline(RecordedCommand fact, ReviewFilter filter, Page page)
        {
            TimelineEntry entry = new TimelineEntry(fact.Sequence, RecordStream.Commands, fact.Command,
                fact.Lifecycle, fact.Terminal, null);
            if (filter.SessionIds.IsDefaultOrEmpty) { page.AddTimeline(entry); return; }
            ObservedSession session = OwnSession(fact);
            if (session == null || string.IsNullOrEmpty(session.SessionId)) { page.NoteUnknown(); return; }
            if (ReviewSelection.Selects(filter.SessionIds, session.SessionId)) page.AddTimeline(entry);
        }

        //◆ The Evidence-stream counterpart: a session diagnostics row's own timeline entry, under the exact same
        //◆  session rule, keyed by its own Evidence sequence rather than a Commands one.
        private static void KeepEvidenceTimeline(UnassignedDiagnostics diagnostics, long sequence,
            ReviewFilter filter, Page page)
        {
            TimelineEntry entry = new TimelineEntry(sequence, RecordStream.Evidence, null, null, null, diagnostics);
            if (filter.SessionIds.IsDefaultOrEmpty) { page.AddTimeline(entry); return; }
            ObservedSession session = diagnostics.Session;
            if (session == null || string.IsNullOrEmpty(session.SessionId)) { page.NoteUnknown(); return; }
            if (ReviewSelection.Selects(filter.SessionIds, session.SessionId)) page.AddTimeline(entry);
        }

        //◆ The session this row itself recorded, by its kind: a lifecycle row's own session, otherwise the
        //◆ command's own result observations. A session diagnostics row's own session is read directly by
        //◆ KeepEvidenceTimeline, since that family now lives on the Evidence stream, never here.
        private static ObservedSession OwnSession(RecordedCommand fact)
        {
            if (fact.Kind == CommandFactKind.Lifecycle)
                return fact.Lifecycle == null ? null : fact.Lifecycle.Session;
            return fact.Command == null || fact.Command.Observations == null ? null : fact.Command.Observations.Session;
        }

        //◆ Empty is an established absence of command attribution; a null reference is unknown attribution and stays
        //◆ an uninitialised array.
        private static ImmutableArray<CommandReference> Attribution(CommandReference command)
        {
            return command == null ? default(ImmutableArray<CommandReference>) : ImmutableArray.Create(command);
        }

        //◆ Every group this read did not establish is left uninitialised and named in the reason; an unestablished
        //◆ group is never an empty one, and a known absent source is never an unread one.
        private const string UnreadCommands = "the Commands source was not read here, so the timeline group is unestablished";
        //◆ Timeline is no longer named here: Evidence alone failing to fold never withholds a Commands-sourced
        //◆  timeline row this page actually read, so this text covers only the groups evidenceKnown alone gates.
        private const string UnreadEvidence = "the Evidence source exists but was not read here, so the index, job and gap groups are unestablished";
        private const string UnclassifiedTrigger = "a continuation-permitted failure was reached with no frozen soft-failure maximum recorded, so its trigger class stays unknown: no allowance is assumed";
        private const string NoRows = "the retained metadata fold passed the configured maximum: no partial rows are returned, and the continuation names the exact item that could not be charged";
        private const string SourceNoFit = "a bound source page could not fit one fact in the configured source page: no partial rows are returned, and no continuation is handed back because the same configured page would refuse the same fact";
        private const string CallerNoFit = "this read's own byte bound is below one recorded fact of the bound source: no partial rows are returned, and no continuation is handed back because a larger bound, not a later position, is what this read needs";

        private static ReviewSlice Build(ReviewSource source, ReviewFilter filter, Page page)
        {
            //◆ A bound source page that exhausted its own capacity is capacity exhaustion too, so it answers like
            //◆ the fold's own: no usable partial rows. It differs in one way only, and that way matters: the same
            //◆ configured source page would refuse the same fact again, so there is no safe position to hand back.
            bool sourceCapacity = !page.Overflowed && page.StopFault == RecordFault.Capacity;
            bool nothingEstablished = page.Overflowed || sourceCapacity;
            bool evidenceKnown = !nothingEstablished && (source.Evidence == null || page.EvidenceFolded);
            //◆ Triggers derive from both streams, so the group holds what the streams this page actually read
            //◆ yielded; the unread-source lines above say which stream's triggers are not in it.
            bool triggersKnown = !nothingEstablished && (page.CommandsFolded || page.EvidenceFolded);
            //◆ Timeline now derives from both streams too, exactly like Triggers: Commands supplies admission/
            //◆  issuance/result/uncertainty/lifecycle rows and Evidence supplies session diagnostics rows, and
            //◆  either stream's own completed fold already means page.Timeline() holds only rows that stream
            //◆  genuinely established. Requiring BOTH folds complete before returning ANY of them would discard
            //◆  rows this exact page actually read: a resumed page that folds only Evidence, with Commands
            //◆  already delivered on an earlier page, must still return its own genuinely-folded Evidence rows.
            //◆  What the whole PAIR establishes stays a separate question, answered by status/reason below, never
            //◆  by withholding rows one stream actually produced.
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
            //◆ The fold's own capacity exhaustion returns no rows but does return where to resume, so a fold budget
            //◆ smaller than one fact's items can never make a position permanently unreadable. A source page that
            //◆ cannot fit one fact gets no continuation at all: handing one back would promise progress the same
            //◆ configured page cannot make.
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

        //◆ No source was folded, so no group is established and there is nothing to continue from.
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

        //◆ Whether every configured bound this unit reads by is a usable positive one.
        private bool PositiveLimits()
        {
            return this.limits.MaximumFoldEntries > 0 && this.limits.MaximumPageItems > 0
                && this.limits.MaximumPageBytes > 0 && this.limits.SourcePageFacts > 0
                && this.limits.SourcePageBytes > 0;
        }

        //◆ Damage reported beside a readable Commands prefix keeps what Commands holds; the fold's own stop reason
        //◆ and the sources-complete input carry that damage into the assessment.
        private static bool CommandsUsable(SourceRead sources, ReviewSource source)
        {
            return source.Commands != null
                && (sources.Status == RecordReadStatus.Read || sources.Status == RecordReadStatus.Incomplete
                    || sources.Status == RecordReadStatus.Unavailable);
        }

        //◆ Whether the whole fixed pair was actually read: true only for an undamaged source read, false for one
        //◆ this read saw damaged, and unknown when its own standing is not one of those.
        private static bool? SourcesComplete(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Read) return true;
            if (status == RecordReadStatus.Incomplete || status == RecordReadStatus.Unavailable
                || status == RecordReadStatus.Changed) return false;
            return null;
        }

        //◆ One bounded fold over the two fixed prefixes, retaining one entry per recorded entity and counting the
        //◆ rest in constant space. The whole pair is read once under the caller's own cut: no page is replayed, no
        //◆ row read is called in a loop and no history is rebuilt, so this is the only pass an overview costs.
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
            //◆ An overview derives a real assessment, so it retains the bounded per-entity facts that assessment
            //◆ reads, charged against the entry budget. It resumes at the beginning, so it replays no prefix.
            OverviewFold fold = new OverviewFold(this.limits.MaximumFoldEntries, true, page, FailuresView, null,
                CommandsStream, 0);
            Sweep sweep = new Sweep(this.limits.MaximumPageBytes, this.limits.SourcePageFacts,
                this.limits.SourcePageBytes, CommandsStream, 0);
            SweepSource(source, sources, request.Cut, fold, sweep, cancellation);

            //◆ Capacity exhaustion answers Unavailable with nothing established: a partial fold cannot carry a
            //◆ truthful total or a truthful coverage assessment, so none is offered.
            if (fold.Overflowed)
                return NoOverview(ReviewStatus.Unavailable, ReviewFault.Capacity,
                    "the retained per-entity metadata passed the configured maximum; no overview is returned",
                    source, null);
            //◆ Either capacity end leaves the fold short of the pair's end, so no count it holds is the source's
            //◆ own total and no coverage it assessed is the execution's. Neither is offered as a partial one.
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
            ReviewFailureItemsPage failures = new ReviewFailureItemsPage(ReviewStatus.Found, ReviewFault.None, null,
                source, fold.FailureTotal, fold.FailurePage(),
                fold.HasAfter ? ReviewSelection.EncodeAfter(FailuresView, source, null, fold.AfterStream,
                    fold.AfterSequence, 0) : null);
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
            return new ReviewAnswer(status, fault, reason, readiness, overview, failures, source.Final);
        }

        //◆ Read both fixed prefixes once, Commands then Evidence, each through its own reader whose close is
        //◆ observed, with one bounded source page held at a time and never two readers open at once.
        private void SweepSource(ReviewSource source, SourceRead sources, MonotonicCut cut, OverviewFold fold,
            Sweep sweep, CancellationToken cancellation)
        {
            SweepCommands(source, cut, fold, sweep, cancellation);
            //◆ An absent Evidence prefix is a recorded absence and needs no reader; one this fold never reached is
            //◆ unread. Neither is reported as a stream that was read, which is what readiness is told.
            if (source.Evidence == null) { sweep.NoteEvidenceAbsent(); return; }
            if (!sweep.Continues || fold.Overflowed) { sweep.NoteEvidenceUnread(); return; }
            //◆ Damage the source read already reported is this fold's own stop reason for Evidence.
            if (sources.Status != RecordReadStatus.Read)
            {
                sweep.StopEvidence(sources.Status, sources.Fault);
                return;
            }
            SweepEvidence(source, cut, fold, sweep, cancellation);
        }

        //◆ This one fold walks to the operational bound when the selection states one, so the operational tail a
        //◆  finalized record exists to produce is actually reached instead of ending at the stable boundary. It is
        //◆  the same single walk, widened by that tail alone -- never a second traversal of the history.
        //◇ Nothing the tail can hold contaminates a fixed claim, by the record's own closure gate: after a closed
        //◇  recording only Handoff, Finalized and Publication are appendable, and a second differing Finalized is
        //◇  refused, so the only rows past the boundary are the operational reports themselves. None of those is a
        //◇  timeline kind, so Gather returns before CountTimeline, NoteCommand, CountTrigger and NoteFailure: the
        //◇  timeline count, command coverage, trigger count and every failure item's own (stream, sequence)
        //◇  identity are structurally unreachable for them. Both writers pass no terminal on those rows, so no
        //◇  terminal is folded either, and the Evidence bound this sweep uses is untouched, so the series keeps
        //◇  its own identities and counts.
        //◇ What the wider bound can newly establish is those operational rows' own declared facts, which is more
        //◇  than the two reports themselves: a handoff states the capture closure it hands over and its own
        //◇  foreground cleanup, a finalization states its remaining cleanup, and the reports state publication
        //◇  standing. So handoff, capture closure, cleanup and both publication scopes can all become known
        //◇  here. Each is the operational fact its own row actually declares, which is exactly what a closed
        //◇  recording exists to produce; none is a timeline, failure or series fact, so the paragraph above
        //◇  holds unchanged for every fixed identity and count.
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
                        //◆ This ask reached new ground, so this is where it is charged. Every fact is still gathered:
                        //◆ a total counts the whole pair, while the page materializes only what follows the resume.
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

        //◆ One Commands row's own contribution: its retained entity, its category tally and any failure it records.
        //◆ The source and overview facts of this stream are singletons, held once each, not per-entity entries.
        //◆ A publication report is folded only when it names the exact stable finalized pair this read selected.
        //◆  The writer already refuses one that does not (RecordPublication compares the record's own
        //◆  FinalizedCommands), so on a sound record every accepted row passes this. It is checked here too
        //◆  because the row's own stated prefix is payload rather than something the frame walk authenticates,
        //◆  and this read now walks past the stable boundary to reach these rows: a report naming a foreign or
        //◆  stale prefix must never be folded into a Verified standing for THIS selection. A nonfinal selection
        //◆  has no finalized boundary of its own, so no publication report can belong to it.
        private static bool Gather(RecordedCommand fact, OverviewFold fold, int frozenMaximum, bool frozenKnown,
            ReviewSource selected)
        {
            if (fact.Terminal != null) fold.NoteTerminal(fact.Terminal);
            if (fact.Handoff != null) fold.NoteHandoff(fact.Handoff);
            if (fact.Finalized != null) fold.NoteFinalized(fact.Finalized);
            if (fact.Publication != null && selected != null && selected.Final
                && SamePrefix(fact.Publication.Commands, selected.Commands))
                fold.NotePublication(fact.Publication);
            if (!IsTimelineKind(fact.Kind)) return !fold.Overflowed;
            //◆ The same timeline kinds a rows read returns, so the count and the rows cannot disagree.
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

        //◆ Only the stages that actually conclude a command carry the caller's continuation and soft-failure count;
        //◆ an admitted or issued row records neither, so neither is reported as zero.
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

        //◆ A supported command failure the record itself concluded, timed by its own result observation or not at
        //◆ all. Derived coverage shortfalls are not failure items: they travel in the coverage assessment.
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

        //◆ One Evidence row's own contribution. A window retains one entry with its own frame counts, so a wide
        //◆ window costs one entry and its frames are counted in constant space.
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
                //◆ Settled, not merely observed: the record keys a progress row by one terminal slot per job, so a
                //◆ job cannot record both Irrecoverable and Completed and no later row can supersede this one.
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
                //◆ A gap against a required obligation is an observed shortfall of promised evidence; an optional
                //◆ one is recorded but is not a failure of this execution.
                if (gap.Obligation != null && gap.Obligation.Requirement == EvidenceRequirement.Required)
                    fold.NoteFailure(EvidenceStream, fact.Sequence, new FailureItem(gap.Command, null,
                        "required-evidence-gap", gap.Reason, gap.Observed));
                return true;
            }
            //◆ Charged against this row's own Evidence sequence; the compact coverage note carries that same
            //◆  sequence and the observer's own scalars, never the full diagnostics array.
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

        //◆ Frame counts are the window's own. No recorded missing extent is zero missing frames; recorded extents
        //◆ carry no frame count, so that count stays unknown rather than guessed from their span.
        private static WindowCoverage CoverageOf(WindowFact window)
        {
            long? missing = window.Missing.IsDefault ? (long?)null : window.Missing.Length == 0 ? (long?)0 : null;
            bool? timing = window.From == null || window.To == null
                ? (bool?)null : window.From.SourceKnown && window.To.SourceKnown;
            //◆ The recorded cause reference travels verbatim: this read establishes no association the source
            //◆ did not record, and an omitted reference stays unestablished rather than becoming a match.
            return new WindowCoverage(window.WindowId, window.Command, window.Obligation,
                window.Frames.IsDefault ? (long?)null : window.Frames.Length, missing, timing,
                default(ImmutableArray<string>), window.LifecycleFactIdentity);
        }

        //◆ Readiness comes from the pure port over the facts this fold actually read, never from a verdict computed
        //◆ here. A fold that could not run supplies its source standing alone, which is what the port needs to
        //◆ report an unavailable reading rather than an absent execution.
        private Readiness Standing(SourceRead sources, ReviewSource source, OverviewFold fold, Sweep sweep)
        {
            RecordReadStatus commandsStatus = sweep == null ? sources.Status : sweep.CommandsStatus;
            RecordFault commandsFault = sweep == null ? sources.Fault : sweep.CommandsFault;
            RecordReadStatus evidenceStatus = sweep == null ? sources.Status : sweep.EvidenceStatus;
            RecordFault evidenceFault = sweep == null ? sources.Fault : sweep.EvidenceFault;
            //◆ The assessment reads its fact lists directly, so a missing array is a caller defect, not an unknown.
            //◆ A fold that could not run therefore supplies no facts and lets the unresolved policy and the
            //◆ sources-complete input carry the unknown, which is how that port already reports it.
            CompletenessFacts coverage = fold == null
                ? new CompletenessFacts(null, ImmutableArray.Create<CommandCoverage>(),
                    ImmutableArray.Create<LifecycleFact>(), ImmutableArray.Create<UnassignedDiagnosticCoverage>(),
                    ImmutableArray.Create<WindowCoverage>(), ImmutableArray.Create<StillFact>(),
                    ImmutableArray.Create<VideoJob>(), ImmutableArray.Create<JobProgress>(),
                    ImmutableArray.Create<QualifiedArtifact>(), ImmutableArray.Create<GapFact>(),
                    //◆ A fold that never ran read no activation, so the frozen allowance is unestablished, not a
                    //◆ guessed default.
                    null, null, SourcesComplete(sources.Status), ObservedEffect.Unknown, null, finalized: false)
                : fold.Coverage(SourcesComplete(sources.Status));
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
                //◆ The root this read was actually served from, so the readiness owner can tell a portable copy
                //◆ from the origin itself. It is this unit's own configured read root, not anything a caller of
                //◆ one operation states, and it is never compared with a folder name or a request field.
                this.readRoot));
        }

        //◆ The same one bounded fold, with the caller's own page window over the failure items it finds. The total
        //◆ is the whole fixed source's own count, so a later page still discloses how much remains. Reaching the
        //◆ resume position replays the discarded prefix one bounded source page at a time and spends none of this
        //◆ page's allowance, so a pair longer than one allowance still pages to its end.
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
            //◆ The caller's own selection must still be this exact source: a changed or replaced original never
            //◆ floats a failure page forward onto newer data.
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
            //◆ This answer is items, a total and a continuation. None of the three is derived from a retained
            //◆ entity, so this fold retains none and charges no entry: the per-row classification is the same
            //◆ shared path, and an overview's entry budget is not spent by a read that needs no coverage.
            OverviewFold fold = new OverviewFold(0, false, page, FailuresView, null, skipStream, skipSequence);
            Sweep sweep = new Sweep(bytes, this.limits.SourcePageFacts, this.limits.SourcePageBytes,
                skipStream, skipSequence);
            SweepSource(source, sources, request.Cut, fold, sweep, cancellation);

            //◆ A fold that did not reach the end of the pair cannot state a total, so the total is unknown rather
            //◆ than a count of what it happened to see.
            bool whole = !sweep.BudgetExhausted && sweep.Stopped == RecordReadStatus.Read && !sweep.CustodyOwed;
            //◆ A short call that reached no ground past its own resume position took no item and has no later
            //◆ address, so it offers no continuation: any it could name is this same prefix again. It decides
            //◆ that and nothing else; why the call was short is classified below from the actual source answer.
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

            //◆ Nothing taken and nowhere to go establishes no page at all, so none is offered as an empty one. A
            //◆ lapsed or cancelled cut keeps its own timing standing, as the overview already reports it; every
            //◆ other cause, an unjoined reader close and source damage included, keeps its own fault here.
            if (stalled)
                return NoFailures(
                    sweep.Stopped == RecordReadStatus.Expired || sweep.Stopped == RecordReadStatus.Cancelled
                        ? SourceStatus(sweep.Stopped) : ReviewStatus.Unavailable,
                    fault, reason + "; no item and no further position are offered", source);

            //◆ A full page names its own first untaken item. A page cut short names the next unscanned address
            //◆ instead, which is how a caller still advances past a prefix longer than one page allowance.
            string after = fold.HasAfter
                ? ReviewSelection.EncodeAfter(FailuresView, source, null, fold.AfterStream, fold.AfterSequence, 0)
                : whole ? null
                    : ReviewSelection.EncodeAfter(FailuresView, source, null, sweep.FrontierStream,
                        sweep.FrontierSequence, 0);
            return new ReviewFailureItemsPage(whole && !damaged ? ReviewStatus.Found : ReviewStatus.Partial, fault,
                reason, source, whole ? (long?)fold.FailureTotal : null, fold.FailurePage(), after);
        }

        //◆ The same one bounded fold and the same keyset law a failure page uses, over the recorded resource
        //◆ series and the observed gaps of the one fixed pair. Reaching the resume replays the discarded prefix
        //◆ one bounded source page at a time and spends none of this page's own allowance, so a long series pages
        //◆ to its end. Samples and gaps share one item bound and one position, in source order.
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

        //◆ One forward pass over the same fixed pair for the one artifact identity this read names, then the owned
        //◆ range read. The accepted record is the only authority for which bytes are this artifact's: nothing is
        //◆ requalified, no raw frame stands in, and this read writes nothing. A damaged or lapsed scan submits no
        //◆ native read at all, so no file is opened after the caller's cut was spent.
        private ReviewEvidenceAnswer Evidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        {
            if (!PositiveLimits())
                return NoEvidence(PayloadReadStatus.Refused, ReviewFault.Invalid,
                    "the configured review read limits are not positive");
            //◆ A raw video input frame is the producer's own scratch, never an accepted payload: it is visibly
            //◆ unqualified and no file is opened for it, so it can never stand in for missing footage.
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

            //◆ The whole pair is charged exactly as an overview charges it: this read replays no prefix, so every
            //◆ ask is its own new ground and a history past the page bound refuses rather than guessing.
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

            //◆ Absent is only the actual answer that a wholly readable pair recorded no such identity. Every
            //◆ damaged, lapsed or exhausted scan above answered its own cause, so no I/O failure arrives here as
            //◆ an absent or healthy empty artifact.
            QualifiedArtifact accepted = fold.FoundArtifact;
            if (accepted == null)
                return NoEvidence(PayloadReadStatus.Absent, ReviewFault.Missing,
                    "the bound source recorded no accepted artifact of that identity");
            if (string.IsNullOrEmpty(accepted.QualificationRule) || string.IsNullOrEmpty(accepted.RelativePath)
                || accepted.Content == null || string.IsNullOrEmpty(accepted.Content.Sha256))
                return NoEvidence(PayloadReadStatus.Unqualified, ReviewFault.None,
                    "that recorded artifact carries no admitted qualification rule, own path and content binding");
            //◆ The caller's own binding must be the one this source accepted for that artifact, by actual length
            //◆ and actual SHA-256. An artifact's SourceDigest binds the frames it was encoded from, and is never
            //◆ accepted here in place of the output's own content digest.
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
            //◆ Only what the owner actually established travels out: its own observed binding, its own whole-file
            //◆ knowledge and the caller's own offset. A null byte array stays unknown, never an established empty.
            return new ReviewEvidenceAnswer(read.Status, PayloadFault(read.Status),
                read.Bytes == null ? default(ImmutableArray<byte>) : ImmutableArray.Create(read.Bytes),
                read.Actual, request.Offset, read.WholeDigestMatched, null);
        }

        //◆ Exact accepted content identity: both the actual byte length and the actual digest, never one alone.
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

        //◆ An Unqualified or lapsed answer is a classification of what was found, not a fault of this read, so it
        //◆ carries none; only an actual loss or damage names one.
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

        //◆ Both prefixes of the caller's own selection must be the exact ones this read just bound.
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

        //◆ Nothing established is nothing offered: unknown item sets rather than established empty ones, and no
        //◆ continuation, so a caller can never read a refusal as an exhausted series or an empty artifact.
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

        //◆ One overview call's retained per-entity coverage, its constant-space tallies and its bounded failure
        //◆ page. One entry per distinct recorded identity, so repeating one entity's history cannot exhaust the
        //◆ entry budget while genuinely distinct entities still do. Per call on its caller's own thread, so it
        //◆ holds no lock and nothing survives the call.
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
            //◆ Which view's page this one fold is filling. One call serves exactly one view, so the page bound and
            //◆ the keyset position below are shared rather than duplicated per item kind.
            private readonly int pageView;
            //◆ One artifact identity an evidence read is looking for, matched in the same forward pass. Constant
            //◆ space and never a retained catalogue: only the one actually asked for is kept.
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

            //◆ The skip is the source address of the first failure item this call should hand back, so one fold
            //◆ serves both the overview's first page and any later failure page without a second read.
            //◆ A caller that retains no entity needs none of the nine collections and charges no entry; it still
            //◆ counts and pages failures through the very same per-row classification.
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
                //◆ Nothing recorded yet is unknown, never an observed absence of cleanup.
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

            //◆ A new identity charges one entry; one already held is replaced in place and charges nothing. An
            //◆ entity with no recorded identity is not retained at all.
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

            //◆ A job names the windows it covers, so that explicit recorded key is the only thing linking them.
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
                    //◆ Linking a job replaces the retained entry, so every field it already held -- the recorded
                    //◆ cause reference included -- is carried over rather than silently dropped to unestablished.
                    WindowCoverage held = this.windowList[window];
                    this.windowList[window] = new WindowCoverage(held.WindowId, held.Command, held.Obligation,
                        held.SelectedFrames, held.MissingFrames, held.TimingEstablished, WithJob(held.JobIds, job.JobId),
                        held.LifecycleFactIdentity);
                }
                return true;
            }

            //◆ Appended only when that job is not already named, so a repeated definition adds no duplicate link.
            private static ImmutableArray<string> WithJob(ImmutableArray<string> held, string jobId)
            {
                if (held.IsDefault) return ImmutableArray.Create(jobId);
                for (int i = 0; i < held.Length; i++) if (string.Equals(held[i], jobId)) return held;
                List<string> joined = new List<string>();
                for (int i = 0; i < held.Length; i++) joined.Add(held[i]);
                joined.Add(jobId);
                return ImmutableArray.Create(joined.ToArray());
            }

            //◆ The latest progress each job recorded, so a long progress history keeps one entry per job.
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

            //◆ Category tallies, each one counter whatever the history's length.
            public void CountTimeline() { this.timelineRows = this.timelineRows + 1; }
            public void CountIndex(long rows) { this.indexRows = this.indexRows + rows; }
            public void CountTrigger() { this.triggerRows = this.triggerRows + 1; }
            public void CountResourceSample() { this.resourceSamples = this.resourceSamples + 1; }

            //◆ Two regions, deliberately different. Every failure the scan classifies is counted, including the
            //◆ replayed prefix before the resume, which is why the total is the whole fixed source's own and a full
            //◆ page never means the complete case. Only addresses at or after the resume are materialized, bounded
            //◆ by this page's own item bound; the first one it could not take is its continuation.
            public void NoteFailure(int stream, long sequence, FailureItem item)
            {
                if (item == null) return;
                //◆ The total is the whole pair's whatever view is paging, because the overview reports it.
                this.failureTotal = this.failureTotal + 1;
                if (this.pageView != FailuresView) return;
                if (Skipped(stream, sequence)) return;
                if (this.failurePage.Count < this.maximumPage) { this.failurePage.Add(item); return; }
                NoteUntaken(stream, sequence);
            }

            //◆ The series page holds the two recorded kinds a series read returns, under one shared item bound and
            //◆ one shared keyset position, so a sample and a gap at the same address can never both be dropped or
            //◆ both be taken twice. The order within the page is source order, which is the order they were read.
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

            //◆ Only the one identity an evidence read actually asked for, retained once. A repeated append of the
            //◆ same identity replaces it, exactly as the record's own last-write-wins row key does.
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
            //◆ The record latches the first terminal; a later row carries that same latch at its own revision.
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
            //◆ The last fact per scope in record order; a configured copy never overwrites the local one.
            public void NotePublication(PublicationFact fact)
            {
                if (fact == null) return;
                if (fact.Scope == PublicationScope.Local) this.localPublication = fact;
                else this.configuredPublication = fact;
            }

            public CompletenessFacts Coverage(bool? sourcesComplete)
            {
                //◆ The actual recorded activation's own frozen setting, carried through unchanged; null when the
                //◆ activation or its settings were never read, never an invented default threshold.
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
                    this.cleanup, frozenSoftFailureMaximum, this.finalized != null);
            }

            //◆ A job whose latest recorded standing is still owed. An irrecoverable one is not pending: it is
            //◆ settled, and it is disclosed as a failure item instead.
            //◆ A completed evidence read establishes membership independently of the reader closing.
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
                            pending.Add(new PendingJob(job.JobId, JobStanding.Pending, "accepted; no progress recorded"));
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

        //◆ One call's byte budget, per-stream standing and reader custody for a whole-source fold. The per-stream
        //◆ standing is what readiness needs; the budget and custody are this Protocol's own native bookkeeping and
        //◆ deliberately stay out of the coverage owner.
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
                //◆ The frontier starts at the resume position, so only ground actually scanned beyond it can raise
                //◆ it, and a call that reached no new ground is visibly unable to continue.
                this.frontierStream = skipStream;
                this.frontierSequence = skipSequence;
                this.commandsStatus = RecordReadStatus.Read;
                this.evidenceStatus = RecordReadStatus.Read;
                this.stopped = RecordReadStatus.Read;
            }

            public int FrontierStream { get { return this.frontierStream; } }
            public long FrontierSequence { get { return this.frontierSequence; } }
            //◆ Whether this call scanned past its own resume position. False means no continuation it could offer
            //◆ would name later ground, so offering one would replay the same prefix forever.
            public bool Advanced
            {
                get
                {
                    return this.frontierStream > this.skipStream
                        || (this.frontierStream == this.skipStream && this.frontierSequence > this.skipSequence);
                }
            }

            //◆ Where new ground begins in one stream: the resume sequence in the stream the position names, the
            //◆ whole of a later stream, and none of an earlier one, which is replayed prefix in its entirety.
            public long Resume(int stream)
            {
                if (stream == this.skipStream) return this.skipSequence;
                return stream < this.skipStream ? long.MaxValue : 0;
            }

            //◆ The next unscanned address this call reached, raised only forwards. A reader reports it directly, so
            //◆ nothing is derived by arithmetic over the two streams.
            public void NoteFrontier(int stream, long next)
            {
                if (stream < this.frontierStream) return;
                if (stream == this.frontierStream && next <= this.frontierSequence) return;
                this.frontierStream = stream;
                this.frontierSequence = next;
            }
            //◆ Commands ending moves the frontier to the start of Evidence, so a budget spent exactly at the
            //◆ boundary still continues into the stream it never opened.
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

            //◆ The same offer-then-charge law a resumed rows page already uses, so one allowance rule serves both
            //◆ reads. Nothing is debited here: the allowance bounds this page's own new ground, and replaying the
            //◆ discarded prefix to reach the resume position costs one bounded source page at a time and no
            //◆ allowance at all. A whole-source fold resumes at the beginning, so every one of its asks is charged.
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
            //◆ What is charged is the allowance offered to the reader for one ask: a true upper bound on what that
            //◆ ask could deliver, reserved in advance. It is not a measurement of bytes actually read.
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
            //◆ A lazily absent Evidence prefix is a recorded absence, not a stream that was read; a prefix this fold
            //◆ never reached is unestablished. Neither changes the stop reason, which the Commands stream already set.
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

        //◆ One call's retained metadata, its bounds and the keyset position of the first item it did not take. Every
        //◆ item is admitted before anything is materialized for it, so no page exceeds its row bound and no fact is
        //◆ split in a way that repeats or loses a row.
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
            //◆ Whether this page folded anything worth keeping a resume position for.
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
            //◆ The ask: at most the configured source page, and at most what this page's own byte allowance still
            //◆ permits. Nothing is debited here. The allowance bounds the admitted page, so it is charged only once
            //◆ an ask has reached a fact at or after the resume point; replaying the discarded prefix to get there
            //◆ costs one bounded source page at a time under the one original cut, and no allowance at all.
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
            //◆ The reduced remainder this page could still offer was below one fact, so the refusal is the caller's
            //◆ own byte bound rather than the configured source page failing to hold a fact.
            public void NoteCallerByteBound() { this.callerByteBound = true; }
            //◆ One item is admitted only if the page still has a row and the retained fold still has an entry; the
            //◆ refusal names that exact item as the continuation, so every page examines at least one item and the
            //◆ read always advances. Excluded candidates are charged too, so a small returned page cannot hide a
            //◆ large retained fold.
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
            //◆ One forward fold pairs a job with the progress that names it; progress without a job in this page's
            //◆ own span keeps a null job rather than inventing one.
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
