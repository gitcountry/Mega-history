//◆ Scope:        Protect and promise exact retained frames under the pool invariants, independently from record I/O.
//◆ Best-known arts: linear resource custody; short critical sections; immutable membership.
//◇ Minimal sufficiency: one retained/charged frame replaces per-window copies and candidate registries.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    public interface IFrameProtection
    {
        ProtectionAnswer Begin(ActivationSnapshot activation, MonotonicCut executionCut);
        //◆ Invariant:    One bounded extent per authored command. Its span may not exceed the frozen LeadIn plus active
        //◆               maximum, and MaxWindows bounds outstanding extents.
        ProtectionAnswer Protect(CommandReference command, ProtectionSpec protection);
        //◆ Meaning:
        //◆   From:       The boundary protection answer.
        //◆   Warrants:   Protected owns this exact extent. EvictionClosed owns no extent and permits ordinary
        //◆               selection.
        ProtectionAnswer ProtectBoundary(string windowId, WindowDecision extent);
        //◆ Precondition:
        //◆   Requires:   Establish the promise for the named frames before ending the extent as Selected.
        //◆   By:         The caller.
        ProtectionAnswer EndBoundaryProtection(string windowId, ProtectionStanding standing);
        //◆ Scope:
        //◆   Owns:       Retention of exactly the accepted physical frames.
        //◆   Excludes:   Window and still identities belong to the source record.
        ProtectionAnswer MarkPromised(ImmutableArray<FrameReference> acceptedFrames);
        //◆ Invariant:    One optional submission claims all borrowed frames or none. Shared pins cost once.
        ProtectionAnswer ClaimOptional(ImmutableArray<FrameReference> frames);
        //◆ Duty:
        //◆   Actor:      The exact settlement winner.
        //◆   Do:         Release that submission's claim group and preserve accepted promises.
        void ReleaseOptional(ImmutableArray<FrameReference> frames);
        //◆ Meaning:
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
        //◆ Invariant:    Before actual retirement, borrow only frames covered by a standing protection in the window's
        //◆               clock domain. Declare uncovered portions missing and answer Unresolved if no extent covers the
        //◆               window.

        //◆ Meaning:
        //◆   From:       Actual pool retirement.
        //◆   Warrants:   Selection is stable and can name no command or extent, including a global or still selection.
        WindowFrames Select(WindowDecision window, long admissionMark, MonotonicCut cut,
            CancellationToken cancellation);
    }
    public interface IFramePoolRetirement
    {
        CaptureAnswer Finish(MonotonicCut cut, CancellationToken cancellation);
        //◆ Meaning:
        //◆   From:       The temporary storage loss array.
        //◆   Warrants:   Default means native custody has yet to end. After it ends, one immutable entry names each
        //◆               observed refusal cause at its represented sample points. Empty means no refusal was observed.
        //◆   Excludes:   Ordinary rolling eviction and expected cleanup.
        ImmutableArray<FrameLoss> ReadLosses();
    }
}
