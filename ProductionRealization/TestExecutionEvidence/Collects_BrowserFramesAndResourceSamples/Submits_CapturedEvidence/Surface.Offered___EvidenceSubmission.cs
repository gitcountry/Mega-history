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
        // [Constraint] Precondition: called under the live grant by CaptureLifecycle only, once per applicable producer
        //   and again for one still owed. Registers exactly one of the Begin-bound identities (the scope's
        //   FrameProducer or ResourceProducer); any other ProducerRef, or a grant of another execution, is Refused with
        //   nothing sent. Each producer's registration is its own fact: Done once Registered or Existing, Owed while
        //   its outcome is unknown, and one producer's registration never authorizes the other's submissions.
        SubmissionAnswer Register(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Precondition: once, after the producer identities are derived and before any other submission;
        //   it needs no established registration. It fixes both producers, the frozen bound on owed records
        //   (CaptureTerms.MaxOwedRecords, one bound and one Required-before-Optional priority shared by both
        //   producers' records) and each record's requirement class from the frozen obligations, so a degraded
        //   capture keeps its local bounds and gaps. Nothing is submitted for a producer, and no acceptance is
        //   claimed, until that producer's Register is established; RetireProducer fences each producer at the end
        //   whether or not its Register ever succeeded. A scope naming another ResourceProducer starts that producer's
        //   own state (BatchSequence 0) and is admitted only once every producer of the earlier scope is retired.
        void Begin(SubmissionScope scope);

        // [Constraint] one delivery attempt for a windowed protection: read its frames, AcceptCandidate each with its
        //   occurrence (OccurrenceId = the buffered FrameId, session = its Session, captured = its Source time, held =
        //   its Held, its binding) and a VideoInput use for this window and `video`'s trigger class (a frame already
        //   accepted as a still or for another window gains a use, not a second payload), then AcceptVideoWork (exact
        //   job id, the scope's frozen VideoSpecification, one JobWindow of exactly `decided`: its WindowId, From, To
        //   and Clamped, never re-derived from frames, the cap or the last frame). `video` is the frozen FailureVideo
        //   obligation CaptureLifecycle selected for the window's trigger class (the scope carries no obligations);
        //   JobRequest carries its trigger class; JobWindow.Missing carries one CaptureMissing EvidenceGap per frozen
        //   read extent in its order, with From/To unchanged, JobWindow.Missing's identities and `video`'s frozen
        //   requirement. Stage/Diagnostics add no count, cause or meaning and are never parsed for it. AcceptVideoWork
        //   commits those gaps atomically with the job; do not send them separately through RecordGap. Established:
        //   every present frame and the job are accepted. Refused: Maintains_EvidenceInventory definitively refused.
        //   NotSubmitted: nothing reached Maintains_EvidenceInventory. Owed: the finite window admission barrier is
        //   pending (nothing sent yet), or a sent call has an unknown outcome; repeating the same window converges
        //   (Existing). Ends no protection. Submitted under the scope's FrameProducer, after its registration is
        //   established (an owed one is attempted first); a scope without one submits no window.
        WindowDelivery SubmitWindow(WriterGrant grant, FrameProtection window, FrameWindow decided, string triggerId, EvidenceObligation video, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] accepts the frame with an AdmittedStill use of `still`'s requirement and TriggerClass (the owner
        //   checks both against the frozen terms); its owed-record priority is that requirement. Memory admission
        //   precedes any send; exact occurrence/command/obligation-class retries precede MaxOwedRecords. Done is
        //   durably settled. Owed/Expired retains the exact immutable bytes/identity in PendingSubmissions for retry;
        //   Refused admits nothing and capture records its stable CandidateRefused gap; StaleAuthority sends nothing
        //   and admits no new record. Capacity drops preserve Required-before-Optional and their bounded final
        //   disclosure. No status silently leaves a selected still with neither capture nor submission owning its
        //   delivery. Submitted under the scope's FrameProducer; a scope without one submits no still.
        SubmissionAnswer SubmitStill(WriterGrant grant, BufferedFrame frame, CommandReference command, EvidenceObligation still, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] records a gap with its own GapId under `producer`, which the caller names explicitly: one of the
        //   Begin-bound identities, in a closed pairing with the gap: ResourceProducer for a ResourceSeries obligation;
        //   FrameProducer for a FailureVideo or VerificationStills obligation, or for one of the four final raw
        //   frame-loss summaries in exactly their existing form (obligation BrowserFrames/Optional/no trigger class,
        //   requirement Optional, kind Degraded, and GapId one of EvidenceGap's canonical full-producer frame-loss ids
        //   of that FrameProducer for Provider/Ordinary, Ingress/Ordinary, Ingress/Cutoff or TemporaryStorage/Ordinary;
        //   Stage and Diagnostics are never read for it). Any other producer or pairing (another or unsupported
        //   obligation source, or another BrowserFrames gap, included) is Refused with nothing sent or retained; an
        //   obligation source is never read as a producer kind. The record's producer is fixed with its
        //   immutable gap when first admitted and never changes on retry. An unknown reply leaves it owed and frozen:
        //   it is retried with the same GapId and bytes by the next QueueSamples course and at Flush (Existing if it
        //   had landed); still unknown at that producer's retirement, it travels as one of its final gaps with that
        //   GapId and is recorded at most once. Once that producer's retirement has fixed its final gaps (its first
        //   RetireProducer, whatever that answered), a new admission for it is Refused with nothing sent or retained,
        //   while an identity it already owes answers Owed (it travels in those final gaps), and an identity already
        //   recorded but no longer owed is also answered Refused there (nothing is sent before the fence is
        //   established); once the retirement is established, a RecordGap is only checked against the inventory, never
        //   retained: an identity recorded there converges as Done, any other is refused.
        SubmissionAnswer RecordGap(WriterGrant grant, ProducerRef producer, EvidenceGap gap, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] called by the sampling thread with each tick's sample, for the scope's ResourceProducer: one
        //   attempt course on that thread under one cut stamped once from this owner's process TimeProvider at entry
        //   and bounded by one sample cadence, every attempt under the scope's live grant and only while that cut has
        //   not lapsed. In order: one same-identity registration attempt for each applicable producer whose
        //   registration is still owed (a definitively refused one is not retried here); one attempt for each owed gap
        //   under its own registered producer, Required before Optional (QueueSamplingGap's facts, RecordGap's gaps of
        //   either producer); then the sample's admission and one RecordSamples batch of the pending samples, at most
        //   one batch in flight. One producer's failure never holds the other's progress. So the series and its gaps
        //   are stored as the run goes, never held to retirement, and once storage accepts again (one lost reply on a
        //   registration or gap included) the slots those records held are freed for the samples, even at a bound of
        //   one. While storage is unestablished, or a batch is in flight, samples stay pending within MaxOwedRecords
        //   (oldest eligible first dropped and counted as a Degraded interval); a sample for every due time is not
        //   promised. A batch is formed once (PendingSubmissions.AdmitBatch): its samples are frozen and it takes the
        //   next BatchSequence of the scope's ResourceProducer. Every delivery attempt of that batch sends the same
        //   BatchSequence and the same samples, so an attempt whose earlier reply was lost answers Existing when it had
        //   landed; samples queued later never join it. A definitive refusal makes the batch's interval Degraded; a
        //   failed or unknown attempt (registration, batch or gap) stays bounded owed work and explicit degradation,
        //   never durable acceptance. Each sample keeps its own CPU interval, which runs from the loop's previous
        //   sample whether or not that one was stored; the gaps say which intervals are stored. Missed ticks are gaps
        //   of the sampling loop, never a property of the BatchSequence.
        void QueueSamples(ImmutableArray<MachineSample> samples);

        // [Constraint] called by the sampling thread, once per missing-observation fact it established; nonblocking:
        //   admission is local, sends nothing itself, and returning is not durable acceptance. After Begin it converts
        //   the fact into one Degraded EvidenceGap of the scope's resource-series obligation (ResourceSeries, per run,
        //   the scope's Samples requirement), owed by ResourceProducer: GapId = ValueDigest.Of([p.ExecutionId,
        //   p.ProducerId, p.Source's declared enum name, p.Generation as invariant base-10, "resource-sampling", the
        //   cause's declared enum name, FirstDue as invariant base-10]) with p that ResourceProducer, Stage the cause's
        //   name, From/To the fact's From/Finding unchanged (null stays null), and the due interval in fixed bounded
        //   Diagnostics, never parsed. A fact continuing an owed one of the same cause that was never attempted (its
        //   FirstDue is exactly where that one's due interval ends) is coalesced into it: same GapId, first From,
        //   summed DueCount, the newest Finding, no further record. Once any attempt for a fact began, its identity and
        //   content are frozen and a continuing interval is a new fact. An owed fact under the same GapId adds nothing.
        //   That gap is an owed record within MaxOwedRecords, delivered by the next QueueSamples attempt course and at
        //   Flush; one still unrecorded at ResourceProducer's retirement travels as a final gap with the same GapId and
        //   content; one dropped for the bound is disclosed there. Before Begin, or once ResourceProducer's final gaps
        //   are fixed, it is ignored.
        void QueueSamplingGap(ResourceSamplingGap gap);

        // [Constraint] the final attempt for every owed still and gap within the cut, required before optional, under
        //   the actual grant: first the same-identity registration of each applicable producer still owed (each on its
        //   own; one failing never holds the other's records), then each record under its own registered producer. A
        //   sample batch whose reply is unknown gets one last attempt with its same BatchSequence and samples; one
        //   still unknown after it becomes a DeliveryUnconfirmed interval (its samples may exist), and samples that
        //   never formed a sent batch become a Degraded interval; both travel as ResourceProducer's final gaps,
        //   coalesced (O75: samples never block). Done only when nothing that Flush promises to deliver remains owed
        //   and every unconfirmed interval is retained for its producer's retirement; otherwise Owed (Done never
        //   certifies delivery of an unconfirmed batch). A grant of another execution is Refused with nothing sent.
        SubmissionAnswer Flush(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Protocol: last call for `producer`, after Flush; `producer` is one of the Begin-bound identities
        //   (any other, or a grant of another execution, is Refused with nothing sent), and the answer is that one
        //   producer's. Sends RetireProducer for it with its own final gaps (definitive refusals, never-submitted
        //   records, over-bound and missing capture, its still-unknown gap records with their GapIds and, for
        //   ResourceProducer, the sample intervals); the other producer's records are neither sent nor fenced by it.
        //   Windows whose delivery is still unknown send nothing: after the fence no further intake for this producer
        //   can arrive, so Maintains_EvidenceInventory's record is definitive about what was accepted, and required
        //   video that never arrived is Incomplete at the obligation assessment from durable trigger facts. A lost
        //   retirement reply is retried with the same final gaps (same GapIds and content) and answers Existing.
        //   Expired, Uncertain or Unavailable changes nothing for a later retry. Every applicable producer is retired
        //   by its own call; no answer for one stands for the other.
        ProducerRetirement RetireProducer(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation);
    }

}
