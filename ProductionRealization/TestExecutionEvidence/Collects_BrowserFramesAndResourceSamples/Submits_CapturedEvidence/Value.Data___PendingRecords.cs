// ◆ The values of owed records that PendingSubmissions keeps and answers: the formed batch, the selected still,
//   record admissions and settlements, and the retirement facts with their coalesced disclosures.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] one selected still owned by submission once SubmitStill admitted it: the exact immutable frame (its
    //   bytes, FrameId, session, source time, held flag and binding), its command and still obligation. Every attempt
    //   sends exactly these; its identity is (FrameId, command, obligation source and class).
    internal sealed class PendingStill
    {
        internal PendingStill(BufferedFrame frame, CommandReference command, EvidenceObligation still) { Frame = frame; Command = command; Still = still; }
        internal BufferedFrame Frame { get; }
        internal CommandReference Command { get; }
        internal EvidenceObligation Still { get; }
    }

    // [Constraint] what admitting one still did: Admitted as owed, AlreadyOwed under its identity (nothing added),
    //   Dropped for MaxOwedRecords (disclosed at retirement), Ignored (no scope, or FrameProducer's final gaps are
    //   fixed and it was not owed).
    internal enum StillAdmission { Admitted, AlreadyOwed, Dropped, Ignored }

    // [Constraint] one formed sample batch: its BatchSequence within the scope's ResourceProducer and its frozen
    //   samples, both sent unchanged by every delivery attempt as SamplesRequest.BatchSequence and
    //   SamplesRequest.Samples.
    internal sealed class PendingBatch
    {
        internal PendingBatch(ProducerRef producer, long batchSequence, ImmutableArray<MachineSample> samples) { Producer = producer; BatchSequence = batchSequence; Samples = samples; }
        // [Constraint] the ResourceProducer the batch was formed under; every attempt sends it, never a later scope's.
        internal ProducerRef Producer { get; }
        internal long BatchSequence { get; }
        internal ImmutableArray<MachineSample> Samples { get; }
    }

    // [Constraint] which Begin-bound producer a record or call belongs to; None names neither.
    internal enum ScopeProducer { None, Frame, Resource }

    // [Constraint] how one delivery attempt of the formed batch ended: Established (Accepted or Existing), Refused
    //   (definitive: its samples become Degraded), Unknown (still owed with the same identity), AuthorityLost
    //   (StaleAuthority: Degraded, and no later batch is sent), Unconfirmed (still unknown after Flush's last
    //   attempt: DeliveryUnconfirmed).
    internal enum BatchSettlement { Established, Refused, Unknown, AuthorityLost, Unconfirmed }

    // [Constraint] what admitting one gap record did: Admitted as owed, AlreadyOwed under its GapId (nothing added),
    //   Merged into the owed sampling fact it continues (no record added), Dropped for MaxOwedRecords (disclosed at
    //   retirement), Ignored (no scope, or that producer's final gaps are fixed).
    internal enum GapAdmission { Admitted, AlreadyOwed, Merged, Dropped, Ignored }

    // [Constraint] samples that will not be stored as recorded batches, coalesced: how many, and the Observed of the
    //   earliest and latest of them in arrival order (each null when that sample carried none). No claim of exact
    //   holes.
    internal sealed class SampleSpan
    {
        internal SampleSpan(int count, ObservationTime from, ObservationTime to) { Count = count; From = from; To = to; }
        internal int Count { get; }
        internal ObservationTime From { get; }
        internal ObservationTime To { get; }
    }

    // [Constraint] owed gap and still records of one producer dropped for MaxOwedRecords, counted per obligation and
    //   requirement.
    internal sealed class DroppedRecords
    {
        internal DroppedRecords(EvidenceObligation obligation, EvidenceRequirement requirement, int count) { Obligation = obligation; Requirement = requirement; Count = count; }
        internal EvidenceObligation Obligation { get; }
        internal EvidenceRequirement Requirement { get; }
        internal int Count { get; }
    }

    // [Constraint] a still still owed at FrameProducer's retirement: Attempted when any delivery attempt began (its
    //   record may exist), otherwise never submitted.
    internal sealed class UndeliveredStill
    {
        internal UndeliveredStill(PendingStill still, bool attempted) { Still = still; Attempted = attempted; }
        internal PendingStill Still { get; }
        internal bool Attempted { get; }
    }

    // [Constraint] one producer's closed owed state at its retirement: its owed gaps (Required first, each class in
    //   admission order), samples never stored (Degraded) and batches whose delivery stays unknown
    //   (DeliveryUnconfirmed), each null when none or not a resource producer, its stills still owed (Required first;
    //   empty except for FrameProducer) and its dropped gap and still records.
    internal sealed class RetirementFacts
    {
        internal RetirementFacts(ImmutableArray<EvidenceGap> owed, SampleSpan degraded, SampleSpan unconfirmed, ImmutableArray<UndeliveredStill> stills, ImmutableArray<DroppedRecords> dropped) { Owed = owed; Degraded = degraded; Unconfirmed = unconfirmed; Stills = stills; Dropped = dropped; }
        internal ImmutableArray<EvidenceGap> Owed { get; }
        internal SampleSpan Degraded { get; }
        internal SampleSpan Unconfirmed { get; }
        internal ImmutableArray<UndeliveredStill> Stills { get; }
        internal ImmutableArray<DroppedRecords> Dropped { get; }
    }
}
