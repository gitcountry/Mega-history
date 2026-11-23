//◆ Scope: Offers frame protection and promises, window selection, and pool retirement and loss reads.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public interface IFrameProtection
    {
        ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut);
        //◆ Invariant:    One bounded extent per authored command. Its span may not exceed the frozen LeadIn plus active
        //◆               maximum, and MaxWindows bounds outstanding extents.
        //◆ Invariant:    Hold the newest eligible retained prior image, if any, until the extent ends. Extending the
        //◆               failure tail keeps that same identity.
        ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection);
        //◆ Invariant:    Move the command's own same-domain extent forward to the terminal lead-in and keep its
        //◆               new prior image. Refusal leaves the old extent intact. EvictionClosed permits stable reads.
        ProtectionAnswer ReanchorFailure(CommandReference command, WindowDecision terminal);
        //◆ Invariant:    Extend only the command's standing same-domain extent by at most the frozen tail beyond
        //◆               its original cap. Leave one pool slot free. A refusal changes no extent.
        ProtectionAnswer HoldFailureTail(CommandReference command, ObservationTime requestedEnd);
        //◆ BoundInference:
        //◆   From:       The boundary protection answer.
        //◆   Warrants:   Protected owns this exact extent. EvictionClosed owns no extent and permits ordinary
        //◆               selection.
        ProtectionAnswer ProtectBoundary(string windowId, WindowDecision extent);
        //◆ Precondition: Promise the exact named frames before ending this boundary extent as Selected.
        ProtectionAnswer EndBoundaryProtection(string windowId, ProtectionStanding standing);
        //◆ Scope:
        //◆   Covers:     Retention of exactly the accepted physical frames.
        //◆   Excludes:   Window and still identities belong to the source record.
        ProtectionAnswer MarkPromised(ImmutableArray<FrameReference> acceptedFrames);
        //◆ Invariant:    A verification image spends capture capacity but is never a member of a window.
        FrameReference RetainVerificationImage(CommandReference command, VerificationStillImage image,
            MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Capture
        //◆   Do:         Return an image that has neither an accepted nor an outstanding still record.
        void ReleaseVerificationImage(FrameReference frame, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    One optional submission claims all borrowed frames or none. Shared pins cost once.
        ProtectionAnswer ClaimOptional(ImmutableArray<FrameReference> frames);
        //◆ Duty:
        //◆   Actor:      The exact settlement winner.
        //◆   Do:         Release that submission's claim group and preserve accepted promises.
        void ReleaseOptional(ImmutableArray<FrameReference> frames);
        //◆ BoundInference:
        //◆   From:       The declared ending.
        //◆   Warrants:   Unresolved keeps protection for unknown Record acceptance. Released and Selected drop the
        //◆               extent after positive settlement.
        //◆ Precondition:
        //◆   Requires:   Establish the accepted frame promise before ending as Selected.
        //◆   By:         The caller.
        ProtectionAnswer EndProtection(CommandReference command, ProtectionStanding standing);
    }
    public interface IWindowFrames
    {
        //◆ Invariant:    Before retirement, borrow protected in-window images and at most one actual prior image held
        //◆               by an exact-start protection, under the same frame bound. Its next selected admission must
        //◆               be consecutive, or the complete protected suffix must establish the hold.
        //◆ BoundInference:
        //◆   From:       A positive-length trailing span with no missing extent.
        //◆   Warrants:   The marked admissions and retained images establish a quiet protected or stable suffix.
        //◆   LeavesOpen: Browser source loss and unretained images admitted beyond the supplied mark.
        //◆ Invariant:    Pending unnumbered work warns across the whole window without discarding selected images.
        //◆               Its receipt need not follow the last numbered image; a stale pending snapshot stays so
        //◆               after pool retirement. A fresh final source snapshot supplies the settled fact.
        //◆ Invariant:    Unknown or truncated membership stays missing. Invalid input answers Unresolved, as does
        //◆               selection without standing overlap before retirement.
        //◆ Invariant:    Lead-in loss ends before the first selected image. Interior loss starts on the prior image
        //◆               and ends before the next; trailing loss starts on the last image and ends with the window.
        //◆ BoundInference:
        //◆   From:       Actual pool retirement.
        //◆   Warrants:   Selection is stable and can name no command or extent, including a global or still selection.
        WindowFrames Select(WindowDecision window, FrameAdmissionSnapshot admission, MonotonicCut cut,
            CancellationToken cancellation);
    }
    public interface IFramePoolRetirement
    {
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       The temporary storage loss array.
        //◆   Warrants:   Default means native custody has yet to end. After it ends, one immutable entry combines the
        //◆               temporary-storage group's observed refusal causes, bounded counts and sample envelope.
        //◆               Empty means no refusal was observed. Cause flags do not allocate a separate count per cause.
        //◆               Ordinary rolling eviction and expected cleanup never enter this tally.
        ImmutableArray<FrameLoss> ReadLosses();
    }
}
