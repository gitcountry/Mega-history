// ◆ Caught lifecycle failures report the current inability and one actual observation, then healthy work can finish.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    public sealed class LifecycleFaultCases
    {
        // [Constraint] a thrown Release replaces the previous Delivery/HandoffOwed blocker. The catch stamps the
        //   actual later reading once; a peer stays healthy and the original wake releases without latching Fault.
        [Fact]
        public void Release_Thrown_ReplacesStaleBlockers_ObservesAtTheCatch_AndAHealthyWakeReleases()
        {
            using (var rig = new LifecycleRig())
            using (var peer = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                int readingsAtThrow = 0;
                rig.Authority.OnRelease = () =>
                {
                    rig.Clock.Advance(TimeSpan.FromSeconds(3));
                    readingsAtThrow = rig.Host.Readings.Length;
                    throw new InvalidOperationException("unexported fault text");
                };
                ReleaseAnswer faulted = rig.AwaitRelease(end.Terminal.Identity);
                var catchReading = rig.Host.Readings.Last();
                int readingsAfterCatch = rig.Host.Readings.Length;
                rig.Authority.OnRelease = null;

                peer.Admit();
                EndAnswer peerEnd = peer.End();
                ReleaseAnswer peerReleased = peer.AwaitRelease(peerEnd.Terminal.Identity);
                var foreign = new ExecutionBinding(ScriptedRecord.Root, "other", "other");
                EndAnswer foreignEnd = rig.Run.End(new EndRequest(foreign, "foreign", rig.Cut()), CancellationToken.None);
                ReleaseAnswer wrongTerminal = rig.AwaitRelease("other-terminal");
                rig.Wake();
                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Null(end.LastFault);
                Assert.Equal(ReleaseStatus.Owed, faulted.Status);
                Assert.Equal(new[] { ReleaseBlocker.LifecycleFault }, faulted.Blockers);
                Assert.NotNull(faulted.LastFault);
                Assert.Equal(LifecycleFaultCategory.InvalidOperation, faulted.LastFault.Category);
                Assert.Equal(LifecycleFaultPhase.Ending, faulted.LastFault.Phase);
                Assert.Equal(LifecycleFaultStep.AuthorityRelease, faulted.LastFault.Step);
                Assert.Same(catchReading.Observed, faulted.LastFault.Observed);
                Assert.True(faulted.LastFault.Observed.ReceiptTick > end.Terminal.Observed.ReceiptTick);
                Assert.Equal(readingsAtThrow + 1, readingsAfterCatch);
                Assert.Equal(ReleaseStatus.Released, peerReleased.Status);
                Assert.Null(peerReleased.LastFault);
                Assert.Equal(EndStatus.Refused, foreignEnd.Status);
                Assert.Null(foreignEnd.LastFault);
                Assert.Equal(ReleaseStatus.Refused, wrongTerminal.Status);
                Assert.Null(wrongTerminal.LastFault);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Same(faulted.LastFault, released.LastFault);
                Assert.Same(catchReading.Observed, released.LastFault.Observed);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Equal(2, rig.Journal.Count("Release"));
                Assert.Equal(1, rig.Journal.Count("OfferLiveHandoff"));
                Assert.Equal(1, rig.Journal.Count("Kick"));
            }
        }

        // [Constraint] before any terminal exists, the public End carries the caught inability rather than an
        //   invented terminal result. Its time differs from the frozen original NormalEnd receipt and is retained.
        [Fact]
        public void End_ThrownBeforeTerminal_ReportsFaultWithTheActualLaterObservation_ThenResumesTheSameFact()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                LifecycleRequest attempted = null;
                rig.Record.BeforeLifecycle = request =>
                {
                    if (request.Fact.Identity != LifecycleTranslation.NormalEndIdentity) return;
                    attempted = request;
                    rig.Clock.Advance(TimeSpan.FromSeconds(2));
                    throw new ArgumentException("unexported argument");
                };
                EndAnswer faulted = rig.End();
                var catchReading = rig.Host.Readings.Last();
                rig.Record.BeforeLifecycle = null;
                rig.Wake();
                EndAnswer end = rig.End();
                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(EndStatus.Owed, faulted.Status);
                Assert.True(faulted.ReleaseOwed);
                Assert.Null(faulted.Terminal);
                Assert.Equal(new[] { ReleaseBlocker.LifecycleFault }, faulted.Blockers);
                Assert.NotNull(faulted.LastFault);
                Assert.Equal(LifecycleFaultCategory.Argument, faulted.LastFault.Category);
                Assert.Equal(LifecycleFaultPhase.Ending, faulted.LastFault.Phase);
                Assert.Equal(LifecycleFaultStep.Terminal, faulted.LastFault.Step);
                Assert.Same(catchReading.Observed, faulted.LastFault.Observed);
                Assert.True(faulted.LastFault.Observed.ReceiptTick > attempted.Fact.Observed.ReceiptTick);
                Assert.Same(attempted.Fact, rig.Record.LifecycleRequests.Single(request => request.Fact.Identity == LifecycleTranslation.NormalEndIdentity).Fact);
                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Empty(end.Blockers);
                Assert.Same(faulted.LastFault, end.LastFault);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Same(faulted.LastFault, released.LastFault);
            }
        }

        // [Constraint] neither a null nor a throwing catch-clock fabricates time or replaces the primary category.
        //   A thrown cancellation is an observed collaborator failure, not proof that the caller token cancelled.
        [Fact]
        public void Release_Thrown_WithUnreadableCatchClock_KeepsTimeUnknownAndTheOriginalCategory_ThenReleases()
        {
            foreach (bool clockThrows in new[] { false, true })
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                rig.Authority.OnRelease = () =>
                {
                    if (clockThrows) rig.Host.AfterRead = () => { throw new ArgumentException("clock failure"); };
                    else rig.Host.FailReadings(1);
                    throw new OperationCanceledException("collaborator failure");
                };
                ReleaseAnswer faulted = rig.AwaitRelease(end.Terminal.Identity);
                rig.Authority.OnRelease = null;
                rig.Host.AfterRead = null;
                rig.Wake();
                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(ReleaseStatus.Owed, faulted.Status);
                Assert.Equal(new[] { ReleaseBlocker.LifecycleFault }, faulted.Blockers);
                Assert.NotNull(faulted.LastFault);
                Assert.Equal(LifecycleFaultCategory.Cancellation, faulted.LastFault.Category);
                Assert.Equal(LifecycleFaultStep.AuthorityRelease, faulted.LastFault.Step);
                Assert.Null(faulted.LastFault.Observed);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                Assert.Same(faulted.LastFault, released.LastFault);
                Assert.Null(released.LastFault.Observed);
            }
        }

        // [Constraint] an exception after authority release cannot undo that established phase or imply a process
        //   death. The once-only Kick stays once-only and the answer carries only the last observation as history.
        [Fact]
        public void Kick_ThrownAfterRelease_ReportsItsActualReleasedPhase_WithoutInventingOwedOrRetryingKick()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                rig.Obligations.BeforeKick = () => { throw new NotSupportedException("unexported kick failure"); };
                ReleaseAnswer first = rig.AwaitRelease(end.Terminal.Identity);
                rig.Obligations.BeforeKick = null;
                ReleaseAnswer again = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(ReleaseStatus.Released, first.Status);
                Assert.Empty(first.Blockers);
                Assert.NotNull(first.LastFault);
                Assert.Equal(LifecycleFaultCategory.Unexpected, first.LastFault.Category);
                Assert.Equal(LifecycleFaultPhase.Released, first.LastFault.Phase);
                Assert.Equal(LifecycleFaultStep.Kick, first.LastFault.Step);
                Assert.NotNull(first.LastFault.Observed);
                Assert.Equal(ReleaseStatus.Released, again.Status);
                Assert.Empty(again.Blockers);
                Assert.Same(first.LastFault, again.LastFault);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Equal(1, rig.Journal.Count("Kick"));
            }
        }

    }
}
