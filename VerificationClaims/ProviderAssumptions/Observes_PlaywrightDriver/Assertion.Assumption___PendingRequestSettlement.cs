//◆ Scope: Observe pending-request settlement when the cached browser SDK owner disposes its driver.
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ Scope:
    //◆   Covers:     Declared cached Playwright and pinned Chrome, actual admitted page request, exact handles and
    //◆               clean child Job. Four independent routes observed within this control’s 10-second bound.
    //◆   Excludes:   Mega production behavior, permanent non-settlement or identification of any historical
    //◆               pending-task failure.
    public sealed class PendingRequestSettlementAssumptionTest
    {
        private readonly ITestOutputHelper _output;

        public PendingRequestSettlementAssumptionTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Dispose while Chrome and its driver are alive with the request still pending.
        //◇   Because:    Killing the root first could settle the request before the subject premise exists.
        [Fact]
        public void PendingPageRequest_SettlesAfterItsOwnerDisposedTheDriver_WhenChromeAndThatDriverWereBothStillAlive()
        {
            SettlementRun run = Completed(DriverSettlementChild.DisposeAliveArm);
            run.Check(() =>
            {
                Assert.Equal("true", run.Record.Read("rootAliveBeforeDispose"));
                Assert.Equal("true", run.Record.Read("driverAliveBeforeDispose"));
                Assert.Equal("true", run.Record.Read("requestPendingBeforeDispose"));
                Assert.Equal("true", run.Record.Read("disposeReturned"));
                Assert.Equal("true", run.Record.Read("driverExitObserved"));
                Assert.True(run.Record.Flag("completed"),
                    "the request was still unsettled " + run.Record.Read("completionBoundMs")
                    + " ms after its owner's own disposal returned and that exact driver's exit was observed, which is this control's own bound and not a claim that it never settles: "
                    + run.Describe());
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe bounded root-loss fault before disposal while the driver is alive.
        //◇   Because:    This separates root loss from driver loss and avoids relying on the instant after kill.
        [Fact]
        public void PendingPageRequest_FaultsOnBrowserRootLoss_BeforeItsOwnerDisposedAnything()
        {
            SettlementRun run = Completed(DriverSettlementChild.RootLossArm);
            run.Check(() =>
            {
                Assert.Equal("true", run.Record.Read("requestPendingBeforeRootLoss"));
                Assert.Equal("true", run.Record.Read("driverAliveBeforeDispose"));
                Assert.Equal("true", run.Record.Read("settledBeforeDispose"));
                Assert.Equal("Faulted", run.Record.Read("statusFinal"));
                Assert.NotEqual("none", run.Record.Read("faultType"));
                Assert.Equal("true", run.Record.Read("disposeReturned"));
                Assert.Equal("true", run.Record.Read("driverExitObserved"));
            });
        }

        [Fact]
        public void PendingPageRequest_FaultsOnDriverLoss_WhenTheTransportClosedBeforeItsOwnerDisposedAnything()
        {
            SettlementRun run = Completed(DriverSettlementChild.DriverLossArm);
            run.Check(() =>
            {
                Assert.Equal("false", run.Record.Read("driverAliveBeforeDispose"));
                Assert.Equal("true", run.Record.Read("driverExitObserved"));
                Assert.True(run.Record.Flag("completed"), "the request never settled after the driver's transport closed: " + run.Describe());
                Assert.Equal("Faulted", run.Record.Read("statusFinal"));
                Assert.NotEqual("none", run.Record.Read("faultType"));
            });
        }

        [Fact]
        public void PendingPageRequest_CompletesWithThePagesOwnValue_WhenItsPromiseResolves()
        {
            SettlementRun run = Completed(DriverSettlementChild.HealthyArm);
            run.Check(() =>
            {
                Assert.Equal("RanToCompletion", run.Record.Read("statusFinal"));
                Assert.Equal("settled-by-the-page", run.Record.Read("value"));
                Assert.Equal("none", run.Record.Read("faultType"));
                Assert.Equal("true", run.Record.Read("disposeReturned"));
                Assert.Equal("true", run.Record.Read("driverExitObserved"));
            });
        }

        //◆ Precondition: Establish the pinned executable, exact driver and browser request admission plus ordinary Job
        //◆               drain before judging a route. The child's own read of its Job down to itself is part of that
        //◆               premise: the outer Job's forced cleanup is no longer the first thing to notice a survivor.
        private SettlementRun Completed(string arm)
        {
            SettlementRun run = DriverSettlementChild.Run(arm);
            _output.WriteLine(arm + ": " + run.Describe());
            Assert.NotNull(run.Job);
            Assert.True(run.Job.NormalCompletion, "the arm's own child did not complete normally inside its Job: " + run.Describe());
            Assert.False(run.Job.ForcedCleanup);
            Assert.True(run.Job.CleanupConfirmed);
            Assert.Equal(0, run.Job.LiveMembers);
            Assert.NotNull(run.Record);
            Assert.Null(run.Record.Read("premise"));
            Assert.Null(run.Record.Read("childFault"));
            Assert.Equal(0, run.Job.ExitCode);
            Assert.Equal(arm, run.Record.Read("arm"));
            Assert.Equal(PinnedProof.ChromeSha256, run.Record.Read("chromeSha256"));
            Assert.True(run.Record.Flag("admissionWitness"), "Chrome never witnessed the request this arm claims to have made: " + run.Describe());
            Assert.Equal("1", run.Record.Read("driverCandidates"));
            Assert.Equal("true", run.Record.Read("driverHandleRetained"));
            Assert.Contains(run.Record.Read("driverMainModule"), new[] { "expected", "unavailable" });
            Assert.Equal("exited", run.Record.Read("chromeKilled"));
            Assert.Equal("self-only", run.Record.Read("jobJoin"));
            return run;
        }
    }
}
