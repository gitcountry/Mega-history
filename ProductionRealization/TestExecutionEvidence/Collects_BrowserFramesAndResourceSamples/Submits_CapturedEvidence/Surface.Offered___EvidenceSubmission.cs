// ◆ Capture's one submission path to Maintains_EvidenceInventory: windows, stills, gaps and samples, each converging by
//   exact identity.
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
    public interface IEvidenceSubmission
    {
        // [Constraint] Precondition: called under the live grant by CaptureLifecycle and
        //   Samples_MachineAndOwnProcessResources only.
        SubmissionAnswer Register(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: once, after the producer identity is derived and before any other submission; it
        //   does not need an established registration. It fixes the producer, the frozen bound on owed records
        //   (CaptureTerms.MaxOwedRecords) and each record's requirement class from the frozen obligations, so a
        //   degraded capture keeps its local bounds and gaps. Nothing is submitted for the producer, and no acceptance
        //   is claimed, until Register is established; RetireProducer fences the producer at the end whether or not
        //   Register ever succeeded.
        void Begin(SubmissionScope scope);

        // [Constraint] one delivery attempt for a windowed protection: read its frames, AcceptCandidate each with its
        //   occurrence (OccurrenceId = the buffered FrameId, session = its Session, captured = its Source time, held =
        //   its Held, its binding) and a VideoInput use for this window and its trigger class (a frame already accepted
        //   as a still or for another window gains a use, not a second payload), then AcceptVideoWork (exact job id,
        //   the scope's frozen VideoSpecification, one JobWindow of exactly `decided`: its WindowId, From, To and
        //   Clamped, never re-derived from frames, the cap or the last frame). JobRequest carries this trigger class;
        //   JobWindow.Missing carries one CaptureMissing EvidenceGap per frozen read extent in its order, with From/To
        //   unchanged, JobWindow.Missing's identities and the frozen class requirement. Stage/Diagnostics add no count,
        //   cause or meaning and are never parsed for it. AcceptVideoWork commits those gaps atomically with the job;
        //   do not send them separately through RecordGap. Established: every present frame and the job are accepted.
        //   Refused: Maintains_EvidenceInventory definitively refused. NotSubmitted: nothing reached
        //   Maintains_EvidenceInventory. Owed: the finite window admission barrier is pending (nothing sent yet), or a
        //   sent call has an unknown outcome; repeating the same window converges (Existing). Ends no protection.
        WindowDelivery SubmitWindow(WriterGrant grant, FrameProtection window, FrameWindow decided, string triggerId, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass triggerClass, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] accepts the frame with an AdmittedStill use of `still`'s requirement and TriggerClass (the owner
        //   checks both against the frozen terms); its owed-record priority is that requirement. Memory admission
        //   precedes any send; exact occurrence/command/obligation-class retries precede MaxOwedRecords. Done is
        //   durably settled. Owed/Expired retains the exact immutable bytes/identity in PendingSubmissions for retry;
        //   Refused admits nothing and capture records its stable CandidateRefused gap; StaleAuthority sends nothing
        //   and admits no new record. Capacity drops preserve Required-before-Optional and their bounded final
        //   disclosure. No status silently leaves a selected still with neither capture nor submission owning its
        //   delivery.
        SubmissionAnswer SubmitStill(WriterGrant grant, BufferedFrame frame, CommandReference command, EvidenceObligation still, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] records a gap with its own GapId; an unknown reply is retried with the same GapId (Existing if
        //   it had landed); still unknown at retirement, it travels as a final gap with that GapId and is recorded at
        //   most once.
        SubmissionAnswer RecordGap(WriterGrant grant, EvidenceGap gap, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] called by the sampling thread with each tick's sample. Once the registration is established, it
        //   sends the pending samples as one RecordSamples batch on that thread, under the scope's live grant, with a
        //   cut stamped once from this owner's process TimeProvider at each attempt's entry and bounded by one sample
        //   cadence, at most one batch in flight; so the series is stored as the run goes, never held to retirement.
        //   Before registration, or while a batch is in flight, samples stay pending within MaxOwedRecords (the oldest
        //   dropped and counted as a Degraded interval). A batch is formed once (PendingSubmissions.AdmitBatch): its
        //   samples are frozen and it takes the next BatchSequence of the scope's ProducerRef. Every delivery attempt
        //   of that batch sends the same BatchSequence and the same samples, so an attempt whose earlier reply was lost
        //   answers Existing when it had landed; samples queued later never join it. A definitive refusal makes the
        //   batch's interval Degraded. Each sample keeps its own CPU interval, which runs from the loop's previous
        //   sample whether or not that one was stored; the gaps say which intervals are stored. Missed ticks are gaps
        //   of the sampling loop, never a property of the BatchSequence.
        void QueueSamples(ImmutableArray<MachineSample> samples);

        // [Constraint] called by the sampling thread, once per missing-observation fact it established; nonblocking and
        //   local: it sends nothing, and enqueueing is not durable acceptance. After Begin it converts the fact once
        //   into one Degraded EvidenceGap of the scope's resource-series obligation (ResourceSeries, per run, the
        //   scope's Samples requirement): GapId = ValueDigest.Of([producer.ExecutionId, producer.ProducerId,
        //   producer.Source's declared enum name, producer.Generation as invariant base-10, "resource-sampling", the
        //   cause's declared enum name, FirstDue as invariant base-10]), Stage the cause's name, From/To the fact's
        //   From/Finding unchanged (null stays null), and the due interval in fixed bounded Diagnostics, never parsed.
        //   The same fact again is the same GapId and adds nothing. That gap is an owed record within MaxOwedRecords:
        //   Flush makes its delivery attempt under the actual grant and only once registration is established, and one
        //   still unrecorded at RetireProducer travels as a final gap with the same GapId and content; one dropped for
        //   the bound is disclosed there. Before Begin, or once the producer's final gaps are fixed, it is ignored.
        void QueueSamplingGap(ResourceSamplingGap gap);

        // [Constraint] one last attempt for every owed still and gap within the cut, required before optional. A
        //   sample batch whose reply is unknown gets one last attempt with its same BatchSequence and samples; one
        //   still unknown after it becomes a DeliveryUnconfirmed interval (its samples may exist), and samples that
        //   never formed a sent batch become a Degraded interval; both travel as final gaps, coalesced (O75: samples
        //   never block).
        SubmissionAnswer Flush(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Protocol: last call, after Flush. Sends RetireProducer with the final gaps (definitive refusals,
        //   never-submitted records, over-bound and missing capture, still-unknown gap records with their GapIds,
        //   sample intervals). Windows whose delivery is still unknown send nothing: after the fence no further intake
        //   for this producer can arrive, so Maintains_EvidenceInventory's record is definitive about what was
        //   accepted, and required video that never arrived is Incomplete at the obligation assessment from durable
        //   trigger facts. A lost retirement reply is retried with the same final gaps (same GapIds and content) and
        //   answers Existing. Expired, Uncertain or Unavailable changes nothing for a later retry.
        ProducerRetirement RetireProducer(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation);
    }

}
