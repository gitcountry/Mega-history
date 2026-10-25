// ◆ Capture's phase, open protections and one claimed pending boundary course per protection.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{

    internal sealed class CaptureStanding
    {
        internal CapturePhase Phase { get { throw new NotImplementedException(); } }
        // [Constraint] first exact cutoff (StopCaptureSources' or RetireCapture's) is latched under this short gate;
        //   never changed by retries, a later latch or an Owed phase. Start (new protection) and source admission stay
        //   closed thereafter; an ending boundary of an opened protection stays admitted until CloseEndingAdmission.
        //   Reached may retain a late-started resource for cleanup but cannot publish Started/reopen admission. No
        //   collaborator call is made under this gate.
        internal bool LatchCutoff(ObservationTime cutoff) { throw new NotImplementedException(); }
        // [Constraint] RetireCapture's closure of every boundary admission, after the cutoff is latched; idempotent.
        internal void CloseEndingAdmission() { throw new NotImplementedException(); }
        // [Constraint] TryEnterBoundary, LatchCutoff and CloseEndingAdmission use this same short gate, never spanning
        //   a collaborator/native call or disposal. After the latch a Start is refused while an ending phase of an
        //   opened protection is admitted; after CloseEndingAdmission every phase is refused, so BoundariesActing can
        //   only fall after closure.
        //   Every admitted boundary returns its protection claim, then ExitBoundary in finally, on every
        //   answer/exception/cancel; not merely when its cut lapses: an A32 tail remains counted until its actual work
        //   returns. Retirement already has the execution lifecycle's exclusive attempt slot; no second
        //   retirement/start driver or counter is needed.
        internal bool TryEnterBoundary(BoundaryPhase phase) { throw new NotImplementedException(); }
        internal void ExitBoundary() { throw new NotImplementedException(); }
        internal int BoundariesActing { get { throw new NotImplementedException(); } }
        internal bool CutoffLatched { get { throw new NotImplementedException(); } }
        internal ObservationTime Cutoff { get { throw new NotImplementedException(); } }
        // [Constraint] the start steps established so far; any other step is owed. Steps are independent: frames may
        //   run while the registration is owed. A retry, a later submission or Flush performs only owed steps and never
        //   repeats one.
        internal CaptureStartSteps Established { get { throw new NotImplementedException(); } }
        // [Constraint] the first StartCapture request's ExecutionCut, held unchanged for the capture's life. Every
        //   series start, the first and each owed-step retry from a retried StartCapture, a boundary, a submission or
        //   Flush, uses this held cut, never the retrying call's own cut; a later request carrying another cut does not
        //   replace it. HoldExecutionCut is false when a cut is already held, which stays.
        internal bool HoldExecutionCut(MonotonicCut executionCut) { throw new NotImplementedException(); }
        internal MonotonicCut ExecutionCut { get { throw new NotImplementedException(); } }
        internal void Reached(CaptureStartSteps step) { throw new NotImplementedException(); }
        internal void Opened(CommandReference command, FrameProtection protection) { throw new NotImplementedException(); }
        internal bool TryTakeOpen(CommandReference command, out FrameProtection protection) { throw new NotImplementedException(); }
        // [Constraint] Hold replaces the open standing once with its immutable boundary inputs, never duplicates it. A
        //   protection has at most one claim. Boundary retries and retirement both claim before any collaborator call;
        //   contention skips this protection and leaves it owed. Release advances only that claim's stage or preserves
        //   it for retry; it never reopens boundary/start admission. Ended removes it only after the holder's actual
        //   End. No collaborator/native call or disposal occurs under this short gate. Displaced optional protections
        //   are removed with their own-use final gaps; a Required protection is never displaced.
        internal void Hold(PendingBoundary boundary) { throw new NotImplementedException(); }
        internal ImmutableArray<FrameProtection> Pending() { throw new NotImplementedException(); }
        internal bool TryClaim(FrameProtection protection, out PendingBoundary boundary) { throw new NotImplementedException(); }
        internal void Release(FrameProtection protection, PendingBoundary next) { throw new NotImplementedException(); }
        internal void Ended(FrameProtection protection) { throw new NotImplementedException(); }
        internal void Move(CapturePhase next, CaptureOwedStage owed) { throw new NotImplementedException(); }
    }
}
