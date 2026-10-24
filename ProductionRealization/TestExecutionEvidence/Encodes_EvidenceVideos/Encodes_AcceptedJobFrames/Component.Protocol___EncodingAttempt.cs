// ◆ One accepted job's encoding attempt: admission, encode into its own scratch in bounded slices with a machine sample
//   between slices, decode back for the binding, hand the candidate to Maintains_EvidenceInventory, then remove its
//   scratch.
using System;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Per attempt: read the job (Maintains_EvidenceInventory) and the frozen admission terms
    //   (Maintains_ExecutionRecord's activation); acquire the configured exclusion; take a priming SampleMachine on the
    //   scratch volume, then one slice later and after each slice sample again with the attempt's own previous sample
    //   as Previous and Decide, so each decision's CPU covers the actual interval since the last sample (the first
    //   decision waits one slice; a first sample has no CPU interval). Start or resume below the start percent; pause
    //   at or above the pause percent; an unreadable sample or insufficient disk for the maximum output defers. A pause
    //   that outlasts the attempt's cut abandons the session (joined) and records Pending, never Irrecoverable.
    // [Constraint] Lifetime: Scratch: one per job, at the locator derived from the execution and job ids under this
    //   box's scratch root. Before the encoder creates any scratch, RecordWorkProgress(Processing, ScratchLocator) must
    //   answer Accepted or Existing: that commit carries the job's one EncoderScratch CleanupDuty. Uncertain or any
    //   other answer: no scratch is created and the attempt ends (Pending or Uncertain), so no scratch can exist
    //   without a durable owed duty. The duty stays open through Completed (Maintains_EvidenceInventory adopts a copy,
    //   so removing the scratch never touches the adopted output), a rejected or failed adoption, Irrecoverable, a
    //   crash or a lost reply, until RecordCleanup closes it.
    // [Constraint] Protocol: ProcessVideo first reads the job (IEvidenceRead), holding the configured encoder exclusion
    //   for the job. Non-terminal: remove a stale scratch at the job's locator, then the Processing commit, then encode
    //   as above. Terminal (Completed or Irrecoverable, including an earlier Uncertain reply whose commit landed):
    //   never re-encode; when the job's EncoderScratch duty is open, RemoveScratch at its locator and answer the
    //   terminal disposition with the outcome in VideoProcessingAnswer.Scratch, which the reconciliation (holding
    //   IEvidenceFinalization) records with RecordCleanup. After a definite answer in the same attempt (Accepted,
    //   Existing, or a definitive refusal) the scratch is removed the same way. Only this job's locator is ever
    //   removed: no other job's scratch, no adopted output, no accepted input. An irrecoverable outcome (a failed
    //   transformation, invalid durable inputs, or a Completed candidate refused with a content rejection: Malformed,
    //   Truncated or UnsupportedLayout of this deterministic output) reads the clock once where it is observed and
    //   sends RecordWorkProgress(Irrecoverable, JobFailure{bounded reason, omitted bytes, that time}); an unknown reply
    //   resends the same value, and a later attempt that finds the job terminal never records a second one.
    //   BindingMismatch or Changed (a race), and a storage refusal, stay retryable: the job remains Pending or
    //   Processing.
    // [Constraint] Protocol: Attempt opening: holding the configured encoder exclusion and after reading the job
    //   summary, freeze one AttemptOpening (fresh AttemptId, the open attempt read as PredecessorAttemptId, this
    //   process's identity from IOwnedProcessRead's Self) before the first Processing submit, and resend it verbatim on
    //   an unknown reply. A same-job call while the EncodeJobSlot holds an Unfinished native call resumes it and opens
    //   no attempt. An absent Self (this host's identity unreadable at that read) freezes no opening: the attempt
    //   defers like an unreadable sample (Pending, ResourcesUnknown) and opens on a later call.
    // [Constraint] Protocol: Session steps: EncodingAttempt owns its EncodeJobSlot (created in its constructor) and
    //   performs the effect sequence itself: Claim (OtherJob answers Busy), IEncoder.Begin, Hold,
    //   IEncodeSession.EncodeFor slices with a machine sample between slices, then Finalize or Abandon, Note each
    //   answer, and Release once the session answered (never on Unfinished, which leaves the slot holding the same job
    //   for resumption). Carry ProcessVideoRequest.Job unchanged through slot, EncodeJob and EncoderRetirement:
    //   equality includes ExecutionId, never the local job name alone.
    internal sealed class EncodingAttempt : IVideoProcessing, IVideoRetirement
    {
        internal EncodingAttempt(IEncodingAdmission admission, IVideoJobs jobs, IEvidenceRead evidence, IExecutionRead history, IEncoder encoder, IHostObservation observation, IOwnedProcessRead owned, string sampleRoot, TimeProvider time) { throw new NotImplementedException(); }
        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }

        // [Constraint] Protocol: mark retiring (a later ProcessVideo answers Busy and the job stays Pending), then ask
        //   the encoder it received: Retired gives Retired, Owed gives Owed with the acting job, Expired gives Expired.
        //   The EncodeJobSlot keeps the acting job's session and scratch duty; the physical tail stays on
        //   MediaFoundationEncoder's own thread; nothing here waits beyond the cut.
        public VideoRetirement Retire(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
