// ◆ Producer, candidate, gap and sample requests and answers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory
{
    public sealed class RegisterProducerRequest
    {
        public RegisterProducerRequest(WriterGrant grant, ProducerRef producer, MonotonicCut cut) { Grant = grant; Producer = producer; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProducerRef Producer { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class RetireProducerRequest
    {
        public RetireProducerRequest(WriterGrant grant, ProducerRef producer, ImmutableArray<EvidenceGap> finalGaps, MonotonicCut cut) { Grant = grant; Producer = producer; FinalGaps = finalGaps; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProducerRef Producer { get; }
        // [Constraint] gaps whose outcome the producer knows, each with its own GapId; an exact retry sends the same
        //   set.
        public ImmutableArray<EvidenceGap> FinalGaps { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ProducerStatus { Registered, Existing, Retired, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class ProducerAnswer
    {
        public ProducerAnswer(ProducerStatus status, int gapsRecorded, EvidenceRefusal refusal) { Status = status; GapsRecorded = gapsRecorded; Refusal = refusal; }
        public ProducerStatus Status { get; }
        public int GapsRecorded { get; }
        public EvidenceRefusal Refusal { get; }
    }

    // [Constraint] one occurrence offered for one use. The requested role, command and window travel in Use; its
    //   Requirement is ignored on input (the owner assigns the frozen requirement and answers it). Equal (producer,
    //   OccurrenceId) with equal binding, capture time, session and held flag and an already recorded equal use answers
    //   Existing; with a new use, the use is added and the answer is Existing for the same item (no second payload, no
    //   second byte charge); with a different binding, capture time, session or held flag, Refused(Conflict).
    public sealed class CandidateRequest
    {
        public CandidateRequest(WriterGrant grant, ProducerRef producer, ImmutableArray<byte> bytes, CandidateKind kind, SourceOccurrence occurrence, ItemUse use, MonotonicCut cut)
        { Grant = grant; Producer = producer; Bytes = bytes; Kind = kind; Occurrence = occurrence; Use = use; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProducerRef Producer { get; }
        public ImmutableArray<byte> Bytes { get; }
        public CandidateKind Kind { get; }
        public SourceOccurrence Occurrence { get; }
        public ItemUse Use { get; }
        public MonotonicCut Cut { get; }
    }

    public enum AcceptStatus { Accepted, Existing, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class AcceptAnswer
    {
        public AcceptAnswer(AcceptStatus status, EvidenceReference item, EvidenceRequirement requirement, CandidateRejection rejection, EvidenceRefusal refusal)
        { Status = status; Item = item; Requirement = requirement; Rejection = rejection; Refusal = refusal; }
        public AcceptStatus Status { get; }
        public EvidenceReference Item { get; }
        public EvidenceRequirement Requirement { get; }
        public CandidateRejection Rejection { get; }
        public EvidenceRefusal Refusal { get; }
    }

    // [Constraint] DeliveryUnconfirmed: a sample batch or record was sent and its reply lost; the data may exist, so
    //   this claims an unconfirmed interval, never missing data. ProducerLost: a later writer retired a producer whose
    //   host died.
    public enum GapKind { SourceNeverStarted, Degraded, CandidateRefused, CaptureMissing, ExpectedRecordMissing, Omitted, DeliveryUnconfirmed, ProducerLost }

    public sealed class EvidenceGap
    {
        public EvidenceGap(string gapId, EvidenceObligation obligation, EvidenceRequirement requirement, GapKind kind, string stage, ObservationTime from, ObservationTime to, string diagnostics)
        { GapId = gapId; Obligation = obligation; Requirement = requirement; Kind = kind; Stage = stage; From = from; To = to; Diagnostics = diagnostics; }
        // [Constraint] chosen by the producer (or the deriving rule). A recorded GapId with equal content is Existing
        //   on retry, never duplicated; changed content is Conflict. The four fixed capture frame-loss groups use ONE
        //   convention: ValueDigest.Of([producer.ExecutionId, producer.ProducerId, producer.Source's declared enum
        //   name, producer.Generation as invariant base-10, "frame-loss", stage's declared enum name, group's declared
        //   enum name]). These are the existing Provider/Ordinary, Ingress/Ordinary, Ingress/Cutoff,
        //   TemporaryStorage/Ordinary groups. The exact ProducerRef, not execution alone or message text, binds a
        //   report. Capture constructs these ids; completeness's Triggers/Assess recompute them from
        //   JobSummary.Producer. A group's absence means observed none only after that SAME producer's first retirement
        //   by Live. Recovery/unknown origin remains unestablished. Stage/obligation/diagnostic text never substitutes
        //   for identity. Codec/seal preserve the ids and exact content.
        public string GapId { get; }
        public EvidenceObligation Obligation { get; }
        public EvidenceRequirement Requirement { get; }
        public GapKind Kind { get; }
        public string Stage { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public string Diagnostics { get; }
    }

    public sealed class GapRequest
    {
        public GapRequest(WriterGrant grant, ProducerRef producer, EvidenceGap gap, MonotonicCut cut) { Grant = grant; Producer = producer; Gap = gap; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProducerRef Producer { get; }
        public EvidenceGap Gap { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class GapAnswer
    {
        public GapAnswer(AcceptStatus status, EvidenceRefusal refusal) { Status = status; Refusal = refusal; }
        public AcceptStatus Status { get; }
        public EvidenceRefusal Refusal { get; }
    }

    // [Constraint] one batch of the producer's cadence series, from ticks admitted within the execution's original
    //   cut; Cut is this batch's own cut and carries no series bound.
    public sealed class SamplesRequest
    {
        public SamplesRequest(WriterGrant grant, ProducerRef producer, long batchSequence, ImmutableArray<MachineSample> samples, MonotonicCut cut) { Grant = grant; Producer = producer; BatchSequence = batchSequence; Samples = samples; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProducerRef Producer { get; }
        // [Constraint] the batch's identity within the whole ProducerRef in the execution binding, nonnegative:
        //   assigned once by the capture submission owner when the batch enters its pending queue and reused, with the
        //   same frozen samples, on every delivery retry; the next batch takes the next sequence. Never derived from
        //   time, content, grant or cut, and never wrapped or reused.
        public long BatchSequence { get; }
        public ImmutableArray<MachineSample> Samples { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class SamplesAnswer
    {
        public SamplesAnswer(AcceptStatus status, int recorded, EvidenceRefusal refusal) { Status = status; Recorded = recorded; Refusal = refusal; }
        public AcceptStatus Status { get; }
        public int Recorded { get; }
        public EvidenceRefusal Refusal { get; }
    }
}
