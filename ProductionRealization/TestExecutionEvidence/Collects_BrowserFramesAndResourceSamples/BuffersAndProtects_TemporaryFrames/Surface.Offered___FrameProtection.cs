//◆ Protect and promise exact retained frames under the pool invariants, independently from record I/O.
//◆ Best-known arts: linear resource custody; short critical sections; immutable membership.
//◇ Minimal sufficiency: one retained/charged frame replaces per-window copies and candidate registries.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public interface IFrameProtection
    {
        ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut);
        //◆ One bounded extent per authored command is what later lets a window borrow frames; its span is
        //◆ refused above the frozen LeadIn plus active maximum, and outstanding extents are bounded by MaxWindows.
        ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection);
        //◆ Protected owns this exact extent. EvictionClosed owns nothing and permits ordinary selection.
        ProtectionAnswer ProtectBoundary(string windowId, WindowDecision extent);
        //◆ Selected requires the named frames to be promised before ending this extent.
        ProtectionAnswer EndBoundaryProtection(string windowId, ProtectionStanding standing);
        //◆ The accepted membership is itself the promise: this unit protects exactly those physical frames and
        //◆ holds no window or still identity, which stays with the source record that owns it.
        ProtectionAnswer MarkPromised(ImmutableArray<FrameReference> acceptedFrames);
        //◆ Claim all borrowed frames for one optional submission or claim none. Shared pins cost once.
        ProtectionAnswer ClaimOptional(ImmutableArray<FrameReference> frames);
        //◆ The exact settlement winner releases that submission's group. Accepted membership stays promised.
        void ReleaseOptional(ImmutableArray<FrameReference> frames);
        //◆ Precondition: the accepted promise for this command's frames precedes this call, because ending an
        //◆ extent ends the borrowing that let them be selected. Unresolved keeps the extent for unknown Record
        //◆ acceptance; Released and Selected are positive resolutions and drop it.
        ProtectionAnswer EndProtection(CommandReference command, ProtectionStanding standing);
    }
    public interface IWindowFrames
    {
        //◆ Before actual retirement a window borrows only the frames a standing protection covers in its own
        //◆ clock domain, with the uncovered portions declared missing; no covering extent at all is Unresolved.
        //◆ After actual retirement the selection is stable and needs no extent, so a global or still selection
        //◆ is legal and names no command.
        WindowFrames Select(WindowDecision window, long admissionMark, MonotonicCut cut,
            CancellationToken cancellation);
    }
    public interface IFramePoolRetirement
    {
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
        //◆ This execution's own final temporary-storage loss summary, one entry per actually observed refusal
        //◆ cause at its represented sample points: default (missing) until this pool's native custody has
        //◆ actually ended, then fixed and immutable, and Empty exactly when none was observed. Ordinary rolling
        //◆ eviction and expected cleanup are not losses.
        ImmutableArray<FrameLoss> ReadLosses();
    }
}
