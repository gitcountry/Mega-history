// ◆ The single serialized writer of the inventory record: snapshot and qualify before the gate, revalidate current
//   state and apply rule proposals under it, one store operation per commit, settle its own uncertain commits.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] Owns: the inventory record and its payload files; applying typed rule proposals; settling its own
    //   EndedUnestablished commits.
    // [Constraint] Excludes: decide admission, job, retention or obligation outcomes (the four rule units) or qualify
    //   bytes itself (Qualifies_EvidenceBytes).
    // [Constraint] Protocol: Candidate protocol (AcceptCandidate, RecordWorkProgress(Completed)):
    //   0 First, under the own gate, recognize a durable exact retry from the current record (the same occurrence
    //   identity and content with an already recorded use and its stored qualification identity; for
    //   RecordWorkProgress(Completed), the job's already recorded verified output): answer Existing from the record
    //   without any history read, qualification or write. Only a recorded fact is recognized; anything else
    //   continues below. A locator-referenced Completed output is recognized by its recorded binding alone: step 0
    //   never reads the scratch file. Every read-only Existing answer, here and in RegisterProducer, RetireProducer
    //   and RecordGap, classifies the original cut elapsed-first at the answer itself.
    //   1 Snapshot the request bytes once (inline JPEG); a scratch candidate is referenced by locator and binding.
    //   2 Before the gate: Qualifies_EvidenceBytes checks exactly those bytes, or that scratch file, against the
    //   request's ContentBinding.
    //   3 Under the gate: the rule decides on current facts (producer, bounds, job standing, exact-retry identity) and
    //   requires qualified binding == request binding. A qualification never authorizes a changed payload or a stale
    //   state.
    //   4 Store operations under the gate: WritePayload(the qualified snapshot) or AdoptScratch(expected = the
    //   qualified binding), then one commit of the revision that names it. A proposal that only appends a use to a
    //   recorded occurrence (NewPayload false) writes no payload: one commit. A job's first Processing proposal commits
    //   its one EncoderScratch cleanup duty (the request's ScratchLocator) before any scratch exists, in the same
    //   commit.
    //   5 Answer from the committed record: Accepted for a new occurrence; Existing for a new use committed on a
    //   recorded occurrence (no payload written) and for an exact retry; an uncertain commit is settled by re-reading.
    //   An exact retry answers Existing from the durable record without writing, under any grant, an ended one
    //   included: it reads a fact and authorizes nothing, and every write still begins with the store's admission.
    // [Constraint] Protocol: SealEvidenceSource, always the original request Cut across both gate entries:
    //   1 Under the own gate settle uncertain own commits and read current inventory. An established Seal answers
    //   Existing with its same identity/digest. Otherwise release the gate before any cross-box call.
    //   2 Read the complete current Summary through IExecutionRead outside the gate; it contains the activation
    //   and exact FrozenPolicyResolution. Preserve its validated Pin and Summary as SealedExecution. The read is the
    //   current one, unpinned, so its terminal and activation are checked explicitly: another activation, or a
    //   terminal other than the bound handoff's (checked in step 3), is Refused(Conflict); a missing terminal or
    //   command-recording closure leaves the source unestablished. Absent/Changing/Unavailable/Refused and an
    //   unestablished source cannot establish a new seal. Before answering that NotReady(SourceUnread), re-enter/read
    //   the own record so a seal committed meanwhile can still answer Existing. Expired and Cancelled of the original
    //   cut, and the port's own Expired and Cancelled answers, answer as such. A successfully read non-Resolved frozen
    //   policy is final, never re-resolved. Missing frozen settings leave the source unestablished only after step 3's
    //   terminal check, so a positively observed other terminal stays Refused(Conflict).
    //   3 Re-enter the gate, settle/reread CURRENT inventory and recognize any established Seal. Validate
    //   execution/activation binding, frozen identity, handoff terminal and command-recording closure against the
    //   pinned Summary. Capture every current producer/job/item/readiness census and the current head as the commit
    //   expectation, then read bounded original rows at those exact pins without holding the own gate.
    //   4 At that exact inventory pin read/re-hash accepted payloads against recorded length/digest: Present,
    //   ConfirmedMismatch, ConfirmedAbsent only from a successful store read, or Unreadable on failed/expired reads;
    //   the pinned resource series is verified the same way (SeriesCheck) and its assessment passed to SealReadiness.
    //   Established deletion is Retired; an input marked for retirement and confirmed absent has its own deletion
    //   confirmed in the same seal commit. IObligationRules.SealReadiness uses these current facts and the one pinned
    //   history/policy. Ready sweeps leftovers and streams canonical rows, then commits their authenticated source.
    //   Re-enter the gate only for the final native head check and publication. No other box is called while
    //   this gate is held except the existing brief write-tail admission. This is not an atomic latest-of-two-boxes
    //   snapshot. Seal is written once; later cleanup/retirement/progress never changes it.
    // [Constraint] Protocol: OpenSource answers the stored SourceManifest by its digest, unchanged: the publication
    //   derives from it alone.
    // [Constraint] Protocol: BindHandoff, always the original request Cut: under the own gate an already bound handoff
    //   answers Existing with its bound value (same terminal) or Refused(Conflict); outside the gate one current
    //   history read establishes the terminal's durability (IObligationRules-independent, checked explicitly: the
    //   requested terminal on this activation, else Conflict or Owed(TerminalNotDurable)); re-entering the gate,
    //   IObligationRules.HandoffWork on the current record decides the work, the committer stamps the commit revision
    //   and the grant's epoch, and one commit binds it with its TemporaryFrames CleanupDuty unless the request
    //   establishes their removal. RecordCleanup: under the gate, Removed or AlreadyAbsent marks the duty done (an
    //   equal retry is Existing), Remaining keeps it owed; allowed after seal and publication; it never names an
    //   accepted payload, so no accepted byte is touched.
    // [Constraint] Protocol: RetireProducer: enter the gate (no store operation holds it once its native work has
    //   returned, so no admitted write of this producer can still act); settle own uncertain commits by re-reading;
    //   build ProducerRetirementView from the record (the producer's summary, recorded gaps sharing the final GapIds,
    //   and this validated request's Grant.Purpose); IIntakeRules.Retire; Proposed -> one store commit of retirement
    //   (keeping the recorded ProducerRef exactly, so an execution-id alias never respells it) plus its first RetiredBy
    //   purpose and new gaps -> Retired; Existing preserves that origin and answers Existing,
    //   writes nothing; Refused -> Refused. An uncertain commit is settled on the next call by re-reading: a committed
    //   retirement then reads as Existing.
    // [Constraint] Protocol: qualification happens before the gate, so an AcceptCandidate that qualified before the
    //   producer retired but reaches the gate after it is refused ProducerRetired by the rule, before any mutation.
    // [Constraint] Protocol: Job admission (AcceptVideoWork) requires the handoff not to be bound; job progress
    //   (RecordWorkProgress) is allowed while the job is non-terminal, including after the handoff: background
    //   completion is its normal path. Build JobView with the current recorded gaps. A JobProposal atomically commits
    //   its Job and NewGaps in one commit (plus existing output/duty fields when present); no separate gap-write race.
    //   Preserve original Producer/TriggerClass/Missing across progress.
    // [Constraint] Protocol: AcceptCandidate admits JPEG candidates only (IIntakeRules.Accept admits only JPEG uses):
    //   another kind is refused Invalid before any read, qualification or write. Kind/digest/terms/reason retain the
    //   SAME immutable activation policy, also after memo eviction; never re-resolve current settings. A policy that
    //   is not Resolved admits no media and is refused
    //   Invalid unqualified. The request carries Qualifies_EvidenceBytes's own JPEG v1 version and rule identity and
    //   the frozen capture bounds; a Qualified answer counts only when its kind, exact length, digest and RuleId equal
    //   the request's, and that RuleId is committed with the new item unchanged. A lapse after the history read or the
    //   qualification answers Expired or Cancelled and writes nothing.
    // [Constraint] Protocol: every write reads the published head and completely qualifies its captured prefix;
    //   requested-key projections never replace qualification or turn unknown totals into zero. There is no whole
    //   writer-record cache. Readers (ReadEvidence, ReadPayload) take no gate and hold no grant: they qualify [0, head.EndOffset)
    //   and answer Changing only while this process's commit of the execution acts. ReadPayload re-hashes the whole
    //   recorded payload against its length and digest before returning a bounded range.
    // [Constraint] Protocol: RecordSamples: under the gate, read the record; the canonical batch body names the
    //   recorded ProducerRef (an alias never respells it) and the BatchSequence. The batch identities come from the
    //   committed series itself (bounded same-byte scanning qualifies the entire prefix; an unreadable series
    //   answers Unavailable and proves neither absence nor acceptance). A recorded identity
    //   with an equal body answers Existing with its recorded count, writing nothing, under any grant and after
    //   retirement or handoff; with another body Refused(Conflict). Otherwise IIntakeRules.Samples decides; Proposed
    //   appends one series record past the record's accepted series end (AppendSeries: the head re-read under the
    //   write tail must still be the loaded one), then one commit pins its count, end and chain digest. Bytes
    //   appended but not pinned (a lapse, fault, Conflict or uncertain commit) are never accepted: the next append
    //   drops them, and a reader never reads past the pinned end. Accepted bytes are never truncated.
    // [Constraint] Protocol: ReadSeries takes no gate and holds no grant: it answers Changing while this process's
    //   commit of the execution acts, otherwise reads the head, folds the record and pages the pinned prefix (Scan):
    //   the record's own series for a live read, or the Expected prefix, which live appends never change.
    // [Constraint] Lifetime: Uncertain commit: first settle authoritative state: re-read the record. If the item is
    //   committed, its bytes are accepted and stay. If a definitive read shows no committed item names that write
    //   identity, the payload becomes cleanup work for RemoveUnreferenced. If the read is not definitive, nothing is
    //   deleted and the answer stays Uncertain.
    // [Constraint] Lifetime: Cleanup duties (CleanupOwed, unreferenced writes) are bound to write identities; never a
    //   file another item references. A crash loses the in-memory duty list; the seal step lists only this execution's
    //   payload directory and removes write identities no committed item names before sealing (Sweep): only once a
    //   manifest is proposed, when the bound handoff and terminal jobs let no payload-bearing item commit again (not
    //   because of the gate, which other compositions and activations do not share), and a removal it cannot
    //   establish leaves that unnamed file without blocking the seal.
    //   Collection immutability is not assumed: InventoryCommitter relies only on its own snapshot.
    internal sealed partial class InventoryCommitter : IEvidenceIntake, IVideoJobs, IEvidenceFinalization, IEvidenceRead
    {
        private static readonly InventoryHead Genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);

        private readonly IExecutionRead _history;
        private readonly IRepresentationQualification _qualification;
        private readonly IIntakeRules _intake;
        private readonly IJobRules _jobs;
        private readonly IRetentionRules _retention;
        private readonly IObligationRules _obligations;
        private readonly IInventoryStore _store;
        private readonly TimeProvider _time;
        private readonly InventoryGate _gate;
        private readonly InventoryReadMemory _terms;
        private readonly SourceReadAdmissionLimits _readLimits;

        internal InventoryCommitter(IExecutionRead history, IRepresentationQualification qualification, IIntakeRules intake, IJobRules jobs, IRetentionRules retention, IObligationRules obligations, IInventoryStore store, TimeProvider time, SourceReadAdmissionLimits readLimits)
        {
            _history = history;
            _qualification = qualification;
            _intake = intake;
            _jobs = jobs;
            _retention = retention;
            _obligations = obligations;
            _store = store;
            _time = time;
            _gate = new InventoryGate(time);
            _readLimits = readLimits;
            _terms = new InventoryReadMemory(readLimits, time);
        }

        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return RegisterProducerBounded(request, cancellation); }

        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return RetireProducerBounded(request, cancellation); }

        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Occurrence == null || request.Occurrence.Binding == null || request.Use == null || request.Bytes.IsDefault) return Refused(EvidenceRefusal.Invalid, CandidateRejection.None);
            if (request.Kind != CandidateKind.Jpeg) return Refused(EvidenceRefusal.Invalid, CandidateRejection.None);
            DrainReadMemory();
            ExecutionBinding binding = request.Grant.Binding;
            if (Late(request.Cut, cancellation) != Outcome.Done) return Accepted(AcceptStatusOf(Late(request.Cut, cancellation)), null, EvidenceRequirement.Required);
            ImmutableArray<byte> snapshot = request.Bytes;
            AcceptAnswer recorded = RecordedRetry(request, binding, snapshot, cancellation);
            if (recorded != null) return recorded;
            AcceptStatus policyFailure;
            FrozenPolicyRead policyRead = FrozenPolicy(binding, request.Cut, cancellation, out policyFailure, InventoryDeltaMemory.CandidateInput(request));
            if (policyRead == null) return Accepted(policyFailure, null, EvidenceRequirement.Required);
            try
            {
                Outcome policyEnd = Late(request.Cut, cancellation);
                if (policyEnd != Outcome.Done) return Accepted(AcceptStatusOf(policyEnd), null, EvidenceRequirement.Required);
                FrozenPolicyResolution policy = policyRead.Policy;
                PolicyTerms terms = policy.Kind == FrozenPolicyKind.Resolved ? policy.Terms : null;
                if (terms == null || terms.Capture == null) return Refused(EvidenceRefusal.Invalid, CandidateRejection.None);
                ContentBinding expected = request.Occurrence.Binding;
                var qualify = new QualificationRequest(new CandidateSource(CandidateSourceKind.InlineBytes, snapshot, null), RepresentationKind.Jpeg, RepresentationRules.JpegV1Version, RepresentationRules.JpegV1RuleId,
                    new ProducerBinding(expected.Length, expected.Sha256), new RepresentationBounds(terms.Capture.MaxJpegBytes, terms.Capture.FrameWidth, terms.Capture.FrameHeight), request.Cut);
                QualificationResult result = _qualification.QualifyRepresentation(qualify, cancellation);
                if (Late(request.Cut, cancellation) != Outcome.Done) return Accepted(AcceptStatusOf(Late(request.Cut, cancellation)), null, EvidenceRequirement.Required);
                if (result == null) return Accepted(AcceptStatus.Unavailable, null, EvidenceRequirement.Required);
                if (result.Status == QualificationStatus.Refused) return Refused(EvidenceRefusal.QualificationRefused, RejectionOf(result.Refusal));
                if (result.Status != QualificationStatus.Qualified) return Accepted(QualificationFailure(result.Status), null, EvidenceRequirement.Required);
                QualifiedRepresentation qualified = result.Qualified;
                if (qualified == null || qualified.Kind != RepresentationKind.Jpeg || qualified.Length != expected.Length || !string.Equals(qualified.Sha256, expected.Sha256)
                    || !string.Equals(qualified.RuleId, RepresentationRules.JpegV1RuleId)) return Refused(EvidenceRefusal.QualificationRefused, CandidateRejection.BindingMismatch);
                if (!_gate.Enter(binding, request.Cut, cancellation)) return Accepted(AcceptStatusOf(Late(request.Cut, cancellation) == Outcome.Cancelled ? Outcome.Cancelled : Outcome.Expired), null, EvidenceRequirement.Required);
                try
                {
                    InventoryCensusRead read = null;
                    try
                    {
                        IntakeView view;
                        ItemQualification ignored;
                        long held;
                        Outcome projected = CandidateProjection(request, false, cancellation, out read, out view, out ignored, out held);
                        if (projected != Outcome.Done) return new AcceptAnswer(AcceptStatusOf(projected), null,
                            EvidenceRequirement.Required, CandidateRejection.None, projected == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                        IntakeDecision decision = _intake.Accept(view, terms, request, qualified);
                        if (decision.Kind == IntakeDecisionKind.Unavailable)
                            return Accepted(AcceptStatus.Unavailable, null, decision.Requirement);
                        if (decision.Kind == IntakeDecisionKind.Refused) return Refused(decision.Refusal, CandidateRejection.None);
                        ItemSummary item = decision.Proposal.Item;
                        if (decision.Kind == IntakeDecisionKind.NoChange)
                        {
                            Outcome late = Late(request.Cut, cancellation);
                            return late == Outcome.Done ? new AcceptAnswer(AcceptStatus.Existing, item.Item, decision.Requirement,
                                CandidateRejection.None, EvidenceRefusal.None) : Accepted(AcceptStatusOf(late), null, EvidenceRequirement.Required);
                        }
                        ImmutableArray<ItemQualification> identity = decision.Proposal.NewPayload ?
                            ImmutableArray.Create(new ItemQualification(item.Item.ItemId, CandidateKind.Jpeg, qualified.RuleId)) : Qualifications();
                        var delta = new InventoryDelta(Producers(), ImmutableArray.Create(item), identity, Gaps(), 0,
                            ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, null,
                            ImmutableArray.Create(new InventoryUseAppend(item.Item, decision.Proposal.AddedUseOrdinal.Value,
                                decision.Proposal.AddedUse)), null);
                        if (!DeltaFits(read, binding, delta, held))
                            return Accepted(AcceptStatus.Unavailable, null, EvidenceRequirement.Required);
                        if (decision.Proposal.NewPayload)
                        {
                            // The native inline write currently makes one byte[] copy of this admitted snapshot.
                            // Reserve it before the submission, in addition to the retained request/projection.
                            if (!ProjectionFits(read, held + snapshot.Length + 8192L))
                                return Accepted(AcceptStatus.Unavailable, null, EvidenceRequirement.Required);
                            StoreOutcome payload = _store.WritePayload(request.Grant, binding, item.Item.Generation, snapshot, request.Cut, cancellation);
                            if (payload.Status != StoreOutcomeStatus.Committed) return Accepted(AcceptStatusOf(PayloadFailure(payload.Status, request.Cut, cancellation)), null, EvidenceRequirement.Required);
                        }
                        Outcome written = CommitBoundedDelta(request.Grant, binding, read, delta, held, request.Cut, cancellation);
                        if (written != Outcome.Done) return Accepted(AcceptStatusOf(written), null, EvidenceRequirement.Required);
                        return new AcceptAnswer(decision.Proposal.NewPayload ? AcceptStatus.Accepted : AcceptStatus.Existing,
                            item.Item, decision.Requirement, CandidateRejection.None, EvidenceRefusal.None);
                    }
                    finally { if (read != null) CloseCensus(read.Ticket); }
                }
                finally
                {
                    _gate.Exit(binding);
                }
            }
            finally
            {
                _terms.Release(policyRead);
            }
        }

        // [Constraint] the durable exact retry, recognized before any history read or qualification: under the own gate
        //   the current record and IIntakeRules.Recorded name the recorded item, whose stored qualification identity is
        //   this unit's JPEG v1 rule; after the gate the request bytes must have the recorded length (checked before
        //   any copy) and hash to the recorded digest. Then, with the original cut classified elapsed-first at the
        //   answer itself (Expired or Cancelled once reached during the equality work), Existing from the record, under
        //   any grant, writing nothing and calling no other box. A failed read answers its own status; anything not
        //   recognized (null) takes the full candidate path.
        private AcceptAnswer RecordedRetry(CandidateRequest request, ExecutionBinding binding, ImmutableArray<byte> snapshot, CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation)) return Accepted(AcceptStatusOf(Late(request.Cut, cancellation) == Outcome.Cancelled ? Outcome.Cancelled : Outcome.Expired), null, EvidenceRequirement.Required);
            InventoryCensusRead read = null;
            try
            {
                IntakeDecision decision;
                long held;
                try
                {
                    IntakeView view;
                    ItemQualification qualification;
                    Outcome projected = CandidateProjection(request, true, cancellation, out read, out view, out qualification, out held);
                    if (projected != Outcome.Done) return new AcceptAnswer(AcceptStatusOf(projected), null,
                        EvidenceRequirement.Required, CandidateRejection.None, projected == Outcome.Refused ? EvidenceRefusal.Foreign : EvidenceRefusal.None);
                    decision = _intake.Recorded(view, request);
                    if (decision == null || decision.Kind != IntakeDecisionKind.NoChange || decision.Proposal == null ||
                        decision.Proposal.Item == null || qualification == null || qualification.Kind != CandidateKind.Jpeg ||
                        !string.Equals(qualification.RuleId, RepresentationRules.JpegV1RuleId)) return null;
                }
                finally { _gate.Exit(binding); }
                EvidenceReference item = decision.Proposal.Item.Item;
                if (snapshot.Length != item.Length) return null;
                if (!ProjectionFits(read, held + snapshot.Length + 8192L)) return Accepted(AcceptStatus.Unavailable, null, EvidenceRequirement.Required);
                if (!string.Equals(InventoryFormat.ImmutableSha256(snapshot), item.Sha256)) return null;
                Outcome late = Late(request.Cut, cancellation);
                if (late != Outcome.Done) return Accepted(AcceptStatusOf(late), null, EvidenceRequirement.Required);
                return new AcceptAnswer(AcceptStatus.Existing, item, decision.Requirement, CandidateRejection.None, EvidenceRefusal.None);
            }
            finally { if (read != null) CloseCensus(read.Ticket); }
        }

        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return RecordGapBounded(request, cancellation); }

        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return RecordSamplesBounded(request, cancellation); }




        private static SamplesAnswer SamplesOf(AcceptStatus status, int recorded, EvidenceRefusal refusal) { return new SamplesAnswer(status, recorded, refusal); }
        // [Constraint] Protocol: AcceptVideoWork: while this activation's frozen terms are not yet held, a JobId the
        //   current record already holds is decided first under the own gate without a history read (equal content
        //   Existing, other content Refused(Conflict)). Otherwise the frozen terms come from FrozenPolicy and, under
        //   the gate, IJobRules.Accept decides on current facts; Proposed commits the job and its new window gaps in
        //   one revision. A read-only Existing classifies the original cut elapsed-first at the answer.
        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            DrainReadMemory();
            if (request == null || !ValidGrant(request.Grant) || string.IsNullOrEmpty(request.JobId)) return JobOf(AcceptStatus.Refused, null, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return JobOf(AcceptStatusOf(late), null, EvidenceRefusal.None);
            if (!_terms.HasResident(binding))
            {
                JobAnswer recorded = AdmitJob(request, binding, null, true, cancellation);
                if (recorded != null) return recorded;
            }
            AcceptStatus failed;
            FrozenPolicyRead policyRead = FrozenPolicy(binding, request.Cut, cancellation, out failed, InventoryDeltaMemory.JobInput(request));
            if (policyRead == null) return JobOf(failed, null, EvidenceRefusal.None);
            try
            {
                FrozenPolicyResolution policy = policyRead.Policy;
                return AdmitJob(request, binding, policy.Kind == FrozenPolicyKind.Resolved ? policy.Terms : null, false, cancellation);
            }
            finally
            {
                _terms.Release(policyRead);
            }
        }

        // [Constraint] under the own gate, IJobRules.Accept on the current record; with `recordedOnly`, null (not a
        //   recorded job) unless the record already holds request.JobId.
        private JobAnswer AdmitJob(JobRequest request, ExecutionBinding binding, PolicyTerms terms, bool recordedOnly, CancellationToken cancellation)
        { return AdmitJobBounded(request, binding, terms, recordedOnly, cancellation); }

        // [Constraint] Protocol: RecordWorkProgress: IJobRules.Progress decides under the own gate on the current
        //   record and Proposed commits one revision (a first Processing with its EncoderScratch duty). Completed
        //   follows the candidate protocol: step 0 recognizes the recorded verified output by its binding alone (no
        //   qualification, no scratch read); otherwise, before the gate, the scratch file is qualified as MP4 v1
        //   against the candidate binding and the frozen video bounds (Width, Height, MaxVideoBytes), and under the
        //   gate AdoptScratch(expected = the qualified binding) precedes the one commit of the output item, its
        //   qualification identity and the job. An adoption BindingMismatch is Refused(QualificationRefused,
        //   BindingMismatch) and commits nothing.
        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation)
        {
            DrainReadMemory();
            if (request == null || !ValidGrant(request.Grant) || request.Job == null) return ProgressOf(AcceptStatus.Refused, null, CandidateRejection.None, EvidenceRefusal.Invalid, 0);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return ProgressOf(AcceptStatusOf(late), null, CandidateRejection.None, EvidenceRefusal.None, 0);
            if (request.Kind != ProgressKind.Completed) return Progress(request, binding, null, false, cancellation);
            VideoCandidate candidate = request.Candidate;
            if (candidate == null || candidate.Binding == null || string.IsNullOrEmpty(candidate.ScratchLocator)) return ProgressOf(AcceptStatus.Refused, null, CandidateRejection.None, EvidenceRefusal.Invalid, 0);
            ProgressAnswer recorded = Progress(request, binding, null, true, cancellation);
            if (recorded != null) return recorded;
            AcceptStatus failed;
            FrozenPolicyRead policyRead = FrozenPolicy(binding, request.Cut, cancellation, out failed, InventoryDeltaMemory.ProgressInput(request));
            if (policyRead == null) return ProgressOf(failed, null, CandidateRejection.None, EvidenceRefusal.None, 0);
            try
            {
                Outcome policyEnd = Late(request.Cut, cancellation);
                if (policyEnd != Outcome.Done) return ProgressOf(AcceptStatusOf(policyEnd), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                FrozenPolicyResolution policy = policyRead.Policy;
                VideoSpecification video = policy.Kind == FrozenPolicyKind.Resolved && policy.Terms != null ? policy.Terms.Video : null;
                if (video == null) return ProgressOf(AcceptStatus.Refused, null, CandidateRejection.None, EvidenceRefusal.Invalid, 0);
                var qualify = new QualificationRequest(new CandidateSource(CandidateSourceKind.Locator, default(ImmutableArray<byte>), candidate.ScratchLocator), RepresentationKind.Mp4, RepresentationRules.Mp4V1Version,
                    RepresentationRules.Mp4V1RuleId, new ProducerBinding(candidate.Binding.Length, candidate.Binding.Sha256), new RepresentationBounds(video.MaxVideoBytes, video.Width, video.Height), request.Cut);
                QualificationResult result = _qualification.QualifyRepresentation(qualify, cancellation);
                late = Late(request.Cut, cancellation);
                if (late != Outcome.Done) return ProgressOf(AcceptStatusOf(late), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                if (result == null) return ProgressOf(AcceptStatus.Unavailable, null, CandidateRejection.None, EvidenceRefusal.None, 0);
                if (result.Status == QualificationStatus.Refused) return ProgressOf(AcceptStatus.Refused, null, RejectionOf(result.Refusal), EvidenceRefusal.QualificationRefused, 0);
                if (result.Status != QualificationStatus.Qualified) return ProgressOf(QualificationFailure(result.Status), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                QualifiedRepresentation qualified = result.Qualified;
                if (qualified == null || qualified.Kind != RepresentationKind.Mp4 || qualified.Length != candidate.Binding.Length || !string.Equals(qualified.Sha256, candidate.Binding.Sha256)
                    || !string.Equals(qualified.RuleId, RepresentationRules.Mp4V1RuleId)) return ProgressOf(AcceptStatus.Refused, null, CandidateRejection.BindingMismatch, EvidenceRefusal.QualificationRefused, 0);
                return Progress(request, binding, qualified, false, cancellation);
            }
            finally
            {
                _terms.Release(policyRead);
            }
        }

        // [Constraint] under the own gate, IJobRules.Progress on the current record; with `recordedOnly` (Completed
        //   step 0) only a NoChange answers, anything else is null and the full path continues. Existing carries the
        //   recorded verified output and, for Processing, the recorded attempt's number.
        private ProgressAnswer Progress(ProgressRequest request, ExecutionBinding binding, QualifiedRepresentation qualified, bool recordedOnly, CancellationToken cancellation)
        { return ProgressBounded(request, binding, qualified, recordedOnly, cancellation); }

        // [Constraint] Protocol: RetireInputs, under the own gate for the whole operation and the original cut:
        //   IRetentionRules.Decide on the current record (a refusal answers Refused). Inputs whose deletion is already
        //   established answer Retired with no write; Kept inputs are never touched. Eligible inputs not yet marked are
        //   marked in one commit before any delete, so no new use or job can pin bytes that may go and a seal reads a
        //   confirmed absence of a marked input as Retired. Then the store deletes each marked payload and
        //   IRetentionRules.ConfirmDeletion judges its observation (Committed or AlreadyAbsent is Absent, anything else
        //   Unknown); one commit establishes every confirmed deletion. Retired only when every requested input's
        //   deletion is established, otherwise Partial with Kept and DeletionOwed. A mark or confirmation commit that
        //   does not land answers its own status (Uncertain, StaleAuthority, Unavailable, Expired, Cancelled), a stale
        //   delete StaleAuthority and a lapse Expired or Cancelled, never Retired; a later call converges.
        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return RetireInputsBounded(request, cancellation); }

        // [Constraint] policy only from this exact activation's verified Summary or the recent memo. Continue scans
        //   under the original cut; every exit releases owner progress. Failed/unestablished reads are not remembered.
        private FrozenPolicyRead FrozenPolicy(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation,
            out AcceptStatus failed, long callerHeldBytes = 0)
        {
            failed = AcceptStatus.Unavailable;
            DrainReadMemory();
            Outcome before = Late(cut, cancellation);
            if (before != Outcome.Done) { failed = AcceptStatusOf(before); return null; }
            FrozenPolicyRead resident = _terms.BorrowResident(binding, callerHeldBytes);
            if (resident != null)
            {
                Outcome after = Late(cut, cancellation);
                if (after == Outcome.Done) return resident;
                _terms.Release(resident);
                failed = AcceptStatusOf(after);
                return null;
            }
            if (_terms.HasResident(binding)) return null;
            if (_readLimits == null || _readLimits.MaxStateBytesPerRead <= 0 || _readLimits.MaxDecodedRowBytes <= 0) return null;
            FrozenPolicyReadAdmission admission = _terms.BeginRead(binding);
            if (admission == null) return null;
            try
            {
                Outcome historyFailure;
                ReadExecutionResult read = ReadHistorySummary(binding, new ExecutionReadExpectation(null, 0, null),
                    cut, cancellation, out historyFailure, false, callerHeldBytes);
                if (historyFailure != Outcome.Done)
                {
                    failed = AcceptStatusOf(historyFailure);
                    return null;
                }
                ActivationSnapshot activation = read != null && read.Status == ReadExecutionStatus.Ready &&
                    read.Page != null && read.Page.Summary != null ? read.Page.Summary.Activation : null;
                if (activation == null || activation.Policy == null || !InventoryFormat.SameBinding(binding, activation.Binding))
                { failed = HistoryFailure(read); return null; }
                return _terms.CompleteRead(admission, activation.Policy);
            }
            finally { _terms.AbandonRead(admission); }
        }

        private static bool SameHistoryPin(ExecutionHistoryPin a, ExecutionHistoryPin b)
        {
            return a != null && b != null && InventoryFormat.SameBinding(a.Binding, b.Binding) &&
                a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset &&
                string.Equals(a.TailDigest, b.TailDigest, StringComparison.Ordinal);
        }

        private static int AttemptNumberOf(JobSummary job, ProgressRequest request)
        {
            return request.Kind == ProgressKind.Processing && job.Attempts != null && job.Attempts.Latest != null ? job.Attempts.Latest.Number : 0;
        }


        private static JobAnswer JobOf(AcceptStatus status, JobRef job, EvidenceRefusal refusal) { return new JobAnswer(status, job, refusal); }

        private static ProgressAnswer ProgressOf(AcceptStatus status, EvidenceReference output, CandidateRejection rejection, EvidenceRefusal refusal, int attempt) { return new ProgressAnswer(status, output, rejection, refusal, attempt); }

        private static RetireInputsAnswer RetireOf(RetireInputsStatus status, EvidenceRefusal refusal)
        {
            return new RetireInputsAnswer(status, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, refusal);
        }

        private static RetireInputsStatus RetireStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Uncertain: return RetireInputsStatus.Uncertain;
                case Outcome.Stale: return RetireInputsStatus.StaleAuthority;
                case Outcome.Expired: return RetireInputsStatus.Expired;
                case Outcome.Cancelled: return RetireInputsStatus.Cancelled;
                case Outcome.Refused: return RetireInputsStatus.Refused;
                default: return RetireInputsStatus.Unavailable;
            }
        }

        public HandoffAnswer BindHandoff(HandoffRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return BindHandoffBounded(request, cancellation); }

        public SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return SealEvidenceSourceBounded(request, cancellation); }

        public CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation)
        { DrainReadMemory(); return RecordCleanupBounded(request, cancellation); }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        { return ReadEvidenceRows(request, cancellation); }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { return ReadSeriesRows(request, cancellation); }

        private static bool ValidReference(SampleSeriesReference expected)
        {
            return expected == null || expected.Count >= 0 && expected.Revision >= 0 && InventoryFormat.ValidDigest(expected.Sha256);
        }

        private static SeriesAnswer SeriesOf(SeriesReadStatus status, RetainedDataUnavailableReason reason)
        {
            return new SeriesAnswer(status, ImmutableArray<MachineSample>.Empty, 0, false, reason);
        }

        private static SeriesReadStatus SeriesStatusOf(Outcome outcome)
        {
            return outcome == Outcome.Expired ? SeriesReadStatus.Expired : outcome == Outcome.Cancelled ? SeriesReadStatus.Cancelled : SeriesReadStatus.Unavailable;
        }


        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation)
        { return OpenSourceRows(request, cancellation); }

        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        { return ReadPayloadRows(request, cancellation); }

        private Outcome PayloadFailure(StoreOutcomeStatus status, MonotonicCut cut, CancellationToken cancellation)
        {
            if (status == StoreOutcomeStatus.Stale || status == StoreOutcomeStatus.Closed) return Outcome.Stale;
            Outcome end = Late(cut, cancellation);
            return status == StoreOutcomeStatus.NotPublished && end != Outcome.Done ? end : Outcome.Unavailable;
        }

        // [Constraint] Done while the cut still permits work; otherwise Expired (elapsed first) or Cancelled.
        private Outcome Late(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            return end == CutEnd.None ? Outcome.Done : end == CutEnd.Expired ? Outcome.Expired : Outcome.Cancelled;
        }

        private static bool ValidGrant(WriterGrant grant) { return grant != null && ValidBinding(grant.Binding); }

        private static bool ValidBinding(ExecutionBinding binding)
        {
            return InventoryReadQueries.Binding(binding);
        }

        private static InventoryDelta Delta(ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<ItemQualification> qualifications, ImmutableArray<EvidenceGap> gaps)
        {
            return new InventoryDelta(producers, items, qualifications, gaps, 0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
        }

        private static ImmutableArray<ProducerSummary> Producers() { return ImmutableArray<ProducerSummary>.Empty; }
        private static ImmutableArray<ItemSummary> Items() { return ImmutableArray<ItemSummary>.Empty; }
        private static ImmutableArray<ItemQualification> Qualifications() { return ImmutableArray<ItemQualification>.Empty; }
        private static ImmutableArray<EvidenceGap> Gaps() { return ImmutableArray<EvidenceGap>.Empty; }

        // [Constraint] a qualification refusal keeps its reason; UnsupportedRule has no candidate rejection of its own
        //   and is reported as UnsupportedLayout.
        private static CandidateRejection RejectionOf(QualificationRefusal refusal)
        {
            switch (refusal)
            {
                case QualificationRefusal.BindingMismatch: return CandidateRejection.BindingMismatch;
                case QualificationRefusal.OverBound: return CandidateRejection.OverBound;
                case QualificationRefusal.Malformed: return CandidateRejection.Malformed;
                case QualificationRefusal.Truncated: return CandidateRejection.Truncated;
                case QualificationRefusal.UnsupportedLayout: return CandidateRejection.UnsupportedLayout;
                case QualificationRefusal.UnsupportedRule: return CandidateRejection.UnsupportedLayout;
                case QualificationRefusal.Changed: return CandidateRejection.Changed;
                default: return CandidateRejection.None;
            }
        }

        private static AcceptStatus QualificationFailure(QualificationStatus status)
        {
            return status == QualificationStatus.Expired ? AcceptStatus.Expired : status == QualificationStatus.Cancelled ? AcceptStatus.Cancelled : AcceptStatus.Unavailable;
        }

        // [Constraint] an Absent, Changing, Refused or Unavailable read gives no frozen terms: Unavailable, never a
        //   refusal of the candidate; Expired and Cancelled keep their answer.
        private static AcceptStatus HistoryFailure(ReadExecutionResult read)
        {
            if (read == null) return AcceptStatus.Unavailable;
            return read.Status == ReadExecutionStatus.Expired ? AcceptStatus.Expired : read.Status == ReadExecutionStatus.Cancelled ? AcceptStatus.Cancelled : AcceptStatus.Unavailable;
        }

        private static AcceptAnswer Refused(EvidenceRefusal refusal, CandidateRejection rejection)
        {
            return new AcceptAnswer(AcceptStatus.Refused, null, EvidenceRequirement.Required, rejection, refusal);
        }

        private static AcceptAnswer Accepted(AcceptStatus status, EvidenceReference item, EvidenceRequirement requirement)
        {
            return new AcceptAnswer(status, item, requirement, CandidateRejection.None, EvidenceRefusal.None);
        }

        private static PayloadAnswer Payload(PayloadStatus status, RetainedDataUnavailableReason reason)
        {
            return new PayloadAnswer(status, ImmutableArray<byte>.Empty, 0, null, reason);
        }

        private static AcceptStatus AcceptStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Uncertain: return AcceptStatus.Uncertain;
                case Outcome.Stale: return AcceptStatus.StaleAuthority;
                case Outcome.Expired: return AcceptStatus.Expired;
                case Outcome.Cancelled: return AcceptStatus.Cancelled;
                case Outcome.Refused: return AcceptStatus.Refused;
                default: return AcceptStatus.Unavailable;
            }
        }

        private static ProducerStatus ProducerStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Uncertain: return ProducerStatus.Uncertain;
                case Outcome.Stale: return ProducerStatus.StaleAuthority;
                case Outcome.Expired: return ProducerStatus.Expired;
                case Outcome.Cancelled: return ProducerStatus.Cancelled;
                case Outcome.Refused: return ProducerStatus.Refused;
                default: return ProducerStatus.Unavailable;
            }
        }

        private static EvidenceReadStatus EvidenceReadStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Expired: return EvidenceReadStatus.Expired;
                case Outcome.Cancelled: return EvidenceReadStatus.Cancelled;
                case Outcome.Refused: return EvidenceReadStatus.Refused;
                default: return EvidenceReadStatus.Unavailable;
            }
        }

        private static PayloadStatus PayloadStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Expired: return PayloadStatus.Expired;
                case Outcome.Cancelled: return PayloadStatus.Cancelled;
                case Outcome.Refused: return PayloadStatus.Refused;
                default: return PayloadStatus.Unavailable;
            }
        }


        // [Constraint] the original-cut lapse a failed gate entry stands for: Cancelled when withdrawn, otherwise
        //   Expired.
        private Outcome Lapse(MonotonicCut cut, CancellationToken cancellation)
        {
            return Late(cut, cancellation) == Outcome.Cancelled ? Outcome.Cancelled : Outcome.Expired;
        }

        // [Constraint] an already bound handoff: the same terminal answers Existing with the bound value unchanged;
        //   another terminal is Refused(Conflict) and binds nothing.
        private static HandoffAnswer BoundAlready(Handoff handoff, string terminalIdentity)
        {
            return string.Equals(handoff.TerminalIdentity, terminalIdentity) ? HandoffOf(HandoffStatus.Existing, handoff, HandoffOwedReason.None, EvidenceRefusal.None)
                : HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Conflict);
        }

        // [Constraint] only a completed current Summary of this binding establishes terminal durability. Missing or
        // changing history leaves it unestablished; a contrary original terminal is a conflict, never replaced.
        private static HandoffAnswer Durability(ReadExecutionResult read, ExecutionBinding binding, string terminalIdentity)
        {
            if (read == null) return HandoffOf(HandoffStatus.Unavailable, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (read.Status == ReadExecutionStatus.Expired) return HandoffOf(HandoffStatus.Expired, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (read.Status == ReadExecutionStatus.Cancelled) return HandoffOf(HandoffStatus.Cancelled, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (read.Status == ReadExecutionStatus.ExecutionAbsent || read.Status == ReadExecutionStatus.Changing) return HandoffOf(HandoffStatus.Owed, null, HandoffOwedReason.TerminalNotDurable, EvidenceRefusal.None);
            ExecutionSummary summary = read.Status == ReadExecutionStatus.Ready && read.Page != null ? read.Page.Summary : null;
            if (summary == null || summary.Activation == null) return HandoffOf(HandoffStatus.Unavailable, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (!InventoryFormat.SameBinding(summary.Activation.Binding, binding)) return HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Conflict);
            if (summary.Terminal == null) return HandoffOf(HandoffStatus.Owed, null, HandoffOwedReason.TerminalNotDurable, EvidenceRefusal.None);
            if (!string.Equals(summary.Terminal.Identity, terminalIdentity)) return HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Conflict);
            return null;
        }

        private static HandoffAnswer HandoffOf(HandoffStatus status, Handoff handoff, HandoffOwedReason owed, EvidenceRefusal refusal) { return new HandoffAnswer(status, handoff, owed, refusal); }
        private static SealAnswer SealOf(SealStatus status, SourceManifest manifest, EvidenceRefusal refusal) { return new SealAnswer(status, manifest, ImmutableArray<SealNotReadyReason>.Empty, refusal); }
        private static SealAnswer NotReady(SealNotReadyReason reason) { return new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(reason), EvidenceRefusal.None); }

        private static HandoffStatus HandoffStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Uncertain: return HandoffStatus.Uncertain;
                case Outcome.Stale: return HandoffStatus.StaleAuthority;
                case Outcome.Expired: return HandoffStatus.Expired;
                case Outcome.Cancelled: return HandoffStatus.Cancelled;
                case Outcome.Refused: return HandoffStatus.Refused;
                default: return HandoffStatus.Unavailable;
            }
        }

        private static SealStatus SealStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Uncertain: return SealStatus.Uncertain;
                case Outcome.Stale: return SealStatus.StaleAuthority;
                case Outcome.Expired: return SealStatus.Expired;
                case Outcome.Cancelled: return SealStatus.Cancelled;
                case Outcome.Refused: return SealStatus.Refused;
                default: return SealStatus.Unavailable;
            }
        }

        private static CleanupStatus CleanupStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Uncertain: return CleanupStatus.Uncertain;
                case Outcome.Stale: return CleanupStatus.StaleAuthority;
                case Outcome.Expired: return CleanupStatus.Expired;
                case Outcome.Cancelled: return CleanupStatus.Cancelled;
                case Outcome.Refused: return CleanupStatus.Refused;
                default: return CleanupStatus.Unavailable;
            }
        }

        private static SourceStatus SourceStatusOf(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Expired: return SourceStatus.Expired;
                case Outcome.Cancelled: return SourceStatus.Cancelled;
                case Outcome.Refused: return SourceStatus.Refused;
                default: return SourceStatus.Unavailable;
            }
        }

        private enum Outcome { Done, Uncertain, Stale, Unavailable, Refused, Expired, Cancelled }

    }
}
