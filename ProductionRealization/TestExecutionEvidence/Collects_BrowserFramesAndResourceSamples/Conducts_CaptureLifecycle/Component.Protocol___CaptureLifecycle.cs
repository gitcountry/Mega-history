// ◆ Owns one execution's capture from start to retirement: standing, every protection's end and the closing order;
//   reads the frozen terms from the activation.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    // [Constraint] Owns: the capture phase, the single owner's decision to end each protection, owed window deliveries
    //   and the order.
    // [Constraint] Excludes: computing windows (Calculates_FailureWindows), storing frames (ProtectedFrameBuffer),
    //   talking to Maintains_EvidenceInventory (Submits_CapturedEvidence).
    // [Constraint] Protocol: StartCapture: read the frozen activation (exact execution, CaptureTerms, obligations);
    //   derive the producer identities, never allocated, both of generation = the live grant's epoch and under that
    //   one grant: ResourceProducer (execution id, "capture", ResourceSeries) always, for the series' batches and
    //   sampling gaps; FrameProducer (execution id, "capture", BrowserFrames) only when the frozen terms hold a
    //   frame-consuming obligation, for frames, stills, windows and their gaps, else none;
    //   IEvidenceSubmission.Begin(FrameProducer, ResourceProducer, MaxOwedRecords, the series' requirement, grant,
    //   cadence, the frozen PolicyTerms.Video when a FailureVideo obligation exists, else none), which needs no
    //   registration; Register each applicable producer within the cut, each its own step whose answer never stands
    //   for the other's; the resource series always (O75): StartCapture first holds the request's ExecutionCut
    //   (CaptureStanding.HoldExecutionCut); ISeriesControl.Start(cadence, sample root, scope, that held cut
    //   unchanged), never a call's own cut or a new duration. An owed series start retried from any call (StartCapture,
    //   a boundary, a submission or Flush) passes the same held cut, so after its lapse it admits no tick. Media only
    //   when requested: when the frozen terms hold a frame-consuming obligation (FailureVideo or VerificationStills),
    //   ProtectedFrameBuffer.Begin(execution, terms, live grant) and StartFrames(sink); otherwise neither runs, no
    //   protection is ever opened and no media gap is recorded (nothing was requested). Raw full-run frames are not a
    //   supported retained source. Each established step is recorded (CaptureStartSteps). A step that fails or is not
    //   established within the cut (an unreadable activation, a Register answered Unavailable, Uncertain or late, a
    //   frame or series start failure) stays owed and StartCapture answers Degraded: evidence never holds or fails
    //   startup. An owed registration is retried first at each later submission and at Flush with the same identity
    //   (Existing if it had landed); nothing is submitted for a producer until its own registration is established, so
    //   no acceptance is claimed, and records that cannot wait become owed or gaps within their bounds. A retried
    //   StartCapture continues the owed steps. Only a stale grant (StaleAuthority) or another grant while Starting or
    //   Started (Refused) is an authority answer. A frozen resolution that is not Resolved has no terms: no producer,
    //   frame stream or series starts and no cadence or bound is invented, so the O75 series cannot start either;
    //   StartCapture answers Degraded("policy") for every such kind; boundaries answer Released and RetireCapture
    //   answers Retired with nothing owed, so automation never waits. The missing series is the seal's Required
    //   SourceNeverStarted gap, never a silent exemption.
    // [Constraint] Protocol: every media gap capture records (CaptureMissing, CandidateRefused, Degraded) goes through
    //   IEvidenceSubmission.RecordGap(grant, FrameProducer, gap, cut) with the obligation of the FailureVideo or
    //   VerificationStills use it concerns; the four final frame-loss summaries go through it once each, under the
    //   same FrameProducer, in their existing per-run BrowserFrames/Optional form, never relabelled or duplicated per
    //   use; without a FrameProducer no media gap exists. StartCapture answers
    //   CaptureAnswer.FrameProducer as that media association only (null without media), never as registration truth.
    // [Constraint] Protocol: RecordCommandBoundary first reserves TryEnterBoundary(phase); false answers Released with
    //   no effect. After the source cutoff a Start is not admitted (no new protection), while an ending phase of a
    //   protection already opened stays admitted until RetireCapture closes ending admission; its window and still use
    //   its own frozen Observed, clamped to the cutoff, so a late completion of admitted work keeps its endpoint and no
    //   frame after the cutoff enters it. On every exit after admission, a finally returns any protection claim before
    //   ExitBoundary, after the call's actual work returns, including an A32 store tail. The cut remains the original
    //   cut; a timer answer alone never drops ownership. Owed start steps retried inside this call are covered by the
    //   same reservation. No external call is under the gate.
    // [Constraint] Protocol: per admitted CommandRef: Start protects any still/video use that can apply, at their
    //   strongest frozen buffering priority. No use => no protection. OverBound records that use's CaptureMissing gap;
    //   Required may displace Optional protections, which are already Abandoned and owe gaps, never Required ones.
    //   Protected bytes are not evicted. At an ending boundary, take the open protection once and Hold one
    //   PendingBoundary: the original CommandRef/Observed, frames.ReadAdmitted(binding), applicable still obligation
    //   and exact decided FrameWindow/trigger/video obligation. Verification stills apply only to
    //   EndSucceeded/EndFailed verification lines and their frozen class/per-run terms. A failed line's window comes
    //   from FailureWindowBounds.OnEnd once, never a later image or retry. NotPerformed has no use.
    // [Constraint] Precondition (IFrameProtection.TakeDisplaced): before each Protect attempt, call TakeDisplaced and
    //   own or transfer every handle it returns, recording its abandoned uses and gaps within the existing work
    //   bounds; a handle is never dropped or forgotten, and dropping one never makes room. Taking a handle does not by
    //   itself make its gap durable: that gap stays owed until its own record is established or fenced. TakeDisplaced
    //   then Protect is not atomic: an arrival may refill the set in between, and the resulting OverBound is truthful,
    //   never hidden and never a reason to retry without bound (a later bounded attempt may drain again). Protect's
    //   own Displaced list is a separate immediate hand-back, owned the same way, and never reappears in
    //   TakeDisplaced.
    // [Constraint] Precondition (ProtectionStatus): a Protect or Narrow answered Refused was not admitted (before
    //   Begin, after Finish, malformed or foreign input, an unsupported requirement, or a protection that buffer never
    //   issued): it is never recorded as a CaptureMissing or capacity gap and never treated as an ended protection.
    //   Its use is then not protected: when the media start is still owed it records that use's own Degraded gap, and
    //   a malformed or foreign input is a capture defect, never a capacity gap. Only OverBound is a frozen capacity or
    //   priority refusal (its use's CaptureMissing gap), and only AlreadyEnded an issued protection that has ended.
    // [Constraint] Protocol: claim one pending protection before driving it; no gate spans a collaborator. First Still,
    //   then Window, then End; this ordering is per protection, not a global queue. ReadStill uses its frozen
    //   Observed/admitted mark. Read or PartiallyMissing with a selected nearest-before frame (Held is valid):
    //   SubmitStill of that exact immutable frame and selected obligation. Done settles; Owed/Expired transferred the
    //   bytes/identity to PendingSubmissions. Refused transfers nothing: record the stable CandidateRefused gap for
    //   this still use. StaleAuthority sends nothing and takes the existing authority exit. Only an established empty
    //   read records CaptureMissing. Pending, Unavailable, Expired or Cancelled before selection keeps Still pending,
    //   never establishes absence or releases/narrows protection. A gap transferred to submission settles that use even
    //   if its record answer is unknown; its owner retries/finalizes it. Only after Still settles: NarrowToWindow with
    //   the same decided window/mark, then SubmitWindow with the same trigger and class. Established selects
    //   Transferred; Refused selects Abandoned plus CandidateRefused; NotSubmitted selects Abandoned plus Degraded.
    //   Owed preserves Window for exact retry. No window selects Released. Only the claim holder calls End, once at End
    //   after all uses settle. A later boundary re-drives pending courses within its own cut; it never re-selects the
    //   original time, obligation, window or admission mark. Pending requests consume the existing
    //   MaxWindows/protected-byte budget; immutable still/gap records, once transferred, consume MaxOwedRecords at
    //   submission.
    // [Constraint] Protocol: StopCaptureSources, without the execution lifecycle's attempt slot and concurrently with
    //   any call, is a nonblocking request and status: validate the binding; LatchCutoff(the request's cutoff) unless
    //   a cutoff is already latched (the first holds); then call ISeriesControl.Stop() and
    //   IFrameStreamControl.RetireFrames(the latched cutoff), both nonblocking request/status operations, the second
    //   even if the first answers Owed. No gate is held across either call, and neither waits for a source join, a
    //   sample read or hand-off, a provider callback, an admitted boundary, a StartCapture or RetireCapture still
    //   acting (an A32 store call included) or storage, so a held one delays none of it; no cut or token can skip the
    //   requests. After them, progress belongs to the sampling loop's and the frame stream's own lifetimes. A start
    //   step still owed never runs after the latch. Open and pending protections stay as they are: their ending
    //   boundaries and RetireCapture decide them. Answer CutoffLatched=true once latched; Stopped only when both
    //   statuses report joined (SeriesStopAnswer.Stopped or Faulted, FrameRetireStatus.Retired; a Faulted series
    //   ended early at a fault and its loop handed over the missed interval to the close itself, SeriesStopAnswer),
    //   otherwise Owed(Series or Frames); a later call repeats the idempotent requests and so re-reads the statuses.
    // [Constraint] Protocol: RetireCapture holds the execution lifecycle's exclusive attempt slot; it first latches
    //   Retiring and, unless StopCaptureSources already latched one, the request's exact SourceCutoff, then closes all
    //   boundary admission (CloseEndingAdmission). Later boundary calls answer Released with no effect; pending Start
    //   cannot publish/restart a source. Answer CutoffLatched=true on EVERY subsequent answer, whatever its Status
    //   (including Expired/Cancelled). Call ISeriesControl.Stop() and RetireFrames(cutoff), both nonblocking, in the
    //   same attempt even if one answers Owed (after StopCaptureSources a repeat only re-reads their status). Both
    //   requests precede any wait for admitted boundary calls: a held call may require provider shutdown to return.
    //   Neither request does storage work on this thread. ExecutionLifecycle issues browser/provider retirement
    //   whenever CutoffLatched, regardless of Status. Read both actual source joins from those statuses, never by a
    //   waiting join: Owed(Series or Frames) while either is unjoined (a Faulted series is joined), and a later attempt
    //   re-reads it, while the source's own lifetime makes the progress; RetireCapture's own Expired or Cancelled never
    //   withdraws a requested source stop. Observe CaptureStanding.BoundariesActing == 0. While any admitted boundary
    //   still acts, Owed(CaptureCalls): no Flush, producer fence, unresolved End or Finish, even when that call holds
    //   no claim yet. Once all three joins are established, boundary admission stays closed and the lifecycle slot
    //   excludes another Start/Retire driver. Decide EVERY remaining Open protection, including an Open or Pending
    //   standing left by a pre-latch call finishing after the latch, by the request's Terminal: an established terminal
    //   (Succeeded included) applies the original terminal basis/class/window rule (Terminal.Basis as trigger source,
    //   TerminalClass for the requirement); with Terminal null the protection ends Unresolved with no window, trigger,
    //   success release or gap, because no ending or obligation of its command was established, and is counted in
    //   WindowsUnresolved. Pending courses of boundaries admitted before the latch keep their own established facts and
    //   are re-driven either way; accepted windows, jobs and known facts stand. No trailing footage. Then re-drive each
    //   pending course, Still before Window; all admitted JPEG marks are now processed. Every exit releases its claim,
    //   retaining the immutable stage for a fresh bounded attempt; no gate spans a collaborator. Final Unavailable
    //   records Degraded(temporary-read-unavailable) for that still's requirement, never claims no frame. Final
    //   Expired/Cancelled answers that attempt and preserves the pending use for a fresh bounded retirement attempt; it
    //   never waits for evidence recovery. An acting temporary native read keeps its actual tail/join owed. Then Flush.
    //   Merge final Provider/Ingress Ordinary/Ingress Cutoff FrameRetireAnswer.Losses and protection.Losses
    //   (TemporaryStorage) into at most four final Optional Degraded BrowserFrames gaps, one per fixed stage/group, no
    //   raw full-run retention. Their stable GapIds use EvidenceGap's one full-producer frame-loss convention over
    //   FrameProducer. Complete source envelopes use Gap.From/To; otherwise SourceKnown=false with actual receipt
    //   brackets and partial known extent disclosed in bounded diagnostics. Counts, count/extent completeness, reason
    //   bits and omitted-stage bytes are rendered in fixed bounded form; no growing text. These final summaries carry
    //   no claim of exact holes. Inventory's assessment derives applicable Required/Optional window coverage from the
    //   already durable jobs; capture retains no historical window list or per-frame loss ledger. RetireProducer(grant,
    //   p, cut) for each applicable producer p (ResourceProducer always, FrameProducer when media was requested), each
    //   with its own identical final gaps also when its registration was never confirmed; an unknown/late reply for
    //   either leaves Owed(Producer) and is retained for that producer alone, never mutates a sent gap, and one
    //   producer's Retired or Existing never stands for the other. Only after FrameProducer's fence: end only remaining
    //   claimed Window-owed protections Unresolved, then Finish. Retired only after all joins, every applicable
    //   producer's fence and temporary operations settled; FailedDeferred files remain later-writer cleanup. A
    //   no-terms/no-media run follows the existing honest gap/no-source rules and invents no frame loss or new
    //   obligation.
    // [Constraint] Protocol: process loss: protections end with the host and its pending native I/O ends with the
    //   process. Accepted frames and jobs are durable. A later writer retires each surviving producer (ProducerLost)
    //   and removes this execution's temporary directory under its Recovery grant (ITemporaryFrameCleanup).

    internal sealed class CaptureLifecycle : ICaptureControl
    {
        private readonly IFrameProtection _protection;
        private readonly IFrameSink _sink;
        private readonly IWindowFrames _windowFrames;
        private readonly IWindowRules _windows;
        private readonly IEvidenceSubmission _submission;
        private readonly ISeriesControl _series;
        private readonly IFrameStreamControl _frames;
        private readonly IInvocationRead _invocations;
        private readonly IAuthorityRead _authority;
        private readonly string _sampleRoot;
        private readonly TimeProvider _time;

        // [Constraint] inert: stores the received collaborators and options; no I/O, call or started work.
        internal CaptureLifecycle(IFrameProtection protection, IFrameSink sink, IWindowFrames windowFrames, IWindowRules windows, IEvidenceSubmission submission, ISeriesControl series, IFrameStreamControl frames, IInvocationRead invocations, IAuthorityRead authority, string sampleRoot, TimeProvider time)
        {
            _protection = protection;
            _sink = sink;
            _windowFrames = windowFrames;
            _windows = windows;
            _submission = submission;
            _series = series;
            _frames = frames;
            _invocations = invocations;
            _authority = authority;
            _sampleRoot = sampleRoot;
            _time = time;
        }

        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request) { throw new NotImplementedException(); }
    }
}
