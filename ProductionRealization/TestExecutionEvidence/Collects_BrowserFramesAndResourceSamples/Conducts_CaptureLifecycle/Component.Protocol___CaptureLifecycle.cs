// ◆ Owns one execution's capture from start to retirement: standing, every protection's end and the closing order;
//   reads the frozen terms from the activation.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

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
    //   a boundary, a submission or Flush) passes the same held cut, so after its lapse it admits no tick. A series
    //   whose Start attempt failed and a later attempt started keeps its schedule from that actual start, and the
    //   failed start is disclosed once by its late-start ResourceSeries gap (RecordLateSeriesStart). Media only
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
    //   frame after the cutoff enters it. Every such time (Start, ending, cutoff) enters as its frame-membership
    //   coordinate (Represented), so a receipt-only host reading windows the frames it protects. On every exit after
    //   admission, a finally returns any protection claim and removes the call's own Start publication entry before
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
    // [Constraint] Precondition (IFrameProtection.TakeDisplaced): before each Protect attempt, before an ending
    //   boundary takes its open protection, and at retirement after the joins and before any open protection is
    //   decided, call TakeDisplaced and own or transfer every handle it returns, recording its abandoned uses and gaps
    //   within the existing work bounds: a displaced open protection becomes its command's unprotected standing
    //   (CaptureMissing, stage displaced), recorded when an ending boundary or an established terminal decides its use
    //   and never counted Unresolved; a displaced pending course records CaptureMissing (displaced) for each use it
    //   had not settled. A handle is never dropped or forgotten, and dropping one never makes room. Taking a handle
    //   does not by itself make its gap durable: that gap stays owed until its own record is established or fenced.
    //   TakeDisplaced then Protect is not atomic: an arrival may refill the set in between, and the resulting OverBound
    //   is truthful, never hidden and never a reason to retry without bound (a later bounded attempt may drain again).
    //   Protect's own Displaced list is a separate immediate hand-back, owned the same way, and never reappears in
    //   TakeDisplaced. Either hand-back can reach a handle another boundary obtained but has not yet published: a
    //   handle displaced before its publication is published as displaced (the unprotected standing above), never
    //   as an open protection.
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

    // [Constraint] Protocol: identities and gaps capture derives are CaptureRecords' (a use's gap is stable per
    //   obligation and command, so a retry converges). A Start left unprotected (OverBound, or Refused while the media
    //   start is owed) records its use's gap only once an ending boundary or an established terminal decides which use
    //   applies (UnprotectedCommand); with neither nothing was owed and nothing is recorded.
    internal sealed class CaptureLifecycle : ICaptureControl
    {
        private const string CaptureProducerId = "capture";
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
        private readonly CaptureStanding _standing = new CaptureStanding();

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

        public CaptureAnswer StartCapture(StartCaptureRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            WriterGrant grant = request.Grant;
            CaptureFacts facts = _standing.Facts;
            if (grant == null || grant.Binding == null || (facts != null && !SameGrant(facts.Grant, grant))) return new CaptureAnswer(CaptureStatus.Refused, null, null);
            if (cancellation.IsCancellationRequested) return new CaptureAnswer(CaptureStatus.Cancelled, facts == null ? null : facts.FrameProducer, null);
            if (Stale(grant, request.Cut, cancellation)) return new CaptureAnswer(CaptureStatus.StaleAuthority, null, null);
            _standing.HoldExecutionCut(request.ExecutionCut);
            if (facts == null) facts = ReadFacts(grant, request.Scope, request.Cut, cancellation);
            if (facts == null) return new CaptureAnswer(CaptureStatus.Degraded, null, "activation");
            if (facts.Terms == null) return new CaptureAnswer(CaptureStatus.Degraded, null, "policy");
            if (_standing.Phase == CapturePhase.Idle) _standing.Move(CapturePhase.Starting, CaptureOwedStage.None);
            bool stale;
            string owed = Continue(facts, request.Cut, cancellation, out stale);
            if (stale) return new CaptureAnswer(CaptureStatus.StaleAuthority, null, null);
            if (owed != null) return new CaptureAnswer(CaptureStatus.Degraded, facts.FrameProducer, owed);
            if (!_standing.TryPublishStarted()) return new CaptureAnswer(CaptureStatus.Degraded, facts.FrameProducer, "cutoff");
            return new CaptureAnswer(CaptureStatus.Started, facts.FrameProducer, null);
        }

        public BoundaryAnswer RecordCommandBoundary(BoundaryRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (!_standing.TryEnterBoundary(request.Phase)) return new BoundaryAnswer(BoundaryStatus.Released, null, null);
            object publication = null;
            try
            {
                CaptureFacts facts = _standing.Facts;
                if (facts == null || facts.Terms == null) return new BoundaryAnswer(BoundaryStatus.Released, null, null);
                if (!SameGrant(facts.Grant, request.Grant) || request.Command == null
                    || !string.Equals(request.Command.ExecutionId, facts.Grant.Binding.ExecutionId, StringComparison.OrdinalIgnoreCase))
                    return new BoundaryAnswer(BoundaryStatus.Degraded, null, "grant");
                bool stale;
                Continue(facts, request.Cut, cancellation, out stale);
                if (stale) return new BoundaryAnswer(BoundaryStatus.Degraded, null, "authority");
                if (facts.FrameProducer == null) return new BoundaryAnswer(BoundaryStatus.Released, null, null);
                if (request.Phase == BoundaryPhase.Start) return Protect(facts, request, ref publication, cancellation);
                BoundaryAnswer answer = Close(facts, request, cancellation);
                Redrive(facts, request.Command, request.Cut, cancellation);
                return answer;
            }
            finally
            {
                _standing.Published(publication);
                _standing.ExitBoundary();
            }
        }

        public CaptureStopAnswer StopCaptureSources(StopCaptureSourcesRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Binding == null) throw new ArgumentException("The early source stop names the execution's binding.", nameof(request));
            CaptureFacts facts = _standing.Facts;
            if (facts != null && !SameBinding(facts.Grant.Binding, request.Binding)) return new CaptureStopAnswer(CaptureStopStatus.Refused, CaptureOwedStage.None, _standing.CutoffLatched);
            _standing.LatchCutoff(request.Cutoff);
            ExecutionBinding binding = facts == null ? request.Binding : facts.Grant.Binding;
            SeriesStopAnswer series = _series.Stop();
            FrameRetireAnswer frames = _frames.RetireFrames(new RetireFramesRequest(binding, _standing.Cutoff));
            if (series == SeriesStopAnswer.Owed) return new CaptureStopAnswer(CaptureStopStatus.Owed, CaptureOwedStage.Series, true);
            if (frames == null || frames.Status != FrameRetireStatus.Retired) return new CaptureStopAnswer(CaptureStopStatus.Owed, CaptureOwedStage.Frames, true);
            return new CaptureStopAnswer(CaptureStopStatus.Stopped, CaptureOwedStage.None, true);
        }

        public RetireCaptureAnswer RetireCapture(RetireCaptureRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (_standing.Phase == CapturePhase.Retired) return Retire(RetireCaptureStatus.Retired, CaptureOwedStage.None, 0);
            CaptureFacts facts = _standing.Facts;
            WriterGrant grant = request.Grant;
            if (grant == null || grant.Binding == null || (facts != null && !SameGrant(facts.Grant, grant))) return Retire(RetireCaptureStatus.StaleAuthority, CaptureOwedStage.None, 0);
            if (cancellation.IsCancellationRequested) return Retire(RetireCaptureStatus.Cancelled, _standing.Owed, 0);
            if (Stale(grant, request.Cut, cancellation)) return Retire(RetireCaptureStatus.StaleAuthority, _standing.Owed, 0);
            _standing.Move(CapturePhase.Retiring, CaptureOwedStage.None);
            _standing.LatchCutoff(request.SourceCutoff);
            _standing.CloseEndingAdmission();
            ExecutionBinding binding = grant.Binding;
            SeriesStopAnswer series = _series.Stop();
            FrameRetireAnswer frames = _frames.RetireFrames(new RetireFramesRequest(binding, _standing.Cutoff));
            if (series == SeriesStopAnswer.Owed) return Owe(CaptureOwedStage.Series, 0);
            if (frames == null || frames.Status != FrameRetireStatus.Retired) return Owe(CaptureOwedStage.Frames, 0);
            if (_standing.BoundariesActing > 0) return Owe(CaptureOwedStage.CaptureCalls, 0);
            if (facts == null || facts.Terms == null || (_standing.Established & CaptureStartSteps.Begun) == 0) return Finish(request.Cut, cancellation);
            bool media = facts.FrameProducer != null;
            if (!_standing.Fencing)
            {
                RetireCaptureStatus? ended = Deliver(facts, request, frames, media, cancellation);
                if (ended == RetireCaptureStatus.Owed) return Owe(CaptureOwedStage.Producer, 0);
                if (ended.HasValue) return Retire(ended.Value, CaptureOwedStage.None, 0);
                _standing.BeginFencing();
            }
            int finalGaps = 0;
            ProducerRetirementStatus frameFence = media ? Fence(grant, facts.FrameProducer, request.Cut, cancellation, ref finalGaps) : ProducerRetirementStatus.Retired;
            ProducerRetirementStatus resourceFence = Fence(grant, facts.ResourceProducer, request.Cut, cancellation, ref finalGaps);
            if (frameFence == ProducerRetirementStatus.StaleAuthority || resourceFence == ProducerRetirementStatus.StaleAuthority)
                return Retire(RetireCaptureStatus.StaleAuthority, CaptureOwedStage.None, 0);
            _standing.Settled(finalGaps, 0);
            bool frameFenced = Fenced(frameFence);
            if (frameFenced && media) EndUnresolved();
            if (!frameFenced || !Fenced(resourceFence)) return Owe(CaptureOwedStage.Producer, 0);
            return Finish(request.Cut, cancellation);
        }

        // [Constraint] retirement's delivery part, after the joins and before any fence: take every displaced handle
        //   first (the buffer has ended them; none is decided or counted as open), then decide every open protection
        //   and unprotected command by the request's Terminal, one at a time and each still owned until its own Hold or
        //   End, give each pending course one last bounded drive (Still before Window), Flush, then record the final
        //   frame-loss summaries. Answers the attempt's own ending (StaleAuthority, Expired or Cancelled; the pending
        //   stage is preserved for a fresh attempt), Owed while the late-start gap is still capture-owned after a
        //   throwing hand-off, or null to go on to the fences. No producer is fenced before that gap is handed over.
        private RetireCaptureStatus? Deliver(CaptureFacts facts, RetireCaptureRequest request, FrameRetireAnswer frames, bool media, CancellationToken cancellation)
        {
            if (media)
            {
                Drain();
                long mark = _frames.ReadAdmitted(facts.Grant.Binding);
                foreach (FrameProtection open in _standing.OpenProtections()) DecideAtCutoff(facts, request, open, mark, cancellation);
                foreach (UnprotectedCommand unprotected in _standing.UnprotectedCommands()) UnprotectedAtCutoff(facts, request, unprotected, cancellation);
                foreach (FrameProtection pending in _standing.Pending())
                {
                    CourseOutcome outcome = Drive(facts, pending, request.Cut, cancellation, true);
                    if (outcome.Step == CourseStep.AuthorityLost) return RetireCaptureStatus.StaleAuthority;
                    if (outcome.Step == CourseStep.Expired) return RetireCaptureStatus.Expired;
                    if (outcome.Step == CourseStep.Cancelled) return RetireCaptureStatus.Cancelled;
                }
            }
            if (!RecordLateSeriesStart(facts, request.Cut, cancellation)) return RetireCaptureStatus.Owed;
            SubmissionAnswer flushed = _submission.Flush(request.Grant, request.Cut, cancellation);
            SubmissionStatus flush = flushed == null ? SubmissionStatus.Owed : flushed.Status;
            if (flush == SubmissionStatus.StaleAuthority) return RetireCaptureStatus.StaleAuthority;
            if (flush == SubmissionStatus.Expired) return RetireCaptureStatus.Expired;
            if (!media) return null;
            foreach (EvidenceGap loss in CaptureRecords.FrameLossGaps(facts.FrameProducer, frames.Losses, _protection.Losses()))
            {
                SubmissionAnswer recorded = _submission.RecordGap(request.Grant, facts.FrameProducer, loss, request.Cut, cancellation);
                if (recorded != null && recorded.Status == SubmissionStatus.StaleAuthority) return RetireCaptureStatus.StaleAuthority;
            }
            return null;
        }

        // [Constraint] performs every owed start step this caller can reserve, each its own step and only before the
        //   latch: Begin first (it needs no registration), then each applicable producer's Register, then (with media)
        //   the buffer's Begin and StartFrames, then the series start with the held execution cut. A step that throws
        //   or is not established stays owed (evidence never fails startup). Closed series admission is resolved
        //   separately from actual SeriesStarted and is never retried. Answers the first owed stage's name, or the
        //   resolved series-closed degradation, or null once all steps started; `stale` on StaleAuthority registration.
        private string Continue(CaptureFacts facts, MonotonicCut cut, CancellationToken cancellation, out bool stale)
        {
            stale = false;
            PolicyTerms terms = facts.Terms;
            bool media = facts.FrameProducer != null;
            if (_standing.TryBeginStep(CaptureStartSteps.Begun))
            {
                bool reached = false;
                try
                {
                    _submission.Begin(new SubmissionScope(facts.FrameProducer, facts.ResourceProducer, terms.Capture.MaxOwedRecords, facts.Samples, facts.Grant, terms.Capture.SampleCadence, FrameUses.Footage(terms) ? terms.Video : null));
                    reached = true;
                }
                catch (Exception)
                {
                    reached = false;
                }
                finally
                {
                    _standing.EndStep(CaptureStartSteps.Begun, reached);
                }
            }
            if ((_standing.Established & CaptureStartSteps.Begun) == 0) return "submission";
            if (_standing.TryBeginStep(CaptureStartSteps.Registered))
            {
                bool reached = true;
                try
                {
                    ProducerRef[] producers = { facts.ResourceProducer, facts.FrameProducer };
                    foreach (ProducerRef producer in producers)
                    {
                        if (producer == null) continue;
                        if (Ended(cut, cancellation))
                        {
                            reached = false;
                            break;
                        }
                        SubmissionAnswer registered = _submission.Register(facts.Grant, producer, cut, cancellation);
                        SubmissionStatus status = registered == null ? SubmissionStatus.Owed : registered.Status;
                        if (status == SubmissionStatus.StaleAuthority) stale = true;
                        if (status != SubmissionStatus.Done) reached = false;
                        if (stale) break;
                    }
                }
                catch (Exception)
                {
                    reached = false;
                }
                finally
                {
                    _standing.EndStep(CaptureStartSteps.Registered, reached);
                }
            }
            if (stale) return "authority";
            if (media && _standing.TryBeginStep(CaptureStartSteps.FramesStarted))
            {
                bool reached = false;
                try
                {
                    BufferBegin begun = _protection.Begin(new CaptureScope(facts.Grant.Binding, terms.Capture, facts.Grant));
                    if (begun != null && (begun.Status == BufferBeginStatus.Begun || begun.Status == BufferBeginStatus.Existing))
                    {
                        FrameBounds bounds = new FrameBounds(terms.Capture.MaxJpegBytes, terms.Capture.FrameWidth, terms.Capture.FrameHeight, terms.Capture.FrameCadence, terms.Capture.JpegQuality);
                        FrameControlAnswer started = _frames.StartFrames(new StartFramesRequest(facts.Grant.Binding, bounds, cut), _sink, cancellation);
                        reached = started != null && started.Status == FrameControlStatus.Started;
                    }
                }
                catch (Exception)
                {
                    reached = false;
                }
                finally
                {
                    _standing.EndStep(CaptureStartSteps.FramesStarted, reached);
                }
            }
            if (_standing.TryBeginStep(CaptureStartSteps.SeriesStarted))
            {
                bool reached = false;
                try
                {
                    SeriesStartAnswer started = _series.Start(terms.Capture.SampleCadence, _sampleRoot, facts.Scope, _standing.ExecutionCut);
                    reached = started == SeriesStartAnswer.Started;
                    if (started == SeriesStartAnswer.Closed) _standing.Reached(CaptureStartSteps.SeriesClosed);
                }
                catch (Exception)
                {
                    reached = false;
                    _standing.SeriesStartFailed();
                }
                finally
                {
                    _standing.EndStep(CaptureStartSteps.SeriesStarted, reached);
                }
            }
            RecordLateSeriesStart(facts, cut, cancellation);
            CaptureStartSteps established = _standing.Established;
            if ((established & CaptureStartSteps.Registered) == 0) return "registration";
            if (media && (established & CaptureStartSteps.FramesStarted) == 0) return "frames";
            if ((established & CaptureStartSteps.SeriesClosed) != 0) return "series-closed";
            if ((established & CaptureStartSteps.SeriesStarted) == 0) return "series";
            return null;
        }

        // [Constraint] the late start of the resource series: once a series Start attempt failed and a later attempt
        //   established the step, its one frozen ResourceSeries gap (CaptureRecords.LateSeriesStartGap) is handed to
        //   RecordGap under ResourceProducer, at every Continue and at retirement's delivery until one call returns;
        //   submission then owns it (an unknown reply stays owed there and travels in the producer's final gaps). A
        //   call that throws leaves it owed here for the next attempt and answers false, so retirement cannot fence
        //   its producer yet. True when nothing remains capture-owned. Never before the step is established, and
        //   never for a series that never started (the seal's SourceNeverStarted discloses that).
        private bool RecordLateSeriesStart(CaptureFacts facts, MonotonicCut cut, CancellationToken cancellation)
        {
            if (facts.ResourceProducer == null) return true;
            EvidenceGap gap = _standing.LateSeriesStart(CaptureRecords.LateSeriesStartGap(facts.Grant.Binding.ExecutionId, facts.Samples));
            if (gap == null) return true;
            try
            {
                _submission.RecordGap(facts.Grant, facts.ResourceProducer, gap, cut, cancellation);
                _standing.LateSeriesStartHanded();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // [Constraint] reads the frozen activation by the grant's binding and fixes the facts once; null while the
        //   activation is unreadable (the read is repeated by a retried StartCapture).
        private CaptureFacts ReadFacts(WriterGrant grant, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            ReadActivationResult read = _invocations.ReadActivation(new ReadActivationRequest(grant.Binding, "", cut), cancellation);
            if (read == null || read.Status != ReadActivationStatus.Found || read.Activation == null) return null;
            FrozenPolicyResolution policy = read.Activation.Policy;
            PolicyTerms terms = policy != null && policy.Kind == FrozenPolicyKind.Resolved ? policy.Terms : null;
            if (terms != null && (terms.Capture == null || terms.Obligations.IsDefault)) terms = null;
            string execution = grant.Binding.ExecutionId;
            ProducerRef resource = terms == null ? null : new ProducerRef(execution, CaptureProducerId, EvidenceSourceKind.ResourceSeries, grant.Epoch);
            ProducerRef frame = terms != null && FrameUses.Media(terms) ? new ProducerRef(execution, CaptureProducerId, EvidenceSourceKind.BrowserFrames, grant.Epoch) : null;
            return _standing.Fix(new CaptureFacts(grant, scope, terms, frame, resource, FrameUses.Samples(terms)));
        }

        // [Constraint] a Start: protect the line at its strongest applicable priority, after taking every displaced
        //   handle; Protect's own Displaced are owned the same way. This call's publication is reserved immediately
        //   before the buffer's Protect and handed back in `publication`, so a displacement of the issued handle that
        //   another boundary takes before Opened is retained for this call and Opened publishes it as displaced, never
        //   open. The caller's boundary finally removes that exact entry on every exit (any answer or a throw). When
        //   the command's ending already settled it while this call was publishing, Opened holds a live protection as
        //   a settled course and this call drives its End (Released) within its own cut, answering that course's
        //   outcome.
        private BoundaryAnswer Protect(CaptureFacts facts, BoundaryRequest request, ref object publication, CancellationToken cancellation)
        {
            EvidenceRequirement? priority = FrameUses.Priority(facts.Terms, request.Verification);
            if (!priority.HasValue) return new BoundaryAnswer(BoundaryStatus.Released, null, null);
            ProtectionSpec spec = _windows.OnStart(facts.Terms.Capture, request.LineTimeout, Represented(request.Observed));
            Drain();
            publication = _standing.Publishing(request.Command);
            ProtectionAnswer answer = _protection.Protect(new FrameProtectionRequest(request.Command, spec.From, spec.Cap, priority.Value));
            if (answer != null && !answer.Displaced.IsDefault) foreach (FrameProtection displaced in answer.Displaced) _standing.Displace(displaced);
            ProtectionStatus status = answer == null ? ProtectionStatus.Refused : answer.Status;
            switch (status)
            {
                case ProtectionStatus.Open:
                    if (_standing.Opened(publication, answer.Protection)) return Answer(Drive(facts, answer.Protection, request.Cut, cancellation, false));
                    return new BoundaryAnswer(BoundaryStatus.Protected, null, null);
                case ProtectionStatus.Windowed: return new BoundaryAnswer(BoundaryStatus.Protected, null, null);
                case ProtectionStatus.AlreadyEnded: return new BoundaryAnswer(BoundaryStatus.Released, null, null);
                case ProtectionStatus.OverBound:
                    _standing.Unprotected(request.Command, GapKind.CaptureMissing, "over-bound");
                    return new BoundaryAnswer(BoundaryStatus.Degraded, null, "over-bound");
                default:
                    if ((_standing.Established & CaptureStartSteps.FramesStarted) == 0) _standing.Unprotected(request.Command, GapKind.Degraded, "protection-refused");
                    return new BoundaryAnswer(BoundaryStatus.Degraded, null, "protection-refused");
            }
        }

        // [Constraint] an ending boundary: first take every displaced handle, then read where the command stands in
        //   one State step (CaptureStanding.Locate), so a concurrent displacement cannot hide both its open protection
        //   and its unprotected standing; an unprotected command (displaced included) records its applicable uses' gaps
        //   with its own kind and stage, and leaves that standing only after they were handed to submission, then
        //   drives the settled course Locate made of a duplicate Start's live protection beside it (End, Released: the
        //   ending's gaps already settled every use); an open protection stays owned as open while its inputs are read
        //   and is replaced once by one PendingBoundary (its endpoint the request's Observed clamped to a latched
        //   cutoff, the admitted mark read now, its still and its decided window), then driven within this cut; a retry
        //   of an ending already held drives that course again.
        private BoundaryAnswer Close(CaptureFacts facts, BoundaryRequest request, CancellationToken cancellation)
        {
            CommandReference command = request.Command;
            ObservationTime endpoint = Clamp(Represented(request.Observed));
            EvidenceObligation still = FrameUses.Still(facts.Terms, request.Verification, request.Phase, request.TriggerClass);
            EvidenceObligation video = request.Phase == BoundaryPhase.EndFailed ? FrameUses.Video(facts.Terms, request.TriggerClass) : null;
            Drain();
            UnprotectedCommand unprotected;
            FrameProtection protection, held;
            _standing.Locate(command, out unprotected, out protection, out held);
            if (unprotected != null)
            {
                if (still != null) RecordUse(facts, still, command, unprotected.Kind, unprotected.Stage, endpoint, endpoint, request.Cut, cancellation);
                if (video != null) RecordUse(facts, video, command, unprotected.Kind, unprotected.Stage, null, endpoint, request.Cut, cancellation);
                _standing.RemoveUnprotected(command);
                if (held != null) Drive(facts, held, request.Cut, cancellation, false);
                bool used = still != null || video != null;
                return new BoundaryAnswer(used ? BoundaryStatus.Degraded : BoundaryStatus.Released, null, used ? unprotected.Stage : null);
            }
            if (protection == null)
            {
                if (held == null) return new BoundaryAnswer(BoundaryStatus.Released, null, null);
                return Answer(Drive(facts, held, request.Cut, cancellation, false));
            }
            FrameWindow window = null;
            string triggerId = null;
            if (video != null)
            {
                WindowDecision decision = _windows.OnEnd(facts.Terms.Capture, new ProtectionSpec(protection.From, protection.Cap), BoundaryPhase.EndFailed, endpoint);
                if (decision != null && decision.Kind == WindowDecisionKind.Window)
                {
                    window = new FrameWindow(CaptureRecords.WindowId(facts.Grant.Binding.ExecutionId, command), decision.From, decision.To, decision.Clamped);
                    triggerId = CaptureRecords.TriggerId(facts.Grant.Binding.ExecutionId, BasisKind.Command, command.AdmissionId);
                }
                else RecordUse(facts, video, command, GapKind.Degraded, "window-unestablished", protection.From, endpoint, request.Cut, cancellation);
            }
            long mark = _frames.ReadAdmitted(facts.Grant.Binding);
            BoundaryDeliveryStage stage = still != null ? BoundaryDeliveryStage.Still : window != null ? BoundaryDeliveryStage.Window : BoundaryDeliveryStage.End;
            ProtectionEnd? end = stage == BoundaryDeliveryStage.End ? EndOf(video, window) : (ProtectionEnd?)null;
            _standing.Hold(new PendingBoundary(protection, command, endpoint, mark, still, window, triggerId, video, stage, end));
            return Answer(Drive(facts, protection, request.Cut, cancellation, false));
        }

        // [Constraint] a later boundary re-drives every other pending course within its own cut, never re-selecting
        //   its original time, obligation, window or mark; a claimed course is skipped and stays owed.
        private void Redrive(CaptureFacts facts, CommandReference own, MonotonicCut cut, CancellationToken cancellation)
        {
            foreach (FrameProtection pending in _standing.Pending())
            {
                if (Ended(cut, cancellation)) return;
                if (pending.Command != null && own != null && string.Equals(pending.Command.AdmissionId, own.AdmissionId) && pending.Command.Sequence == own.Sequence) continue;
                CourseOutcome outcome = Drive(facts, pending, cut, cancellation, false);
                if (outcome.Step == CourseStep.AuthorityLost) return;
            }
        }

        // [Constraint] one drive of a claimed course, Still, then Window, then End; the claim is returned in finally
        //   with the course's current stage unless its protection ended. `final` is retirement's last attempt: a still
        //   read that stays Unavailable or Pending after the source joins records Degraded(temporary-read-unavailable)
        //   for that still and settles it, never claiming no frame.
        private CourseOutcome Drive(CaptureFacts facts, FrameProtection protection, MonotonicCut cut, CancellationToken cancellation, bool final)
        {
            PendingBoundary next;
            if (!_standing.TryClaim(protection, out next)) return new CourseOutcome(CourseStep.Contended, BoundaryDeliveryStage.Still, null, null);
            bool ended = false;
            try
            {
                if (_standing.IsDisplaced(protection))
                {
                    if (next.Stage == BoundaryDeliveryStage.Still && next.Still != null) RecordUse(facts, next.Still, next.Command, GapKind.CaptureMissing, "displaced", next.Observed, next.Observed, cut, cancellation);
                    if (next.Stage != BoundaryDeliveryStage.End && next.Window != null) RecordUse(facts, next.Video, next.Command, GapKind.CaptureMissing, "displaced", next.Window.From, next.Window.To, cut, cancellation);
                    _standing.Ended(protection, ProtectionEnd.Abandoned, next.Window != null);
                    ended = true;
                    return new CourseOutcome(CourseStep.Ended, BoundaryDeliveryStage.End, ProtectionEnd.Abandoned, null);
                }
                if (next.Stage == BoundaryDeliveryStage.Still)
                {
                    FramesRead read = _windowFrames.ReadStill(protection, next.Observed, next.AdmittedThrough, cut, cancellation);
                    FramesReadStatus status = read == null ? FramesReadStatus.Unavailable : read.Status;
                    if (status == FramesReadStatus.Read || status == FramesReadStatus.PartiallyMissing)
                    {
                        if (!read.Frames.IsDefaultOrEmpty)
                        {
                            SubmissionAnswer submitted = _submission.SubmitStill(facts.Grant, read.Frames[0], next.Command, next.Still, cut, cancellation);
                            SubmissionStatus answer = submitted == null ? SubmissionStatus.Owed : submitted.Status;
                            if (answer == SubmissionStatus.StaleAuthority) return new CourseOutcome(CourseStep.AuthorityLost, next.Stage, null, null);
                            if (answer == SubmissionStatus.Refused) RecordUse(facts, next.Still, next.Command, GapKind.CandidateRefused, "still-refused", next.Observed, next.Observed, cut, cancellation);
                        }
                        else RecordUse(facts, next.Still, next.Command, GapKind.CaptureMissing, "still-empty", next.Observed, next.Observed, cut, cancellation);
                    }
                    else if (status == FramesReadStatus.Expired) return new CourseOutcome(CourseStep.Expired, next.Stage, null, null);
                    else if (status == FramesReadStatus.Cancelled) return new CourseOutcome(CourseStep.Cancelled, next.Stage, null, null);
                    else if (final) RecordUse(facts, next.Still, next.Command, GapKind.Degraded, "temporary-read-unavailable", next.Observed, next.Observed, cut, cancellation);
                    else return new CourseOutcome(CourseStep.Pending, next.Stage, null, null);
                    next = Advance(next, next.Window != null ? BoundaryDeliveryStage.Window : BoundaryDeliveryStage.End, next.Window != null ? (ProtectionEnd?)null : EndOf(next.Video, next.Window));
                }
                JobRef job = null;
                if (next.Stage == BoundaryDeliveryStage.Window)
                {
                    ProtectionAnswer narrowed = _protection.NarrowToWindow(protection, next.Window, next.AdmittedThrough);
                    ProtectionStatus standing = narrowed == null ? ProtectionStatus.Refused : narrowed.Status;
                    if (standing != ProtectionStatus.Windowed)
                    {
                        string stage = standing == ProtectionStatus.AlreadyEnded ? "displaced" : "window-not-narrowed";
                        GapKind kind = standing == ProtectionStatus.AlreadyEnded ? GapKind.CaptureMissing : GapKind.Degraded;
                        RecordUse(facts, next.Video, next.Command, kind, stage, next.Window.From, next.Window.To, cut, cancellation);
                        next = Advance(next, BoundaryDeliveryStage.End, ProtectionEnd.Abandoned);
                    }
                    else
                    {
                        WindowDelivery delivery = _submission.SubmitWindow(facts.Grant, protection, next.Window, next.TriggerId, next.Video, cut, cancellation);
                        WindowDeliveryStatus delivered = delivery == null ? WindowDeliveryStatus.Owed : delivery.Status;
                        switch (delivered)
                        {
                            case WindowDeliveryStatus.Established:
                                job = delivery.Job;
                                next = Advance(next, BoundaryDeliveryStage.End, ProtectionEnd.Transferred);
                                break;
                            case WindowDeliveryStatus.Refused:
                                RecordUse(facts, next.Video, next.Command, GapKind.CandidateRefused, "window-refused", next.Window.From, next.Window.To, cut, cancellation);
                                next = Advance(next, BoundaryDeliveryStage.End, ProtectionEnd.Abandoned);
                                break;
                            case WindowDeliveryStatus.NotSubmitted:
                                RecordUse(facts, next.Video, next.Command, GapKind.Degraded, "window-not-submitted", next.Window.From, next.Window.To, cut, cancellation);
                                next = Advance(next, BoundaryDeliveryStage.End, ProtectionEnd.Abandoned);
                                break;
                            case WindowDeliveryStatus.StaleAuthority: return new CourseOutcome(CourseStep.AuthorityLost, next.Stage, null, null);
                            default: return new CourseOutcome(CourseStep.Pending, next.Stage, null, null);
                        }
                    }
                }
                ProtectionEnd end = next.End ?? ProtectionEnd.Released;
                _protection.End(protection, end);
                _standing.Ended(protection, end, next.Window != null);
                ended = true;
                return new CourseOutcome(CourseStep.Ended, BoundaryDeliveryStage.End, end, job);
            }
            finally
            {
                if (!ended) _standing.Release(protection, next);
            }
        }

        // [Constraint] decides one protection still Open at retirement by the request's Terminal. With none, it ends
        //   Unresolved: no window, trigger, success release or gap, since no ending or obligation of its command was
        //   established. With an established terminal: no FailureVideo obligation for the terminal's class (NormalEnd
        //   and Succeeded included) releases it; otherwise the window closes at the latched cutoff under the terminal
        //   basis's trigger, held as a Window-stage course (an unestablished window records its Degraded gap and
        //   abandons it). A class given without a basis derives no trigger and the protection ends Unresolved.
        private void DecideAtCutoff(CaptureFacts facts, RetireCaptureRequest request, FrameProtection protection, long mark, CancellationToken cancellation)
        {
            TerminalSnapshot terminal = request.Terminal;
            if (terminal == null)
            {
                _protection.End(protection, ProtectionEnd.Unresolved);
                _standing.EndedOpen(protection, ProtectionEnd.Unresolved, false);
                return;
            }
            EvidenceObligation video = FrameUses.Video(facts.Terms, request.TerminalClass);
            if (video == null)
            {
                _protection.End(protection, ProtectionEnd.Released);
                _standing.EndedOpen(protection, ProtectionEnd.Released, false);
                return;
            }
            if (terminal.Basis == null || string.IsNullOrEmpty(terminal.Basis.FactId))
            {
                _protection.End(protection, ProtectionEnd.Unresolved);
                _standing.EndedOpen(protection, ProtectionEnd.Unresolved, false);
                return;
            }
            ObservationTime cutoff = Represented(_standing.Cutoff);
            WindowDecision decision = _windows.OnEnd(facts.Terms.Capture, new ProtectionSpec(protection.From, protection.Cap), BoundaryPhase.EndFailed, cutoff);
            if (decision == null || decision.Kind != WindowDecisionKind.Window)
            {
                RecordUse(facts, video, protection.Command, GapKind.Degraded, "window-unestablished", protection.From, cutoff, request.Cut, cancellation);
                _protection.End(protection, ProtectionEnd.Abandoned);
                _standing.EndedOpen(protection, ProtectionEnd.Abandoned, false);
                return;
            }
            string execution = facts.Grant.Binding.ExecutionId;
            FrameWindow window = new FrameWindow(CaptureRecords.WindowId(execution, protection.Command), decision.From, decision.To, decision.Clamped);
            string triggerId = CaptureRecords.TriggerId(execution, terminal.Basis.Kind, terminal.Basis.FactId);
            _standing.Hold(new PendingBoundary(protection, protection.Command, cutoff, mark, null, window, triggerId, video, BoundaryDeliveryStage.Window, null));
        }

        // [Constraint] a command left unprotected when retirement begins: under an established terminal whose class
        //   requests footage its video use's gap is recorded (the terminal decided that use); with no terminal no use
        //   was established and nothing is recorded. It leaves the unprotected standing only after that, so
        //   a throw leaves it for the next attempt.
        private void UnprotectedAtCutoff(CaptureFacts facts, RetireCaptureRequest request, UnprotectedCommand unprotected, CancellationToken cancellation)
        {
            if (request.Terminal != null && request.Terminal.Basis != null)
            {
                EvidenceObligation video = FrameUses.Video(facts.Terms, request.TerminalClass);
                if (video != null) RecordUse(facts, video, unprotected.Command, unprotected.Kind, unprotected.Stage, null, Represented(_standing.Cutoff), request.Cut, cancellation);
            }
            _standing.RemoveUnprotected(unprotected.Command);
        }

        // [Constraint] takes every protection the buffer displaced since the last call and hands each to the standing
        //   (CaptureStanding.Displace); a handle is never dropped.
        private void Drain()
        {
            foreach (FrameProtection displaced in _protection.TakeDisplaced()) _standing.Displace(displaced);
        }

        // [Constraint] after FrameProducer's fence: every course still pending (a window whose delivery stayed
        //   unknown) ends Unresolved, claiming no outcome; the inventory's record decides what was accepted.
        private void EndUnresolved()
        {
            foreach (FrameProtection pending in _standing.Pending())
            {
                PendingBoundary boundary;
                if (!_standing.TryClaim(pending, out boundary)) continue;
                bool ended = false;
                try
                {
                    _protection.End(pending, ProtectionEnd.Unresolved);
                    _standing.Ended(pending, ProtectionEnd.Unresolved, boundary.Window != null);
                    ended = true;
                }
                finally
                {
                    if (!ended) _standing.Release(pending, boundary);
                }
            }
        }

        // [Constraint] one producer's fence; its answer's final gaps are added to `finalGaps`.
        private ProducerRetirementStatus Fence(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation, ref int finalGaps)
        {
            ProducerRetirement retired = _submission.RetireProducer(grant, producer, cut, cancellation);
            if (retired == null) return ProducerRetirementStatus.Uncertain;
            finalGaps += retired.FinalGaps;
            return retired.Status;
        }

        // [Constraint] the buffer's last step once nothing is protected: Removed or FailedDeferred completes retirement
        //   (deferred files are the later writer's cleanup); native calls still acting leave it Owed with their count.
        private RetireCaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation)
        {
            BufferFinish finished = _protection.Finish(cut, cancellation);
            BufferFinishStatus status = finished == null ? BufferFinishStatus.Unavailable : finished.Status;
            if (status == BufferFinishStatus.Expired) return Retire(RetireCaptureStatus.Expired, CaptureOwedStage.None, 0);
            if (status == BufferFinishStatus.Unfinished || status == BufferFinishStatus.Unavailable) return Owe(CaptureOwedStage.None, status == BufferFinishStatus.Unfinished ? finished.StillActing : 0);
            _standing.Settled(_standing.FinalGaps, status == BufferFinishStatus.FailedDeferred ? finished.RemainingFiles : 0);
            _standing.Move(CapturePhase.Retired, CaptureOwedStage.None);
            return Retire(RetireCaptureStatus.Retired, CaptureOwedStage.None, 0);
        }

        // [Constraint] records one use's gap under FrameProducer; transferring it settles the use whatever the record's
        //   answer (submission owns its retry).
        private void RecordUse(CaptureFacts facts, EvidenceObligation use, CommandReference command, GapKind kind, string stage, ObservationTime from, ObservationTime to, MonotonicCut cut, CancellationToken cancellation)
        {
            if (use == null || facts.FrameProducer == null) return;
            _submission.RecordGap(facts.Grant, facts.FrameProducer, CaptureRecords.UseGap(facts.Grant.Binding.ExecutionId, use, command, kind, stage, from, to), cut, cancellation);
        }

        // [Constraint] a frozen Observed (already Represented) clamped to the latched cutoff's represented point: an
        //   endpoint ordered after it becomes that point; an unordered or earlier one stays.
        private ObservationTime Clamp(ObservationTime observed)
        {
            ObservationTime cutoff = Represented(_standing.Cutoff);
            if (observed == null || cutoff == null || !_standing.CutoffLatched) return observed;
            return ObservedOrder.Compare(observed, cutoff) == OccurrenceOrder.After ? cutoff : observed;
        }

        // [Constraint] the frame-membership coordinate of a boundary, Start or ending observation or of the latched
        //   cutoff, in the buffer's represented-point convention for frames (SampleWindows.SamplePoint): the
        //   reading's own receipt tick as a represented point (SourceKnown, SourceTick = ReceiptTick) in the same
        //   clock domain, keeping its precision, shape and UTC knowledge. It invents no browser occurrence time, UTC
        //   or cross-domain relation, and a reading with no domain stays as it is (unestablished). Every protection
        //   start, window end, clamp and capture gap extent uses this one coordinate, so a receipt-only host reading
        //   (SourceKnown false) is comparable with the frames it protects; the original observation is not changed,
        //   and the latched cutoff itself (handed to the frame source) stays the original. The UTC carried beside the
        //   receipt-based tick is the reading's own: exact for a host finding (ClockCoordinates.Finding), whose UTC
        //   bracket and receipt tick describe the same read; a reading whose UTC describes another instant (a source
        //   time apart from its receipt, or an exit interval) is not given as a boundary or cutoff time today.
        private static ObservationTime Represented(ObservationTime time)
        {
            if (time == null || string.IsNullOrEmpty(time.ClockDomain)) return time;
            return new ObservationTime(time.ClockDomain, true, time.ReceiptTick, time.ReceiptTick, time.UtcDisposition, time.UtcBefore, time.UtcAfter, time.Shape, time.Precision);
        }

        private RetireCaptureAnswer Owe(CaptureOwedStage owed, int acting)
        {
            _standing.Move(CapturePhase.Owed, owed);
            return Retire(RetireCaptureStatus.Owed, owed, acting);
        }

        private RetireCaptureAnswer Retire(RetireCaptureStatus status, CaptureOwedStage owed, int acting)
        {
            return new RetireCaptureAnswer(status, owed, _standing.WindowsTransferred, _standing.WindowsAbandoned, _standing.WindowsUnresolved, _standing.FinalGaps,
                _standing.TemporaryFilesDeferred, acting, _standing.CutoffLatched);
        }

        private static BoundaryAnswer Answer(CourseOutcome outcome)
        {
            switch (outcome.Step)
            {
                case CourseStep.Ended:
                    if (outcome.End == ProtectionEnd.Transferred) return new BoundaryAnswer(BoundaryStatus.WindowDelivered, outcome.Job, null);
                    if (outcome.End == ProtectionEnd.Abandoned) return new BoundaryAnswer(BoundaryStatus.WindowAbandoned, null, null);
                    return new BoundaryAnswer(BoundaryStatus.Released, null, null);
                case CourseStep.AuthorityLost: return new BoundaryAnswer(BoundaryStatus.Degraded, null, "authority");
                default: return new BoundaryAnswer(outcome.Stage == BoundaryDeliveryStage.Window ? BoundaryStatus.WindowOwed : BoundaryStatus.Protected, null, null);
            }
        }

        private static PendingBoundary Advance(PendingBoundary b, BoundaryDeliveryStage stage, ProtectionEnd? end)
        {
            return new PendingBoundary(b.Protection, b.Command, b.Observed, b.AdmittedThrough, b.Still, b.Window, b.TriggerId, b.Video, stage, end);
        }

        // [Constraint] the end of a course with no window left to deliver: Released when no video use applied, else
        //   Abandoned (its window could not be established).
        private static ProtectionEnd EndOf(EvidenceObligation video, FrameWindow window)
        {
            return video != null && window == null ? ProtectionEnd.Abandoned : ProtectionEnd.Released;
        }

        private static bool Fenced(ProducerRetirementStatus status)
        {
            return status == ProducerRetirementStatus.Retired || status == ProducerRetirementStatus.Existing;
        }

        private bool Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp)) || cancellation.IsCancellationRequested;
        }

        // [Constraint] only an authority read that found this grant Stale makes it an authority answer; an unreadable
        //   standing is not one (the writes themselves stay fenced by the grant).
        private bool Stale(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            ReadAuthorityResult read = _authority.ReadAuthority(new ReadAuthorityRequest(grant.Binding, grant, cut), cancellation);
            return read != null && read.Status == AuthorityReadStatus.Found && read.Standing == AuthorityStanding.Stale;
        }

        private static bool SameGrant(WriterGrant a, WriterGrant b)
        {
            if (a == null || b == null) return false;
            return SameBinding(a.Binding, b.Binding) && string.Equals(a.Holder, b.Holder) && a.Epoch == b.Epoch && string.Equals(a.Fence, b.Fence) && a.Purpose == b.Purpose;
        }

        // [Constraint] one execution binding: ExecutionId ignoring ASCII letter case, Root identity and ActivationId
        //   exact.
        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        {
            if (a == null || b == null) return false;
            string rootA = a.Root == null ? null : a.Root.Identity, rootB = b.Root == null ? null : b.Root.Identity;
            return string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(rootA, rootB) && string.Equals(a.ActivationId, b.ActivationId);
        }
    }
}
