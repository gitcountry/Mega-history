// ◆ Capture requests and answers.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    public sealed class StartCaptureRequest
    {
        public StartCaptureRequest(WriterGrant grant, OwnedScope scope, MonotonicCut executionCut, MonotonicCut cut) { Grant = grant; Scope = scope; ExecutionCut = executionCut; Cut = cut; }
        public WriterGrant Grant { get; }
        public OwnedScope Scope { get; }
        // [Constraint] the execution's own MonotonicCut, stamped and armed by ExecutionLifecycle before startup and
        //   passed unchanged (the same value on every retry): it bounds the resource series' tick admission. It and Cut
        //   are distinct values of one type; neither stands in for the other.
        public MonotonicCut ExecutionCut { get; }
        // [Constraint] this StartCapture call's operation cut; it bounds only this call.
        public MonotonicCut Cut { get; }
    }

    // [Constraint] Degraded covers every evidence fault under a valid grant, including a registration whose answer was
    //   Unavailable, Uncertain or late; Refused and StaleAuthority are authority answers only (a foreign or stale
    //   grant).
    public enum CaptureStatus { Started, Degraded, Refused, StaleAuthority, Cancelled }

    public sealed class CaptureAnswer
    {
        public CaptureAnswer(CaptureStatus status, ProducerRef frameProducer, string degradedStage) { Status = status; FrameProducer = frameProducer; DegradedStage = degradedStage; }
        public CaptureStatus Status { get; }
        // [Constraint] the BrowserFrames producer identity this run's media is associated with; null when the policy
        //   requests no media. It is neither the sole producer nor evidence that any registration was established.
        public ProducerRef FrameProducer { get; }
        public string DegradedStage { get; }
    }

    // [Constraint] NotPerformed closes a protection whose effect was never authorized: released, no failure window.
    public enum BoundaryPhase { Start, EndSucceeded, EndFailed, NotPerformed }

    public sealed class BoundaryRequest
    {
        public BoundaryRequest(WriterGrant grant, CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, bool verification, TimeSpan lineTimeout, ObservationTime observed, MonotonicCut cut)
        { Grant = grant; Command = command; Phase = phase; TriggerClass = triggerClass; Verification = verification; LineTimeout = lineTimeout; Observed = observed; Cut = cut; }
        public WriterGrant Grant { get; }
        public CommandReference Command { get; }
        public BoundaryPhase Phase { get; }
        // [Constraint] the trigger class of an EndFailed boundary, selecting the frozen failure-video obligation that
        //   sets the window's requirement. The window's trigger id is the shared convention over the command
        //   (TriggerFact): ValueDigest.Of(execution id, "trigger", "Command", the command's AdmissionId), passed to
        //   SubmitWindow.
        public TriggerClass? TriggerClass { get; }
        // [Constraint] the line is a verification (REQ-022 intent), so a frozen VerificationStills obligation selects
        //   its still.
        public bool Verification { get; }
        public TimeSpan LineTimeout { get; }
        public ObservationTime Observed { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] Released also answers a boundary that arrives after RetireCapture: its protection was already ended
    //   at the source cutoff (under the established terminal's trigger, or Unresolved with no terminal), so nothing
    //   more is windowed or claimed; it never means a success release.
    public enum BoundaryStatus { Protected, Released, WindowDelivered, WindowOwed, WindowAbandoned, Degraded }

    public sealed class BoundaryAnswer
    {
        public BoundaryAnswer(BoundaryStatus status, JobRef job, string degradedStage) { Status = status; Job = job; DegradedStage = degradedStage; }
        public BoundaryStatus Status { get; }
        public JobRef Job { get; }
        public string DegradedStage { get; }
    }

    // [Constraint] the one physical retirement of this execution's capture. It may be requested with or without an
    //   established terminal: physical cleanup is not terminal election, and completing it releases nothing for the
    //   terminal, the handoff or the next test.
    public sealed class RetireCaptureRequest
    {
        public RetireCaptureRequest(WriterGrant grant, ObservationTime sourceCutoff, TerminalSnapshot terminal, TriggerClass? terminalClass, MonotonicCut cut) { Grant = grant; SourceCutoff = sourceCutoff; Terminal = terminal; TerminalClass = terminalClass; Cut = cut; }
        public WriterGrant Grant { get; }
        // [Constraint] the actual source cutoff observation (the terminal boundary when a terminal is established, else
        //   the stop the lifecycle actually latched), kept on its own: it closes the sources and every window, and is
        //   never read as a terminal.
        public ObservationTime SourceCutoff { get; }
        // [Constraint] the execution's actual TerminalSnapshot as the record established it: non-null means exactly
        //   that terminal, Succeeded included; null means the terminal is not established (for example after a
        //   definitive Refused result) and never success. Capture uses a non-null Terminal.Basis (its kind and FactId)
        //   as the trigger source of a window it closes at the cutoff, by the shared TriggerId convention. With null,
        //   no terminal-derived trigger, window, success release, accepted job or NoAcceptedWork is ever derived.
        public TerminalSnapshot Terminal { get; }
        // [Constraint] the trigger class the lifecycle translated from Terminal's selected committed basis, never a
        //   fresh classification: ContinuationThreshold for a command basis classified ContinuationPermitted,
        //   BlockingFailure for any other electing command basis, ExecutionTimeout for the deadline basis,
        //   InterruptionOrBoundaryLoss for an electing required-boundary or loss basis; null for NormalEnd and
        //   Succeeded, and always null when Terminal is null. It selects the window's frozen FailureVideo requirement.
        public TriggerClass? TerminalClass { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] the early source stop: the execution's binding and the exact frozen cutoff observation (the normal
    //   end's receipt, the deadline lapse, the loss election's or the runner-loss latch's observation). No cut: the
    //   stop is a nonblocking request whose progress the sources own, so nothing the caller holds can skip or bound
    //   it. No grant: the stop writes nothing.
    public sealed class StopCaptureSourcesRequest
    {
        public StopCaptureSourcesRequest(ExecutionBinding binding, ObservationTime cutoff) { Binding = binding; Cutoff = cutoff; }
        public ExecutionBinding Binding { get; }
        public ObservationTime Cutoff { get; }
    }

    // [Constraint] Refused: another execution's binding; nothing latched. No Cancelled: no lapse or withdrawal of the
    //   caller skips or cancels the latch and the stop requests.
    public enum CaptureStopStatus { Stopped, Owed, Refused }

    public sealed class CaptureStopAnswer
    {
        public CaptureStopAnswer(CaptureStopStatus status, CaptureOwedStage owed, bool cutoffLatched) { Status = status; Owed = owed; CutoffLatched = cutoffLatched; }
        public CaptureStopStatus Status { get; }
        // [Constraint] Series or Frames while that source's join is owed; None once Stopped.
        public CaptureOwedStage Owed { get; }
        // [Constraint] the source cutoff is latched; true on every later answer of this call and of RetireCapture.
        public bool CutoffLatched { get; }
    }

    public enum RetireCaptureStatus { Retired, Owed, StaleAuthority, Expired, Cancelled }
    // [Constraint] only stages that must be joined or established: the series and frame callbacks, and producer
    //   retirement, which fences intake and records the final gaps. Undelivered evidence is not a stage: its known
    //   outcome travels as a final gap. Owed with None: every joined stage and fence is established and only the
    //   temporary buffer's Finish is not (native temporary calls still acting, counted in TemporaryOperationsActing,
    //   or the buffer not yet closable); a later attempt resumes there.
    public enum CaptureOwedStage { None, Series, Frames, CaptureCalls, Producer }

    public sealed class RetireCaptureAnswer
    {
        public RetireCaptureAnswer(RetireCaptureStatus status, CaptureOwedStage owed, int windowsTransferred, int windowsAbandoned, int windowsUnresolved, int finalGaps, int temporaryFilesDeferred, int temporaryOperationsActing, bool cutoffLatched)
        { Status = status; Owed = owed; WindowsTransferred = windowsTransferred; WindowsAbandoned = windowsAbandoned; WindowsUnresolved = windowsUnresolved; FinalGaps = finalGaps; TemporaryFilesDeferred = temporaryFilesDeferred; TemporaryOperationsActing = temporaryOperationsActing; CutoffLatched = cutoffLatched; }
        public RetireCaptureStatus Status { get; }
        public CaptureOwedStage Owed { get; }
        public int WindowsTransferred { get; }
        public int WindowsAbandoned { get; }
        // [Constraint] protections ended Unresolved, claiming no outcome: windows whose delivery was still unknown at
        //   the fence (Maintains_EvidenceInventory's record says what was accepted) and, with no established terminal,
        //   open protections whose command never reached an ending boundary (no window was decided for them). A command
        //   left without protection (over bound, refused, or displaced by the buffer, which ended it) is not counted:
        //   no protection of it remains to end.
        public int WindowsUnresolved { get; }
        public int FinalGaps { get; }
        // [Constraint] deletions whose native calls returned failure, left for the later writer's cleanup.
        public int TemporaryFilesDeferred { get; }
        // [Constraint] temporary native calls still acting; their write tails make Enforces_SingleExecutionWriter's
        //   Release answer Owed.
        public int TemporaryOperationsActing { get; }
        // [Constraint] this owner established the immutable cutoff (StopCaptureSources' or its own latch) and closed
        //   boundary/start admission; true on every later answer. False if refusal/expiry/cancellation occurred before
        //   that latch. No Owed stage substitutes for it.
        public bool CutoffLatched { get; }
    }

}
