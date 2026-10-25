// ◆ Evidence submission messages: registration scope, window delivery and producer retirement answers.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] the bound and priority inputs Submits_CapturedEvidence needs, taken by CaptureLifecycle from the
    //   frozen activation.
    public sealed class SubmissionScope
    {
        public SubmissionScope(ProducerRef producer, int maxOwedRecords, EvidenceRequirement samples, WriterGrant grant, System.TimeSpan sampleCadence, VideoSpecification video) { Producer = producer; MaxOwedRecords = maxOwedRecords; Samples = samples; Grant = grant; SampleCadence = sampleCadence; Video = video; }
        public ProducerRef Producer { get; }
        public int MaxOwedRecords { get; }
        public EvidenceRequirement Samples { get; }
        // [Constraint] the live grant fixed at Begin and the frozen cadence: the authority and per-batch cut of sample
        //   batches.
        public WriterGrant Grant { get; }
        public System.TimeSpan SampleCadence { get; }
        // [Constraint] the frozen PolicyTerms.Video that every AcceptVideoWork of this run carries; null when the terms
        //   request no FailureVideo, and then no window is ever submitted as a job.
        public VideoSpecification Video { get; }
    }

    // [Constraint] one formed sample batch: its BatchSequence within the scope's ProducerRef and its frozen samples,
    //   both sent unchanged by every delivery attempt as SamplesRequest.BatchSequence and SamplesRequest.Samples.
    internal sealed class PendingBatch
    {
        internal PendingBatch(long batchSequence, ImmutableArray<MachineSample> samples) { BatchSequence = batchSequence; Samples = samples; }
        internal long BatchSequence { get; }
        internal ImmutableArray<MachineSample> Samples { get; }
    }

    public enum SubmissionStatus { Done, Owed, Refused, StaleAuthority, Expired }

    public sealed class SubmissionAnswer
    {
        internal SubmissionAnswer(SubmissionStatus status, JobRef job, int pending, int dropped) { Status = status; Job = job; Pending = pending; Dropped = dropped; }
        public SubmissionStatus Status { get; }
        public JobRef Job { get; }
        public int Pending { get; }
        public int Dropped { get; }
    }

    public enum WindowDeliveryStatus { Established, Refused, NotSubmitted, Owed, StaleAuthority }

    public sealed class WindowDelivery
    {
        internal WindowDelivery(WindowDeliveryStatus status, JobRef job, EvidenceRefusal refusal, ImmutableArray<FrameWindow> missing) { Status = status; Job = job; Refusal = refusal; Missing = missing; }
        public WindowDeliveryStatus Status { get; }
        public JobRef Job { get; }
        public EvidenceRefusal Refusal { get; }
        public ImmutableArray<FrameWindow> Missing { get; }
    }

    public enum ProducerRetirementStatus { Retired, Existing, Uncertain, Unavailable, Refused, StaleAuthority, Expired }

    public sealed class ProducerRetirement
    {
        internal ProducerRetirement(ProducerRetirementStatus status, int finalGaps) { Status = status; FinalGaps = finalGaps; }
        public ProducerRetirementStatus Status { get; }
        public int FinalGaps { get; }
    }
}
