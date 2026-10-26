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
    //   2 Read one Found ExecutionSnapshot through IExecutionRead outside the gate; it already contains the activation
    //   and exact FrozenPolicyResolution. Pin its one settled history revision as SealedExecution. The read is the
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
    //   pinned snapshot. Use every current producer/job/item/readiness fact and current head as the commit
    //   expectation; never an old pre-snapshot inventory.
    //   4 Under this own gate read/re-hash accepted payloads against recorded length/digest: Present,
    //   ConfirmedMismatch, ConfirmedAbsent only from a successful store read, or Unreadable on failed/expired reads;
    //   the pinned resource series is verified the same way (SeriesCheck) and its assessment passed to SealReadiness.
    //   Established deletion is Retired; an input marked for retirement and confirmed absent has its own deletion
    //   confirmed in the same seal commit. IObligationRules.SealReadiness uses these current facts and the one pinned
    //   history/policy. Proposed sweeps leftovers (Sweep), then commits one manifest. No other box is called while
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
    //   another kind is refused Invalid before any read, qualification or write. The frozen terms come from one
    //   IExecutionRead read per activation (FrozenTerms); a policy that is not Resolved admits no media and is refused
    //   Invalid unqualified. The request carries Qualifies_EvidenceBytes's own JPEG v1 version and rule identity and
    //   the frozen capture bounds; a Qualified answer counts only when its kind, exact length, digest and RuleId equal
    //   the request's, and that RuleId is committed with the new item unchanged. A lapse after the history read or the
    //   qualification answers Expired or Cancelled and writes nothing.
    // [Constraint] Protocol: every write reads the published head under the gate; the writer's own folded record
    //   serves it only when WriterRecords matches the exact grant and that head, otherwise the committed region is
    //   folded again. Readers (ReadEvidence, ReadPayload) take no gate and hold no grant: they fold [0, head.EndOffset)
    //   and answer Changing only while this process's commit of the execution acts. ReadPayload re-hashes the whole
    //   recorded payload against its length and digest before returning a bounded range.
    // [Constraint] Protocol: RecordSamples: under the gate, read the record; the canonical batch body names the
    //   recorded ProducerRef (an alias never respells it) and the BatchSequence. The batch identities come from the
    //   committed series itself (SeriesIndex is only its verified cache, brought to the pinned end first; a series
    //   that cannot be verified answers Unavailable and proves neither absence nor acceptance). A recorded identity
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
    internal sealed class InventoryCommitter : IEvidenceIntake, IVideoJobs, IEvidenceFinalization, IEvidenceRead
    {
        // [Constraint] a mechanism value, not a product limit: the most log bytes one region read asks for while
        //   folding (always at least one whole frame).
        private const long ReadPageBytes = 1 << 20;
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
        private readonly WriterRecords _records = new WriterRecords();
        private readonly FrozenTerms _terms = new FrozenTerms();
        private readonly SeriesIndex _series = new SeriesIndex();

        internal InventoryCommitter(IExecutionRead history, IRepresentationQualification qualification, IIntakeRules intake, IJobRules jobs, IRetentionRules retention, IObligationRules obligations, IInventoryStore store, TimeProvider time)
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
        }

        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant)) return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return new ProducerAnswer(Late(request.Cut, cancellation) == Outcome.Cancelled ? ProducerStatus.Cancelled : ProducerStatus.Expired, 0, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return new ProducerAnswer(ProducerStatusOf(loaded.Failure), 0, loaded.Refusal);
                IntakeDecision decision = _intake.Register(IntakeViewOf(loaded, binding), request.Producer);
                if (decision.Kind == IntakeDecisionKind.Refused) return new ProducerAnswer(ProducerStatus.Refused, 0, decision.Refusal);
                if (decision.Kind == IntakeDecisionKind.NoChange) { Outcome late = Late(request.Cut, cancellation); return late == Outcome.Done ? new ProducerAnswer(ProducerStatus.Existing, 0, EvidenceRefusal.None) : new ProducerAnswer(ProducerStatusOf(late), 0, EvidenceRefusal.None); }
                InventoryDelta delta = Delta(ImmutableArray.Create(decision.Proposal.Producer), Items(), Qualifications(), Gaps());
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return new ProducerAnswer(written == Outcome.Done ? ProducerStatus.Registered : ProducerStatusOf(written), 0, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Producer == null) return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return new ProducerAnswer(Late(request.Cut, cancellation) == Outcome.Cancelled ? ProducerStatus.Cancelled : ProducerStatus.Expired, 0, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return new ProducerAnswer(ProducerStatusOf(loaded.Failure), 0, loaded.Refusal);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                var view = new ProducerRetirementView(record.Binding.ExecutionId, record.Revision, FindProducer(record, request.Producer), SharedGaps(record, request.FinalGaps), request.Grant.Purpose);
                RetirementDecision decision = _intake.Retire(view, request.Producer, request.FinalGaps);
                if (decision.Kind == RetirementDecisionKind.Refused) return new ProducerAnswer(ProducerStatus.Refused, 0, decision.Refusal);
                if (decision.Kind == RetirementDecisionKind.Existing) { Outcome late = Late(request.Cut, cancellation); return late == Outcome.Done ? new ProducerAnswer(ProducerStatus.Existing, 0, EvidenceRefusal.None) : new ProducerAnswer(ProducerStatusOf(late), 0, EvidenceRefusal.None); }
                ProducerRetirementProposal proposal = decision.Proposal;
                var retired = new ProducerSummary(view.Producer != null ? view.Producer.Producer : proposal.Producer, ProducerStanding.Retired, proposal.RetiredBy);
                InventoryDelta delta = Delta(ImmutableArray.Create(retired), Items(), Qualifications(), proposal.NewGaps);
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return written == Outcome.Done ? new ProducerAnswer(ProducerStatus.Retired, proposal.NewGaps.Length, EvidenceRefusal.None) : new ProducerAnswer(ProducerStatusOf(written), 0, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Occurrence == null || request.Occurrence.Binding == null || request.Use == null || request.Bytes.IsDefault) return Refused(EvidenceRefusal.Invalid, CandidateRejection.None);
            if (request.Kind != CandidateKind.Jpeg) return Refused(EvidenceRefusal.Invalid, CandidateRejection.None);
            ExecutionBinding binding = request.Grant.Binding;
            if (Late(request.Cut, cancellation) != Outcome.Done) return Accepted(AcceptStatusOf(Late(request.Cut, cancellation)), null, EvidenceRequirement.Required);
            ImmutableArray<byte> snapshot = request.Bytes;
            AcceptAnswer recorded = RecordedRetry(request, binding, snapshot, cancellation);
            if (recorded != null) return recorded;
            FrozenPolicyResolution policy = _terms.Find(binding);
            if (policy == null)
            {
                ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding, 0, null, request.Cut), cancellation);
                if (Late(request.Cut, cancellation) != Outcome.Done) return Accepted(AcceptStatusOf(Late(request.Cut, cancellation)), null, EvidenceRequirement.Required);
                if (read == null || read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Activation == null || read.Snapshot.Activation.Policy == null) return Accepted(HistoryFailure(read), null, EvidenceRequirement.Required);
                policy = read.Snapshot.Activation.Policy;
                _terms.Remember(binding, policy);
            }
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
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return new AcceptAnswer(AcceptStatusOf(loaded.Failure), null, EvidenceRequirement.Required, CandidateRejection.None, loaded.Refusal);
                IntakeDecision decision = _intake.Accept(IntakeViewOf(loaded, binding), terms, request, qualified);
                if (decision.Kind == IntakeDecisionKind.Refused) return Refused(decision.Refusal, CandidateRejection.None);
                ItemSummary item = decision.Proposal.Item;
                if (decision.Kind == IntakeDecisionKind.NoChange) { Outcome late = Late(request.Cut, cancellation); return late == Outcome.Done ? new AcceptAnswer(AcceptStatus.Existing, item.Item, decision.Requirement, CandidateRejection.None, EvidenceRefusal.None) : Accepted(AcceptStatusOf(late), null, EvidenceRequirement.Required); }
                ImmutableArray<ItemQualification> identity = Qualifications();
                if (decision.Proposal.NewPayload)
                {
                    StoreOutcome payload = _store.WritePayload(request.Grant, binding, item.Item.Generation, snapshot, request.Cut, cancellation);
                    if (payload.Status != StoreOutcomeStatus.Committed) return Accepted(AcceptStatusOf(PayloadFailure(payload.Status, request.Cut, cancellation)), null, EvidenceRequirement.Required);
                    identity = ImmutableArray.Create(new ItemQualification(item.Item.ItemId, CandidateKind.Jpeg, qualified.RuleId));
                }
                InventoryDelta delta = Delta(Producers(), ImmutableArray.Create(item), identity, Gaps());
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                if (written != Outcome.Done) return Accepted(AcceptStatusOf(written), null, EvidenceRequirement.Required);
                return new AcceptAnswer(decision.Proposal.NewPayload ? AcceptStatus.Accepted : AcceptStatus.Existing, item.Item, decision.Requirement, CandidateRejection.None, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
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
            IntakeDecision decision;
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return new AcceptAnswer(AcceptStatusOf(loaded.Failure), null, EvidenceRequirement.Required, CandidateRejection.None, loaded.Refusal);
                if (loaded.Record == null) return null;
                decision = _intake.Recorded(IntakeViewOf(loaded, binding), request);
                if (decision == null || decision.Kind != IntakeDecisionKind.NoChange || decision.Proposal == null || decision.Proposal.Item == null) return null;
                if (!QualifiedAsJpeg(loaded.Record, decision.Proposal.Item.Item.ItemId)) return null;
            }
            finally
            {
                _gate.Exit(binding);
            }
            EvidenceReference item = decision.Proposal.Item.Item;
            if (snapshot.Length != item.Length) return null;
            byte[] bytes = new byte[snapshot.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = snapshot[i];
            if (!string.Equals(InventoryFormat.Sha256Hex(bytes), item.Sha256)) return null;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return Accepted(AcceptStatusOf(late), null, EvidenceRequirement.Required);
            return new AcceptAnswer(AcceptStatus.Existing, item, decision.Requirement, CandidateRejection.None, EvidenceRefusal.None);
        }

        private static bool QualifiedAsJpeg(InventoryRecord record, string itemId)
        {
            for (int i = 0; i < record.Qualifications.Length; i++)
            {
                ItemQualification q = record.Qualifications[i];
                if (string.Equals(q.ItemId, itemId)) return q.Kind == CandidateKind.Jpeg && string.Equals(q.RuleId, RepresentationRules.JpegV1RuleId);
            }
            return false;
        }

        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant)) return new GapAnswer(AcceptStatus.Refused, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return new GapAnswer(AcceptStatusOf(Late(request.Cut, cancellation) == Outcome.Cancelled ? Outcome.Cancelled : Outcome.Expired), EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return new GapAnswer(AcceptStatusOf(loaded.Failure), loaded.Refusal);
                IntakeDecision decision = _intake.Gap(IntakeViewOf(loaded, binding), request.Producer, request.Gap);
                if (decision.Kind == IntakeDecisionKind.Refused) return new GapAnswer(AcceptStatus.Refused, decision.Refusal);
                if (decision.Kind == IntakeDecisionKind.NoChange) { Outcome late = Late(request.Cut, cancellation); return new GapAnswer(late == Outcome.Done ? AcceptStatus.Existing : AcceptStatusOf(late), EvidenceRefusal.None); }
                InventoryDelta delta = Delta(Producers(), Items(), Qualifications(), ImmutableArray.Create(decision.Proposal.Gap));
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return new GapAnswer(written == Outcome.Done ? AcceptStatus.Accepted : AcceptStatusOf(written), EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || request.Producer == null || request.BatchSequence < 0 || request.Samples.IsDefault || request.Samples.Length == 0) return SamplesOf(AcceptStatus.Refused, 0, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            int count = request.Samples.Length;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return SamplesOf(AcceptStatusOf(Lapse(request.Cut, cancellation)), 0, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return SamplesOf(AcceptStatusOf(loaded.Failure), 0, loaded.Refusal);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                ProducerSummary recorded = FindProducer(record, request.Producer);
                byte[] body = InventoryFormat.EncodeSeriesBody(recorded != null ? recorded.Producer : request.Producer, request.BatchSequence, request.Samples);
                if (body == null) return SamplesOf(AcceptStatus.Refused, 0, EvidenceRefusal.Invalid);
                Outcome indexed = Index(binding, record, request.Cut, cancellation);
                if (indexed != Outcome.Done) return SamplesOf(AcceptStatusOf(indexed), 0, EvidenceRefusal.None);
                string identity = InventoryFormat.SeriesIdentity(request.Producer, request.BatchSequence);
                string bodyDigest = InventoryFormat.Sha256Hex(body);
                SeriesRecord prior = _series.Recorded(binding, identity);
                if (prior != null)
                {
                    if (!string.Equals(prior.BodyDigest, bodyDigest)) return SamplesOf(AcceptStatus.Refused, 0, EvidenceRefusal.Conflict);
                    Outcome late = Late(request.Cut, cancellation);
                    return late == Outcome.Done ? SamplesOf(AcceptStatus.Existing, prior.Count, EvidenceRefusal.None) : SamplesOf(AcceptStatusOf(late), 0, EvidenceRefusal.None);
                }
                IntakeDecision decision = _intake.Samples(IntakeViewOf(loaded, binding), request.Producer, null, count);
                if (decision.Kind != IntakeDecisionKind.Proposed) return SamplesOf(AcceptStatus.Refused, 0, decision.Kind == IntakeDecisionKind.Refused ? decision.Refusal : EvidenceRefusal.Invalid);
                long acceptedEnd = record.Series == null ? 0 : record.Series.End;
                string previous = record.Series == null ? InventoryFormat.SeriesGenesis(binding) : record.Series.Digest;
                long revision = loaded.Head.Revision + 1;
                byte[] series = InventoryFormat.EncodeSeriesRecord(revision, record.Series == null ? 0 : record.Series.Batches, record.Samples, count, previous, body);
                InventoryCommitStatus appended = _store.AppendSeries(request.Grant, binding, loaded.Head, acceptedEnd, series, request.Cut, cancellation);
                if (appended != InventoryCommitStatus.Committed) return SamplesOf(AcceptStatusOf(AppendFailure(binding, appended, request.Cut, cancellation)), 0, EvidenceRefusal.None);
                var step = new SeriesStep(acceptedEnd + series.Length, InventoryFormat.SeriesRecordDigest(series));
                var delta = new InventoryDelta(Producers(), Items(), Qualifications(), Gaps(), count, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, step);
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                if (written != Outcome.Done) return SamplesOf(AcceptStatusOf(written), 0, EvidenceRefusal.None);
                var tip = new SeriesTail(step.End, record.Series == null ? 1 : record.Series.Batches + 1, step.Digest, revision);
                _series.Extend(binding, record.Series, tip, record.Samples + (long)count, new SeriesRecord(series.Length, revision, count, step.Digest, identity, bodyDigest));
                return SamplesOf(AcceptStatus.Accepted, count, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        // [Constraint] brings SeriesIndex to the record's pinned series: the records from the held prefix's end (or the
        //   series start) to the pinned end are read, verified and chained, and that end's batch count, sample count,
        //   digest and revision must equal the record's. A held prefix that does not continue there is forgotten and
        //   the series verified from its start once. Done; otherwise the index is forgotten and the answer is Expired
        //   or Cancelled by the cut, or Unavailable for a missing, damaged or unreadable series.
        // [Constraint] Cost: the first call for an execution in a process reads and hashes the whole pinned series (an
        //   estimated 1MB per hour of execution); later calls read only records committed since.
        private Outcome Index(ExecutionBinding binding, InventoryRecord record, MonotonicCut cut, CancellationToken cancellation)
        {
            if (record.Series == null)
            {
                _series.Forget(binding);
                return Outcome.Done;
            }
            long samples;
            SeriesTail tip = _series.Tip(binding, out samples);
            Outcome caught = tip != null && tip.End <= record.Series.End ? CatchUp(binding, record, tip, samples, cut, cancellation) : Outcome.Unavailable;
            if (caught == Outcome.Unavailable)
            {
                Outcome late = Late(cut, cancellation);
                caught = late == Outcome.Done ? CatchUp(binding, record, null, 0, cut, cancellation) : late;
            }
            if (caught != Outcome.Done) _series.Forget(binding);
            return caught;
        }

        private Outcome CatchUp(ExecutionBinding binding, InventoryRecord record, SeriesTail tip, long samples, MonotonicCut cut, CancellationToken cancellation)
        {
            SeriesTail at = tip;
            string previous = tip == null ? InventoryFormat.SeriesGenesis(binding) : tip.Digest;
            long revision = tip == null ? 0 : tip.Revision;
            long batch = tip == null ? 0 : tip.Batches;
            long offset = tip == null ? 0 : tip.End;
            long count = samples;
            long end = record.Series.End;
            while (offset < end)
            {
                StoredSeries region = _store.ReadSeries(binding, end, offset, ReadPageBytes, cut, cancellation);
                if (region.Status != StoredSeriesStatus.Found)
                {
                    Outcome late = Late(cut, cancellation);
                    return late != Outcome.Done ? late : Outcome.Unavailable;
                }
                int position = 0;
                while (position < region.Content.Length)
                {
                    SeriesRecord found = InventoryFormat.InspectSeriesRecord(region.Content, position, previous, batch, count, revision);
                    if (found == null) return Outcome.Unavailable;
                    var next = new SeriesTail(offset + found.Length, batch + 1, found.Digest, found.Revision);
                    count += found.Count;
                    _series.Extend(binding, at, next, count, found);
                    at = next;
                    previous = found.Digest;
                    revision = found.Revision;
                    batch++;
                    position += found.Length;
                    offset += found.Length;
                }
            }
            if (count != record.Samples || batch != record.Series.Batches || !string.Equals(previous, record.Series.Digest) || revision != record.Series.Revision) return Outcome.Unavailable;
            return Late(cut, cancellation);
        }

        // [Constraint] an append that did not land: NotPublished is Expired or Cancelled by the cut, otherwise
        //   Unavailable; Stale or Closed admission is StaleAuthority; Conflict is Uncertain, as for a commit, and drops
        //   the writer's record so the next call re-reads; anything else is Unavailable. None of its bytes is accepted.
        private Outcome AppendFailure(ExecutionBinding binding, InventoryCommitStatus status, MonotonicCut cut, CancellationToken cancellation)
        {
            switch (status)
            {
                case InventoryCommitStatus.NotPublished:
                    Outcome end = Late(cut, cancellation);
                    return end == Outcome.Done ? Outcome.Unavailable : end;
                case InventoryCommitStatus.Stale:
                case InventoryCommitStatus.Closed:
                    return Outcome.Stale;
                case InventoryCommitStatus.Conflict:
                    _records.Forget(binding);
                    return Outcome.Uncertain;
                default:
                    _records.Forget(binding);
                    return Outcome.Unavailable;
            }
        }

        private static SamplesAnswer SamplesOf(AcceptStatus status, int recorded, EvidenceRefusal refusal) { return new SamplesAnswer(status, recorded, refusal); }
        // [Constraint] Protocol: AcceptVideoWork: while this activation's frozen terms are not yet held, a JobId the
        //   current record already holds is decided first under the own gate without a history read (equal content
        //   Existing, other content Refused(Conflict)). Otherwise the frozen terms come from FrozenPolicy and, under
        //   the gate, IJobRules.Accept decides on current facts; Proposed commits the job and its new window gaps in
        //   one revision. A read-only Existing classifies the original cut elapsed-first at the answer.
        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || string.IsNullOrEmpty(request.JobId)) return JobOf(AcceptStatus.Refused, null, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return JobOf(AcceptStatusOf(late), null, EvidenceRefusal.None);
            if (_terms.Find(binding) == null)
            {
                JobAnswer recorded = AdmitJob(request, binding, null, true, cancellation);
                if (recorded != null) return recorded;
            }
            AcceptStatus failed;
            FrozenPolicyResolution policy = FrozenPolicy(binding, request.Cut, cancellation, out failed);
            if (policy == null) return JobOf(failed, null, EvidenceRefusal.None);
            return AdmitJob(request, binding, policy.Kind == FrozenPolicyKind.Resolved ? policy.Terms : null, false, cancellation);
        }

        // [Constraint] under the own gate, IJobRules.Accept on the current record; with `recordedOnly`, null (not a
        //   recorded job) unless the record already holds request.JobId.
        private JobAnswer AdmitJob(JobRequest request, ExecutionBinding binding, PolicyTerms terms, bool recordedOnly, CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation)) return JobOf(AcceptStatusOf(Lapse(request.Cut, cancellation)), null, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return JobOf(AcceptStatusOf(loaded.Failure), null, loaded.Refusal);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                if (recordedOnly && FindJob(record, request.JobId) == null) return null;
                JobDecision decision = _jobs.Accept(JobViewOf(record), terms, request);
                if (decision.Kind == JobDecisionKind.Refused) return JobOf(AcceptStatus.Refused, null, decision.Refusal);
                JobSummary job = decision.Proposal.Job;
                if (decision.Kind == JobDecisionKind.NoChange)
                {
                    Outcome late = Late(request.Cut, cancellation);
                    return late == Outcome.Done ? JobOf(AcceptStatus.Existing, job.Job, EvidenceRefusal.None) : JobOf(AcceptStatusOf(late), null, EvidenceRefusal.None);
                }
                var delta = new InventoryDelta(Producers(), Items(), Qualifications(), decision.Proposal.NewGaps, 0, ImmutableArray.Create(job), null, null, ImmutableArray<CleanupDuty>.Empty);
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return written == Outcome.Done ? JobOf(AcceptStatus.Accepted, job.Job, EvidenceRefusal.None) : JobOf(AcceptStatusOf(written), null, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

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
            FrozenPolicyResolution policy = FrozenPolicy(binding, request.Cut, cancellation, out failed);
            if (policy == null) return ProgressOf(failed, null, CandidateRejection.None, EvidenceRefusal.None, 0);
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

        // [Constraint] under the own gate, IJobRules.Progress on the current record; with `recordedOnly` (Completed
        //   step 0) only a NoChange answers, anything else is null and the full path continues. Existing carries the
        //   recorded verified output and, for Processing, the recorded attempt's number.
        private ProgressAnswer Progress(ProgressRequest request, ExecutionBinding binding, QualifiedRepresentation qualified, bool recordedOnly, CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation)) return ProgressOf(AcceptStatusOf(Lapse(request.Cut, cancellation)), null, CandidateRejection.None, EvidenceRefusal.None, 0);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return ProgressOf(AcceptStatusOf(loaded.Failure), null, CandidateRejection.None, loaded.Refusal, 0);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                JobDecision decision = _jobs.Progress(JobViewOf(record), request, qualified);
                if (recordedOnly && decision.Kind != JobDecisionKind.NoChange) return null;
                if (decision.Kind == JobDecisionKind.Refused) return ProgressOf(AcceptStatus.Refused, null, decision.Rejection, decision.Refusal, 0);
                JobSummary job = decision.Proposal.Job;
                if (decision.Kind == JobDecisionKind.NoChange)
                {
                    Outcome late = Late(request.Cut, cancellation);
                    return late == Outcome.Done ? ProgressOf(AcceptStatus.Existing, job.VerifiedOutput, CandidateRejection.None, EvidenceRefusal.None, AttemptNumberOf(job, request))
                        : ProgressOf(AcceptStatusOf(late), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                }
                ItemSummary output = decision.Proposal.Output;
                ImmutableArray<ItemQualification> identity = Qualifications();
                if (output != null)
                {
                    StoreOutcome adopted = _store.AdoptScratch(request.Grant, binding, output.Item.Generation, request.Candidate.ScratchLocator, new ContentBinding(qualified.Length, qualified.Sha256), request.Cut, cancellation);
                    if (adopted.Status == StoreOutcomeStatus.BindingMismatch) return ProgressOf(AcceptStatus.Refused, null, CandidateRejection.BindingMismatch, EvidenceRefusal.QualificationRefused, 0);
                    if (adopted.Status != StoreOutcomeStatus.Committed) return ProgressOf(AcceptStatusOf(PayloadFailure(adopted.Status, request.Cut, cancellation)), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                    identity = ImmutableArray.Create(new ItemQualification(output.Item.ItemId, CandidateKind.Mp4, qualified.RuleId));
                }
                ImmutableArray<CleanupDuty> duties = decision.Proposal.ScratchDuty == null ? ImmutableArray<CleanupDuty>.Empty : ImmutableArray.Create(decision.Proposal.ScratchDuty);
                var delta = new InventoryDelta(Producers(), output == null ? Items() : ImmutableArray.Create(output), identity, Gaps(), 0, ImmutableArray.Create(job), null, null, duties);
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                if (written != Outcome.Done) return ProgressOf(AcceptStatusOf(written), null, CandidateRejection.None, EvidenceRefusal.None, 0);
                return ProgressOf(AcceptStatus.Accepted, job.VerifiedOutput, CandidateRejection.None, EvidenceRefusal.None, AttemptNumberOf(job, request));
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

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
        {
            if (request == null || !ValidGrant(request.Grant) || request.Job == null || request.VerifiedOutput == null || request.Inputs.IsDefault) return RetireOf(RetireInputsStatus.Refused, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return RetireOf(RetireStatusOf(Lapse(request.Cut, cancellation)), EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return RetireOf(RetireStatusOf(loaded.Failure), loaded.Refusal);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                RetentionDecision decision = _retention.Decide(RetentionViewOf(record), request.Job, request.VerifiedOutput, request.Inputs);
                if (decision.Proposal == null) return RetireOf(RetireInputsStatus.Refused, decision.Refusal);
                ImmutableArray<EvidenceReference> eligible = decision.Proposal.Marked;
                EvidenceReference[] retired = new EvidenceReference[0];
                for (int i = 0; i < decision.Proposal.Established.Length; i++) retired = Append(retired, decision.Proposal.Established[i]);
                ItemSummary[] marks = new ItemSummary[0];
                for (int i = 0; i < eligible.Length; i++)
                {
                    ItemSummary item = FindItem(record, eligible[i]);
                    if (item != null && !item.RetirementMarked) marks = Append(marks, new ItemSummary(item.Item, item.Producer, item.Occurrence, item.Uses, true, false));
                }
                if (marks.Length > 0)
                {
                    Outcome marked = Commit(request.Grant, binding, loaded, Delta(Producers(), ImmutableArray.Create(marks), Qualifications(), Gaps()), request.Cut, cancellation);
                    if (marked != Outcome.Done) return RetireOf(RetireStatusOf(marked), EvidenceRefusal.None);
                    loaded = Load(request.Grant, binding, request.Cut, cancellation);
                    if (loaded.Failure != Outcome.Done) return RetireOf(RetireStatusOf(loaded.Failure), loaded.Refusal);
                    record = loaded.Record ?? InventoryRevision.Empty(binding);
                }
                RetentionView view = RetentionViewOf(record);
                ItemSummary[] deleted = new ItemSummary[0];
                EvidenceReference[] owed = new EvidenceReference[0];
                for (int i = 0; i < eligible.Length; i++)
                {
                    StoreOutcome removal = _store.DeletePayload(request.Grant, binding, eligible[i].Generation, request.Cut, cancellation);
                    if (removal.Status == StoreOutcomeStatus.Stale || removal.Status == StoreOutcomeStatus.Closed) return RetireOf(RetireInputsStatus.StaleAuthority, EvidenceRefusal.None);
                    Outcome lapse = Late(request.Cut, cancellation);
                    if (lapse != Outcome.Done) return RetireOf(RetireStatusOf(lapse), EvidenceRefusal.None);
                    bool absent = removal.Status == StoreOutcomeStatus.Committed || removal.Status == StoreOutcomeStatus.AlreadyAbsent;
                    RetentionDecision confirmed = _retention.ConfirmDeletion(view, new RemovalObservation(eligible[i], absent ? RemovalStatus.Absent : RemovalStatus.Unknown, record.Revision));
                    if (confirmed.Proposal == null) return RetireOf(RetireInputsStatus.Refused, confirmed.Refusal);
                    for (int e = 0; e < confirmed.Proposal.Established.Length; e++)
                    {
                        ItemSummary item = FindItem(record, confirmed.Proposal.Established[e]);
                        if (item != null && !item.DeletionEstablished) deleted = Append(deleted, new ItemSummary(item.Item, item.Producer, item.Occurrence, item.Uses, true, true));
                        retired = Append(retired, confirmed.Proposal.Established[e]);
                    }
                    for (int m = 0; m < confirmed.Proposal.Marked.Length; m++) owed = Append(owed, confirmed.Proposal.Marked[m]);
                }
                Outcome end = deleted.Length > 0 ? Commit(request.Grant, binding, loaded, Delta(Producers(), ImmutableArray.Create(deleted), Qualifications(), Gaps()), request.Cut, cancellation)
                    : Late(request.Cut, cancellation);
                if (end != Outcome.Done) return RetireOf(RetireStatusOf(end), EvidenceRefusal.None);
                RetireInputsStatus status = owed.Length == 0 && decision.Kept.Length == 0 ? RetireInputsStatus.Retired : RetireInputsStatus.Partial;
                return new RetireInputsAnswer(status, ImmutableArray.Create(retired), ImmutableArray.Create(owed), decision.Kept, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        // [Constraint] the activation's frozen policy: FrozenTerms, else one IExecutionRead read of this binding,
        //   remembered once Found with a policy. Null, with `failed` set, when the cut lapsed (Expired or Cancelled) or
        //   no Found snapshot gave a policy (HistoryFailure); never re-resolved.
        private FrozenPolicyResolution FrozenPolicy(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation, out AcceptStatus failed)
        {
            failed = AcceptStatus.Unavailable;
            FrozenPolicyResolution policy = _terms.Find(binding);
            if (policy != null) return policy;
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding, 0, null, cut), cancellation);
            Outcome late = Late(cut, cancellation);
            if (late != Outcome.Done)
            {
                failed = AcceptStatusOf(late);
                return null;
            }
            if (read == null || read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Activation == null || read.Snapshot.Activation.Policy == null)
            {
                failed = HistoryFailure(read);
                return null;
            }
            _terms.Remember(binding, read.Snapshot.Activation.Policy);
            return read.Snapshot.Activation.Policy;
        }

        // [Constraint] the record as the job rules see it, under the execution id spelled as recorded.
        private static JobView JobViewOf(InventoryRecord record)
        {
            return new JobView(record.Binding.ExecutionId, record.Revision, record.Items, record.Producers, record.Jobs, record.Gaps, record.Handoff != null, record.Cleanup);
        }

        private static RetentionView RetentionViewOf(InventoryRecord record)
        {
            return new RetentionView(record.Binding.ExecutionId, record.Revision, record.Items, record.Jobs, record.Producers);
        }

        private static JobSummary FindJob(InventoryRecord record, string jobId)
        {
            for (int i = 0; i < record.Jobs.Length; i++) if (string.Equals(record.Jobs[i].Job.JobId, jobId)) return record.Jobs[i];
            return null;
        }

        // [Constraint] the duty's job is recorded Completed or Irrecoverable; a missing job is not terminal.
        private static bool JobTerminal(InventoryRecord record, JobRef job)
        {
            JobSummary recorded = job == null ? null : FindJob(record, job.JobId);
            return recorded != null && (recorded.Disposition == JobDisposition.Completed || recorded.Disposition == JobDisposition.Irrecoverable);
        }

        private static int AttemptNumberOf(JobSummary job, ProgressRequest request)
        {
            return request.Kind == ProgressKind.Processing && job.Attempts != null && job.Attempts.Latest != null ? job.Attempts.Latest.Number : 0;
        }

        private static T[] Append<T>(T[] values, T value)
        {
            T[] copy = new T[values.Length + 1];
            for (int i = 0; i < values.Length; i++) copy[i] = values[i];
            copy[values.Length] = value;
            return copy;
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
        {
            if (request == null || !ValidGrant(request.Grant) || string.IsNullOrEmpty(request.TerminalIdentity)) return HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return HandoffOf(HandoffStatusOf(late), null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (!_gate.Enter(binding, request.Cut, cancellation)) return HandoffOf(HandoffStatusOf(Lapse(request.Cut, cancellation)), null, HandoffOwedReason.None, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return HandoffOf(HandoffStatusOf(loaded.Failure), null, HandoffOwedReason.None, loaded.Refusal);
                if (loaded.Record != null && loaded.Record.Handoff != null) return BoundAlready(loaded.Record.Handoff, request.TerminalIdentity);
            }
            finally
            {
                _gate.Exit(binding);
            }
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding, 0, null, request.Cut), cancellation);
            late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return HandoffOf(HandoffStatusOf(late), null, HandoffOwedReason.None, EvidenceRefusal.None);
            HandoffAnswer durability = Durability(read, binding, request.TerminalIdentity);
            if (durability != null) return durability;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return HandoffOf(HandoffStatusOf(Lapse(request.Cut, cancellation)), null, HandoffOwedReason.None, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return HandoffOf(HandoffStatusOf(loaded.Failure), null, HandoffOwedReason.None, loaded.Refusal);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                if (record.Handoff != null) return BoundAlready(record.Handoff, request.TerminalIdentity);
                HandoffDecision decision = _obligations.HandoffWork(ObligationViewOf(record), request.TerminalIdentity, request.TemporaryFramesRemoved);
                if (decision.Owed != HandoffOwedReason.None || decision.Proposal == null) return HandoffOf(HandoffStatus.Owed, null, decision.Owed, EvidenceRefusal.None);
                Handoff proposal = decision.Proposal;
                var handoff = new Handoff(proposal.TerminalIdentity, proposal.FrozenJobCount, proposal.Work, loaded.Head.Revision + 1, request.Grant.Epoch);
                ImmutableArray<CleanupDuty> duties = decision.TemporaryFrames == null ? ImmutableArray<CleanupDuty>.Empty : ImmutableArray.Create(decision.TemporaryFrames);
                var delta = new InventoryDelta(Producers(), Items(), Qualifications(), Gaps(), 0, ImmutableArray<JobSummary>.Empty, handoff, null, duties);
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return written == Outcome.Done ? HandoffOf(HandoffStatus.Bound, handoff, HandoffOwedReason.None, EvidenceRefusal.None) : HandoffOf(HandoffStatusOf(written), null, HandoffOwedReason.None, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        public SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant)) return SealOf(SealStatus.Refused, null, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            Outcome late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return SealOf(SealStatusOf(late), null, EvidenceRefusal.None);
            SealAnswer established = EstablishedSeal(request, binding, cancellation);
            if (established != null) return established;
            ReadExecutionResult read = _history.ReadExecution(new ReadExecutionRequest(binding, 0, null, request.Cut), cancellation);
            late = Late(request.Cut, cancellation);
            if (late != Outcome.Done) return SealOf(SealStatusOf(late), null, EvidenceRefusal.None);
            if (read != null && (read.Status == ReadExecutionStatus.Expired || read.Status == ReadExecutionStatus.Cancelled)) return SealOf(read.Status == ReadExecutionStatus.Expired ? SealStatus.Expired : SealStatus.Cancelled, null, EvidenceRefusal.None);
            ExecutionSnapshot snapshot = read != null && read.Status == ReadExecutionStatus.Found ? read.Snapshot : null;
            ActivationSnapshot activation = snapshot == null ? null : snapshot.Activation;
            if (activation != null && !InventoryFormat.SameBinding(activation.Binding, binding)) return SealOf(SealStatus.Refused, null, EvidenceRefusal.Conflict);
            if (activation == null || snapshot.Terminal == null || snapshot.RecordingClosure == null)
            {
                SealAnswer meanwhile = EstablishedSeal(request, binding, cancellation);
                return meanwhile ?? NotReady(SealNotReadyReason.SourceUnread);
            }
            if (!_gate.Enter(binding, request.Cut, cancellation)) return SealOf(SealStatusOf(Lapse(request.Cut, cancellation)), null, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return SealOf(SealStatusOf(loaded.Failure), null, loaded.Refusal);
                InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
                if (record.Seal != null) return SealOf(SealStatus.Existing, record.Seal, EvidenceRefusal.None);
                if (record.Handoff != null && !string.Equals(record.Handoff.TerminalIdentity, snapshot.Terminal.Identity)) return SealOf(SealStatus.Refused, null, EvidenceRefusal.Conflict);
                if (activation.Settings == null) return NotReady(SealNotReadyReason.SourceUnread);
                ImmutableArray<PayloadCheck> checks = ImmutableArray<PayloadCheck>.Empty;
                SeriesAssessment series = SeriesAssessment.Present;
                if (Prerequisites(record))
                {
                    checks = Checks(record, binding, request.Cut, cancellation);
                    late = Late(request.Cut, cancellation);
                    if (late != Outcome.Done) return SealOf(SealStatusOf(late), null, EvidenceRefusal.None);
                    series = SeriesCheck(binding, record, request.Cut, cancellation);
                    late = Late(request.Cut, cancellation);
                    if (late != Outcome.Done) return SealOf(SealStatusOf(late), null, EvidenceRefusal.None);
                }
                var execution = new SealedExecution(snapshot.Revision, activation.ExternalReferences, snapshot.Terminal, snapshot.Commands, snapshot.Events);
                SealDecision decision = _obligations.SealReadiness(ObligationViewOf(record), checks, series, execution, activation.Settings, activation.Policy);
                if (decision.Proposal == null) return new SealAnswer(SealStatus.NotReady, null, decision.NotReady, EvidenceRefusal.None);
                Sweep(request.Grant, binding, record, request.Cut, cancellation);
                late = Late(request.Cut, cancellation);
                if (late != Outcome.Done) return SealOf(SealStatusOf(late), null, EvidenceRefusal.None);
                SourceManifest manifest = InventoryFormat.Finalized(decision.Proposal, loaded.Head.Revision + 1);
                var delta = new InventoryDelta(Producers(), RetiredByTheSeal(record, manifest), Qualifications(), Gaps(), 0, ImmutableArray<JobSummary>.Empty, null, manifest, ImmutableArray<CleanupDuty>.Empty);
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return written == Outcome.Done ? SealOf(SealStatus.Sealed, manifest, EvidenceRefusal.None) : SealOf(SealStatusOf(written), null, EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        public CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidGrant(request.Grant) || string.IsNullOrEmpty(request.DutyId)) return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Grant.Binding;
            if (!_gate.Enter(binding, request.Cut, cancellation)) return new CleanupAnswer(CleanupStatusOf(Lapse(request.Cut, cancellation)), EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return new CleanupAnswer(CleanupStatusOf(loaded.Failure), loaded.Refusal);
                CleanupDuty duty = loaded.Record == null ? null : FindDuty(loaded.Record, request.DutyId);
                if (duty == null) return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Invalid);
                if (duty.Done) return new CleanupAnswer(CleanupStatus.Existing, EvidenceRefusal.None);
                if (request.Outcome == CleanupOutcome.Remaining) return new CleanupAnswer(CleanupStatus.Owed, EvidenceRefusal.None);
                if (duty.Kind == CleanupKind.EncoderScratch && !JobTerminal(loaded.Record, duty.Job)) return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Conflict);
                var closed = new CleanupDuty(duty.DutyId, duty.Kind, duty.Job, duty.Locator, true);
                var delta = new InventoryDelta(Producers(), Items(), Qualifications(), Gaps(), 0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray.Create(closed));
                Outcome written = Commit(request.Grant, binding, loaded, delta, request.Cut, cancellation);
                return new CleanupAnswer(written == Outcome.Done ? CleanupStatus.Done : CleanupStatusOf(written), EvidenceRefusal.None);
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidBinding(request.Binding)) return new EvidenceAnswer(EvidenceReadStatus.Refused, null, EvidenceRefusal.Invalid);
            ExecutionBinding binding = request.Binding;
            if (_gate.Acting(binding)) return new EvidenceAnswer(EvidenceReadStatus.Changing, null, EvidenceRefusal.None);
            Loaded loaded = Load(null, binding, request.Cut, cancellation);
            if (loaded.Failure != Outcome.Done) return new EvidenceAnswer(EvidenceReadStatusOf(loaded.Failure), null, loaded.Refusal);
            EvidenceExpectation expected = request.Expected;
            if (loaded.Record == null)
            {
                bool expectsRecords = expected != null && (expected.InventoryRevision > 0 || !expected.Items.IsDefault && expected.Items.Length > 0 || !expected.Jobs.IsDefault && expected.Jobs.Length > 0);
                return new EvidenceAnswer(expectsRecords ? EvidenceReadStatus.Unavailable : EvidenceReadStatus.Absent, null, EvidenceRefusal.None);
            }
            InventoryRecord record = loaded.Record;
            if (expected != null && expected.InventoryRevision > record.Revision) return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, EvidenceRefusal.None);
            var snapshot = new EvidenceSnapshot(record.Revision, record.Seal != null ? EvidenceStage.Sealed : record.Handoff != null ? EvidenceStage.HandoffBound : EvidenceStage.Open,
                record.Producers, record.Items, record.Gaps, Reference(record), record.Jobs, record.Handoff, record.Seal == null ? null : record.Seal.ManifestDigest,
                record.Seal == null ? Completeness.Unknown : record.Seal.Completeness, Missing(record, expected), OpenCleanup(record));
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidBinding(request.Binding) || request.FromIndex < 0 || request.MaxItems <= 0 || !ValidReference(request.Expected)) return SeriesOf(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            ExecutionBinding binding = request.Binding;
            if (_gate.Acting(binding)) return SeriesOf(SeriesReadStatus.Changing, RetainedDataUnavailableReason.None);
            Loaded loaded = Load(null, binding, request.Cut, cancellation);
            if (loaded.Failure == Outcome.Refused) return SeriesOf(SeriesReadStatus.Refused, RetainedDataUnavailableReason.None);
            if (loaded.Failure != Outcome.Done) return SeriesOf(SeriesStatusOf(loaded.Failure), loaded.Failure == Outcome.Unavailable ? RetainedDataUnavailableReason.Storage : RetainedDataUnavailableReason.None);
            InventoryRecord record = loaded.Record ?? InventoryRevision.Empty(binding);
            SampleSeriesReference expected = request.Expected;
            if (expected == null && record.Series == null) return SeriesOf(SeriesReadStatus.Missing, RetainedDataUnavailableReason.None);
            if (expected != null && expected.Count > record.Samples) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            return Scan(binding, record, expected ?? Reference(record), expected == null, request.FromIndex, request.MaxItems, request.Cut, cancellation);
        }

        // [Constraint] one page of the pinned prefix. Every record from the series start is read, hashed and chained
        //   from SeriesGenesis (batch index, first sample index and increasing revision checked) up to the record where
        //   the pinned count is reached, whose chain digest and revision must equal the pinned ones; a live read also
        //   ends exactly at the record's series end. Anything else is Unavailable(DigestMismatch), a missing file
        //   Unavailable(ExpectedDataMissing) and a failed read Unavailable(Storage), never a shorter or empty series.
        //   Cost: each page reads and hashes the whole pinned prefix (about 1MB per hour of execution, an estimate),
        //   holding at most ReadPageBytes or one record, and decodes only the records the page overlaps; the returned
        //   samples are at most `maxItems`.
        private SeriesAnswer Scan(ExecutionBinding binding, InventoryRecord record, SampleSeriesReference pinned, bool live, long fromIndex, int maxItems, MonotonicCut cut, CancellationToken cancellation)
        {
            long total = pinned.Count;
            long from = Math.Min(fromIndex, total);
            MachineSample[] page = new MachineSample[(int)Math.Min(maxItems, total - from)];
            int filled = 0;
            string previous = InventoryFormat.SeriesGenesis(binding);
            long revision = 0;
            long batch = 0;
            long count = 0;
            long offset = 0;
            long end = record.Series == null ? 0 : record.Series.End;
            while (count < total)
            {
                if (offset >= end) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
                StoredSeries region = _store.ReadSeries(binding, end, offset, ReadPageBytes, cut, cancellation);
                if (region.Status != StoredSeriesStatus.Found) return SeriesFailure(region.Status, cut, cancellation);
                int at = 0;
                while (at < region.Content.Length && count < total)
                {
                    SeriesRecord found = InventoryFormat.InspectSeriesRecord(region.Content, at, previous, batch, count, revision);
                    if (found == null) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
                    if (count + found.Count > from && count < from + page.Length)
                    {
                        ImmutableArray<MachineSample> samples = InventoryFormat.SeriesSamples(region.Content, at, found);
                        if (samples.IsDefault) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
                        for (int i = 0; i < samples.Length; i++)
                        {
                            long index = count + i;
                            if (index >= from && index < from + page.Length) page[filled++] = samples[i];
                        }
                    }
                    previous = found.Digest;
                    revision = found.Revision;
                    batch++;
                    count += found.Count;
                    at += found.Length;
                    offset += found.Length;
                }
            }
            if (count != total || !string.Equals(previous, pinned.Sha256) || revision != pinned.Revision || live && offset != end) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            Outcome late = Late(cut, cancellation);
            if (late != Outcome.Done) return SeriesOf(SeriesStatusOf(late), RetainedDataUnavailableReason.None);
            return new SeriesAnswer(SeriesReadStatus.Read, ImmutableArray.Create(page), total, from + filled >= total, RetainedDataUnavailableReason.None);
        }

        // [Constraint] a series read that found no records: a lapse or withdrawal is Expired or Cancelled (elapsed
        //   first); an absent file is ExpectedDataMissing, damage DigestMismatch, a fault Storage.
        private SeriesAnswer SeriesFailure(StoredSeriesStatus status, MonotonicCut cut, CancellationToken cancellation)
        {
            Outcome late = Late(cut, cancellation);
            if (late != Outcome.Done) return SeriesOf(SeriesStatusOf(late), RetainedDataUnavailableReason.None);
            if (status == StoredSeriesStatus.Absent) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            if (status == StoredSeriesStatus.Corrupt) return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            return SeriesOf(SeriesReadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
        }

        // [Constraint] the seal's observation of the record's pinned series: one Scan of the whole pinned prefix with
        //   no page (bytes past the pinned end are not read). Read is Present, ExpectedDataMissing ConfirmedAbsent,
        //   DigestMismatch ConfirmedMismatch, anything else (a failed read, a lapse) Unreadable. Present when no series
        //   is pinned (SealReadiness then does not use it).
        private SeriesAssessment SeriesCheck(ExecutionBinding binding, InventoryRecord record, MonotonicCut cut, CancellationToken cancellation)
        {
            if (record.Series == null) return SeriesAssessment.Present;
            SeriesAnswer scanned = Scan(binding, record, Reference(record), true, 0, 0, cut, cancellation);
            if (scanned.Status == SeriesReadStatus.Read) return SeriesAssessment.Present;
            if (scanned.Status != SeriesReadStatus.Unavailable) return SeriesAssessment.Unreadable;
            if (scanned.Unavailable == RetainedDataUnavailableReason.ExpectedDataMissing) return SeriesAssessment.ConfirmedAbsent;
            return scanned.Unavailable == RetainedDataUnavailableReason.DigestMismatch ? SeriesAssessment.ConfirmedMismatch : SeriesAssessment.Unreadable;
        }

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

        // [Constraint] the series the record pins: its sample count, last chain digest and the revision that committed
        //   it; null while no batch is accepted.
        private static SampleSeriesReference Reference(InventoryRecord record)
        {
            return record.Series == null ? null : new SampleSeriesReference(record.Samples, record.Series.Digest, record.Series.Revision);
        }

        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidBinding(request.Binding) || string.IsNullOrEmpty(request.ManifestDigest)) return new SourceAnswer(SourceStatus.Refused, null);
            Loaded loaded = Load(null, request.Binding, request.Cut, cancellation);
            if (loaded.Failure != Outcome.Done) return new SourceAnswer(SourceStatusOf(loaded.Failure), null);
            SourceManifest seal = loaded.Record == null ? null : loaded.Record.Seal;
            if (seal == null) return new SourceAnswer(SourceStatus.NotSealed, null);
            return string.Equals(seal.ManifestDigest, request.ManifestDigest) ? new SourceAnswer(SourceStatus.Opened, seal) : new SourceAnswer(SourceStatus.Refused, null);
        }

        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        {
            if (request == null || !ValidBinding(request.Binding) || request.Item == null || request.Offset < 0 || request.MaxBytes <= 0) return Payload(PayloadStatus.Refused, RetainedDataUnavailableReason.None);
            ExecutionBinding binding = request.Binding;
            Loaded loaded = Load(null, binding, request.Cut, cancellation);
            if (loaded.Failure != Outcome.Done) return Payload(PayloadStatusOf(loaded.Failure), loaded.Failure == Outcome.Unavailable ? RetainedDataUnavailableReason.Storage : RetainedDataUnavailableReason.None);
            ItemSummary item = loaded.Record == null ? null : FindItem(loaded.Record, request.Item);
            if (item == null) return Payload(PayloadStatus.Missing, RetainedDataUnavailableReason.None);
            if (item.DeletionEstablished) return Payload(PayloadStatus.Retired, RetainedDataUnavailableReason.None);
            EvidenceReference reference = item.Item;
            if (reference.Length < 0 || reference.Length >= int.MaxValue) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            StoredPayload stored = _store.ReadPayload(binding, reference.Generation, 0, reference.Length + 1, request.Cut, cancellation);
            Outcome end = Late(request.Cut, cancellation);
            if (end != Outcome.Done) return Payload(PayloadStatusOf(end), RetainedDataUnavailableReason.None);
            if (stored.Status == StoredPayloadStatus.Absent) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.ExpectedDataMissing);
            if (stored.Status != StoredPayloadStatus.Read) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.Storage);
            if (stored.TotalLength != reference.Length || stored.Bytes.Length != reference.Length || !string.Equals(InventoryFormat.Sha256Hex(stored.Bytes), reference.Sha256)) return Payload(PayloadStatus.Unavailable, RetainedDataUnavailableReason.DigestMismatch);
            long from = Math.Min(request.Offset, reference.Length);
            long count = Math.Min(request.MaxBytes, reference.Length - from);
            byte[] page = new byte[count];
            for (long i = 0; i < count; i++) page[i] = stored.Bytes[from + i];
            return new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(page), reference.Length, reference.Sha256, RetainedDataUnavailableReason.None);
        }

        // [Constraint] the published head and the record folded to it. A writer (grant given) reuses its own record
        //   only when WriterRecords matches the exact grant and that head; a reader always folds [0, head.EndOffset).
        //   Absent is the genesis state with no record; a corrupt, incompatible or unreadable log is Unavailable and a
        //   foreign one Refused(Foreign); a lapse or withdrawal is Expired or Cancelled, elapsed first.
        private Loaded Load(WriterGrant grant, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            InventoryHeadRead head = _store.ReadHead(binding, cut, cancellation);
            if (head.Status == InventoryHeadStatus.Absent) return new Loaded(Outcome.Done, EvidenceRefusal.None, Genesis, null);
            if (head.Status != InventoryHeadStatus.Found) return LoadFailure(head.Status == InventoryHeadStatus.Foreign, cut, cancellation);
            if (grant != null)
            {
                InventoryRecord cached = _records.Find(binding, grant, head.Head);
                if (cached != null) return new Loaded(Outcome.Done, EvidenceRefusal.None, head.Head, cached);
            }
            InventoryRecord record = null;
            InventoryHead at = Genesis;
            while (at.EndOffset < head.Head.EndOffset)
            {
                InventoryRegion page = _store.ReadRegion(binding, head.Head, at.EndOffset, ReadPageBytes, cut, cancellation);
                if (page.Status != InventoryRegionStatus.Found) return LoadFailure(false, cut, cancellation);
                InventoryFold fold = InventoryFormat.Fold(record, at, page.Content, binding);
                if (fold.Status != InventoryFrameStatus.Valid) return LoadFailure(fold.Status == InventoryFrameStatus.Foreign, cut, cancellation);
                record = fold.Record;
                at = fold.End;
            }
            if (!InventoryFormat.SameHead(at, head.Head)) return LoadFailure(false, cut, cancellation);
            if (grant != null) _records.Remember(binding, grant, head.Head, record);
            return new Loaded(Outcome.Done, EvidenceRefusal.None, head.Head, record);
        }

        private Loaded LoadFailure(bool foreign, MonotonicCut cut, CancellationToken cancellation)
        {
            Outcome end = Late(cut, cancellation);
            if (end != Outcome.Done) return new Loaded(end, EvidenceRefusal.None, null, null);
            return foreign ? new Loaded(Outcome.Refused, EvidenceRefusal.Foreign, null, null) : new Loaded(Outcome.Unavailable, EvidenceRefusal.None, null, null);
        }

        // [Constraint] one revision for `delta` on the loaded head. Committed refreshes the writer's own record; one
        //   published after the cut lapsed is Uncertain (established, not denied). NotPublished is Expired or
        //   Cancelled by the cut, otherwise Unavailable. EndedUnestablished and Conflict are Uncertain and drop the
        //   writer's record, so the next call settles by re-reading. Stale or Closed admission is StaleAuthority. A
        //   Corrupt, Foreign or Incompatible head, a NotSubmitted request or a native fault is Unavailable.
        private Outcome Commit(WriterGrant grant, ExecutionBinding binding, Loaded loaded, InventoryDelta delta, MonotonicCut cut, CancellationToken cancellation)
        {
            long revision = loaded.Head.Revision + 1;
            InventoryRecord next = InventoryRevision.Apply(loaded.Record, binding, revision, delta);
            if (next == null) return Outcome.Unavailable;
            byte[] frame = InventoryFormat.EncodeFrame(binding, revision, delta, loaded.Head.TailDigest);
            InventoryCommit commit;
            _gate.MarkActing(binding, true);
            try
            {
                commit = _store.Commit(grant, binding, loaded.Head, frame, cut, cancellation);
            }
            finally
            {
                _gate.MarkActing(binding, false);
            }
            switch (commit.Status)
            {
                case InventoryCommitStatus.Committed:
                    _records.Remember(binding, grant, commit.Head, next);
                    return Late(cut, cancellation) == Outcome.Done ? Outcome.Done : Outcome.Uncertain;
                case InventoryCommitStatus.NotPublished:
                    Outcome end = Late(cut, cancellation);
                    return end == Outcome.Done ? Outcome.Unavailable : end;
                case InventoryCommitStatus.Stale:
                case InventoryCommitStatus.Closed:
                    return Outcome.Stale;
                case InventoryCommitStatus.EndedUnestablished:
                case InventoryCommitStatus.Conflict:
                    _records.Forget(binding);
                    return Outcome.Uncertain;
                default:
                    _records.Forget(binding);
                    return Outcome.Unavailable;
            }
        }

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

        private static IntakeView IntakeViewOf(Loaded loaded, ExecutionBinding binding)
        {
            InventoryRecord record = loaded.Record;
            if (record == null) return new IntakeView(binding.ExecutionId, 0, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, 0, 0, false, ImmutableArray<EvidenceGap>.Empty);
            long bytes = 0;
            int frames = 0;
            for (int i = 0; i < record.Items.Length; i++)
            {
                ItemSummary item = record.Items[i];
                if (!IsFrame(item)) continue;
                bytes += item.Item.Length;
                frames++;
            }
            return new IntakeView(record.Binding.ExecutionId, record.Revision, record.Producers, record.Items, bytes, frames, record.Handoff != null, record.Gaps);
        }

        // [Constraint] a captured frame (any VideoInput or AdmittedStill use) is charged to the frame and byte bounds
        //   once, however many uses it gains, and stays charged after its input is retired.
        private static bool IsFrame(ItemSummary item)
        {
            if (item.Uses.IsDefault) return false;
            for (int i = 0; i < item.Uses.Length; i++)
            {
                if (item.Uses[i].Role == ItemRole.VideoInput || item.Uses[i].Role == ItemRole.AdmittedStill) return true;
            }
            return false;
        }

        private static ProducerSummary FindProducer(InventoryRecord record, ProducerRef producer)
        {
            for (int i = 0; i < record.Producers.Length; i++)
            {
                ProducerRef p = record.Producers[i].Producer;
                if (string.Equals(p.ExecutionId, producer.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(p.ProducerId, producer.ProducerId) && p.Source == producer.Source && p.Generation == producer.Generation) return record.Producers[i];
            }
            return null;
        }

        private static ImmutableArray<EvidenceGap> SharedGaps(InventoryRecord record, ImmutableArray<EvidenceGap> finalGaps)
        {
            if (finalGaps.IsDefault) return ImmutableArray<EvidenceGap>.Empty;
            EvidenceGap[] shared = new EvidenceGap[record.Gaps.Length];
            int count = 0;
            for (int i = 0; i < record.Gaps.Length; i++)
            {
                for (int j = 0; j < finalGaps.Length; j++)
                {
                    if (finalGaps[j] == null || !string.Equals(finalGaps[j].GapId, record.Gaps[i].GapId)) continue;
                    shared[count++] = record.Gaps[i];
                    break;
                }
            }
            EvidenceGap[] exact = new EvidenceGap[count];
            for (int i = 0; i < count; i++) exact[i] = shared[i];
            return ImmutableArray.Create(exact);
        }

        private static ItemSummary FindItem(InventoryRecord record, EvidenceReference wanted)
        {
            for (int i = 0; i < record.Items.Length; i++)
            {
                EvidenceReference e = record.Items[i].Item;
                if (string.Equals(e.ExecutionId, wanted.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(e.ItemId, wanted.ItemId) && e.InventoryRevision == wanted.InventoryRevision
                    && string.Equals(e.Generation, wanted.Generation) && e.Length == wanted.Length && string.Equals(e.Sha256, wanted.Sha256)) return record.Items[i];
            }
            return null;
        }

        // [Constraint] the expected items and jobs this record does not hold exactly, by id: Unavailable expected
        //   records, never silently empty.
        private static ImmutableArray<string> Missing(InventoryRecord record, EvidenceExpectation expected)
        {
            if (expected == null) return ImmutableArray<string>.Empty;
            int items = expected.Items.IsDefault ? 0 : expected.Items.Length;
            int jobs = expected.Jobs.IsDefault ? 0 : expected.Jobs.Length;
            string[] missing = new string[items + jobs];
            int count = 0;
            for (int i = 0; i < items; i++)
            {
                EvidenceReference e = expected.Items[i];
                if (e != null && FindItem(record, e) == null) missing[count++] = e.ItemId;
            }
            for (int i = 0; i < jobs; i++)
            {
                JobRef job = expected.Jobs[i];
                if (job == null) continue;
                bool found = false;
                for (int j = 0; j < record.Jobs.Length && !found; j++) found = string.Equals(record.Jobs[j].Job.JobId, job.JobId);
                if (!found) missing[count++] = job.JobId;
            }
            string[] exact = new string[count];
            for (int i = 0; i < count; i++) exact[i] = missing[i];
            return ImmutableArray.Create(exact);
        }

        private static ImmutableArray<CleanupDuty> OpenCleanup(InventoryRecord record)
        {
            CleanupDuty[] open = new CleanupDuty[record.Cleanup.Length];
            int count = 0;
            for (int i = 0; i < record.Cleanup.Length; i++) if (!record.Cleanup[i].Done) open[count++] = record.Cleanup[i];
            CleanupDuty[] exact = new CleanupDuty[count];
            for (int i = 0; i < count; i++) exact[i] = open[i];
            return ImmutableArray.Create(exact);
        }

        private static bool ValidGrant(WriterGrant grant) { return grant != null && ValidBinding(grant.Binding); }

        private static bool ValidBinding(ExecutionBinding binding)
        {
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.ExecutionId);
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

        // [Constraint] the terminal's durability from one current history read, checked explicitly: a Found snapshot of
        //   this binding naming the requested terminal establishes it (null: proceed); a Found snapshot of another
        //   activation, or naming another terminal, is Refused(Conflict); a Found snapshot without a terminal, Absent
        //   or Changing leaves durability unestablished, Owed(TerminalNotDurable), which never claims that no terminal
        //   was durable; the port's own Expired or Cancelled answers as such; any other answer is Unavailable.
        private static HandoffAnswer Durability(ReadExecutionResult read, ExecutionBinding binding, string terminalIdentity)
        {
            if (read == null) return HandoffOf(HandoffStatus.Unavailable, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (read.Status == ReadExecutionStatus.Expired) return HandoffOf(HandoffStatus.Expired, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (read.Status == ReadExecutionStatus.Cancelled) return HandoffOf(HandoffStatus.Cancelled, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (read.Status == ReadExecutionStatus.Absent || read.Status == ReadExecutionStatus.Changing) return HandoffOf(HandoffStatus.Owed, null, HandoffOwedReason.TerminalNotDurable, EvidenceRefusal.None);
            if (read.Status != ReadExecutionStatus.Found || read.Snapshot == null || read.Snapshot.Activation == null) return HandoffOf(HandoffStatus.Unavailable, null, HandoffOwedReason.None, EvidenceRefusal.None);
            if (!InventoryFormat.SameBinding(read.Snapshot.Activation.Binding, binding)) return HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Conflict);
            if (read.Snapshot.Terminal == null) return HandoffOf(HandoffStatus.Owed, null, HandoffOwedReason.TerminalNotDurable, EvidenceRefusal.None);
            if (!string.Equals(read.Snapshot.Terminal.Identity, terminalIdentity)) return HandoffOf(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Conflict);
            return null;
        }

        // [Constraint] under the own gate: a committed seal answers Existing with its stored manifest; otherwise null.
        //   A failed read answers its own status.
        private SealAnswer EstablishedSeal(SealRequest request, ExecutionBinding binding, CancellationToken cancellation)
        {
            if (!_gate.Enter(binding, request.Cut, cancellation)) return SealOf(SealStatusOf(Lapse(request.Cut, cancellation)), null, EvidenceRefusal.None);
            try
            {
                Loaded loaded = Load(request.Grant, binding, request.Cut, cancellation);
                if (loaded.Failure != Outcome.Done) return SealOf(SealStatusOf(loaded.Failure), null, loaded.Refusal);
                return loaded.Record != null && loaded.Record.Seal != null ? SealOf(SealStatus.Existing, loaded.Record.Seal, EvidenceRefusal.None) : null;
            }
            finally
            {
                _gate.Exit(binding);
            }
        }

        // [Constraint] the seal's sweep of leftovers (Lifetime): every write identity ListWrites finds in this
        //   execution's payloads directory that no committed item's Generation names, a temporary included, is removed
        //   through RemoveUnreferenced. The gate is per composition and activation, so it does not exclude another
        //   writer; safety rests instead on when the sweep runs. It runs only once SealReadiness proposes, so `record`
        //   (folded at the published head) has a bound handoff, every job terminal and every producer retired. From
        //   that state no payload-bearing item can commit again: intake refuses after the handoff, Completed needs a
        //   non-terminal job, and terminal dispositions never revert. A writer that loaded an earlier head fails its
        //   commit on the head conflict, so its payload never becomes named. Each removal takes the grant's write tail,
        //   so a superseded grant removes nothing (Stale). It never blocks the seal: a listing or removal that is not
        //   established leaves that file, which no committed item names and no reader opens. It stops at a lapse or
        //   withdrawal; the caller then answers it.
        private void Sweep(WriterGrant grant, ExecutionBinding binding, InventoryRecord record, MonotonicCut cut, CancellationToken cancellation)
        {
            StoredWrites listed = _store.ListWrites(binding, cut, cancellation);
            if (listed == null || listed.Status != StoredPayloadStatus.Read) return;
            for (int i = 0; i < listed.WriteIdentities.Length; i++)
            {
                if (Named(record, listed.WriteIdentities[i])) continue;
                if (Late(cut, cancellation) != Outcome.Done) return;
                _store.RemoveUnreferenced(grant, binding, listed.WriteIdentities[i], cut, cancellation);
            }
        }

        private static bool Named(InventoryRecord record, string generation)
        {
            for (int i = 0; i < record.Items.Length; i++) if (record.Items[i].Item != null && string.Equals(record.Items[i].Item.Generation, generation)) return true;
            return false;
        }

        // [Constraint] the rule's own prerequisites, checked first so no payload is read for a seal that cannot
        //   proceed.
        private static bool Prerequisites(InventoryRecord record)
        {
            if (record.Handoff == null) return false;
            for (int i = 0; i < record.Jobs.Length; i++) if (record.Jobs[i].Disposition == JobDisposition.Pending || record.Jobs[i].Disposition == JobDisposition.Processing) return false;
            for (int i = 0; i < record.Producers.Length; i++) if (record.Producers[i].Standing != ProducerStanding.Retired) return false;
            return true;
        }

        // [Constraint] the store's observation of every accepted payload whose deletion is not established: Present
        //   (read with the recorded length and digest), ConfirmedMismatch (read, another length or digest),
        //   ConfirmedAbsent (a successful read found no file), Unreadable (the read failed or a length the read cannot
        //   hold).
        private ImmutableArray<PayloadCheck> Checks(InventoryRecord record, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            PayloadCheck[] checks = new PayloadCheck[record.Items.Length];
            int count = 0;
            for (int i = 0; i < record.Items.Length; i++)
            {
                ItemSummary item = record.Items[i];
                if (item.DeletionEstablished) continue;
                EvidenceReference reference = item.Item;
                PayloadAssessment assessment = PayloadAssessment.Unreadable;
                if (reference.Length >= 0 && reference.Length < int.MaxValue)
                {
                    StoredPayload stored = _store.ReadPayload(binding, reference.Generation, 0, reference.Length + 1, cut, cancellation);
                    if (stored.Status == StoredPayloadStatus.Absent) assessment = PayloadAssessment.ConfirmedAbsent;
                    else if (stored.Status == StoredPayloadStatus.Read)
                        assessment = stored.TotalLength == reference.Length && stored.Bytes.Length == reference.Length && string.Equals(InventoryFormat.Sha256Hex(stored.Bytes), reference.Sha256)
                            ? PayloadAssessment.Present : PayloadAssessment.ConfirmedMismatch;
                }
                checks[count++] = new PayloadCheck(reference, assessment);
            }
            PayloadCheck[] exact = new PayloadCheck[count];
            for (int i = 0; i < count; i++) exact[i] = checks[i];
            return ImmutableArray.Create(exact);
        }

        // [Constraint] the inputs the seal entered Retired whose deletion was not yet established: their deletion is
        //   confirmed in the seal's own commit.
        private static ImmutableArray<ItemSummary> RetiredByTheSeal(InventoryRecord record, SourceManifest manifest)
        {
            ItemSummary[] retired = new ItemSummary[record.Items.Length];
            int count = 0;
            for (int i = 0; i < manifest.Entries.Length; i++)
            {
                if (manifest.Entries[i].Payload != SealedPayload.Retired) continue;
                ItemSummary item = FindItem(record, manifest.Entries[i].Item);
                if (item == null || item.DeletionEstablished) continue;
                retired[count++] = new ItemSummary(item.Item, item.Producer, item.Occurrence, item.Uses, item.RetirementMarked, true);
            }
            ItemSummary[] exact = new ItemSummary[count];
            for (int i = 0; i < count; i++) exact[i] = retired[i];
            return ImmutableArray.Create(exact);
        }

        // [Constraint] the record as the obligation rules see it, under the execution id spelled as recorded (an alias
        //   caller never respells a derived or sealed fact), with the series it pins (null before the first accepted
        //   batch, so the O75 baseline reads as never started). The seal verifies the series separately (SeriesCheck).
        private static ObligationView ObligationViewOf(InventoryRecord record)
        {
            return new ObligationView(record.Binding.ExecutionId, record.Revision, record.Producers, record.Items, record.Gaps, record.Jobs, record.Handoff, Reference(record));
        }

        private static CleanupDuty FindDuty(InventoryRecord record, string dutyId)
        {
            for (int i = 0; i < record.Cleanup.Length; i++) if (string.Equals(record.Cleanup[i].DutyId, dutyId)) return record.Cleanup[i];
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

        private sealed class Loaded
        {
            internal Loaded(Outcome failure, EvidenceRefusal refusal, InventoryHead head, InventoryRecord record) { Failure = failure; Refusal = refusal; Head = head; Record = record; }
            internal Outcome Failure { get; }
            internal EvidenceRefusal Refusal { get; }
            internal InventoryHead Head { get; }
            internal InventoryRecord Record { get; }
        }
    }
}
