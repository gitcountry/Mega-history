//◆ Observes whether the cached browser SDK settles a request still outstanding when its owner disposes it.
//◆ Best-known arts: provider contract testing; differential route controls.
//◇ Minimal sufficiency: the real public request and the real losses, with no Mega production on the path.
using System;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ The claim is about Microsoft.Playwright 1.61.0 as cached here, driving the pinned Chrome 1228: when one
    //◆  public page request is still outstanding, does its Task settle? No Mega production runs on the tested
    //◆  path - no provider, no owned-process box, no product witness asset - so nothing here is evidence about
    //◆  any Mega component, and in particular this is NOT a proof of the identity of the one unattributed
    //◆  pending-task failure in the Browser suite: it can show that a class of non-settlement exists and is
    //◆  reachable, never that that survivor was of this class.
    //◆ Every arm establishes its own premises positively before it claims anything: the pinned image by hash,
    //◆  the staged driver image, the browser's own published endpoint, the request EXECUTED by Chrome (its own
    //◆  console event for this exact marker), the exact retained identities, and the losses observed through the
    //◆  handles this control holds. An arm that cannot establish one of them fails as an unmet premise and is
    //◆  never read as an observation of the SDK.
    //◆ Containment is the launcher's own Job: each arm is a fresh child of this assembly, and the child, the
    //◆  SDK driver and the whole Chrome tree are its members. Ordinary completion with no live member and no
    //◆  forced cleanup is required of every arm - a forced cleanup is a failure here, never a pass.
    //◆ Four arms: one subject (the owner's own disposal with both peers alive) and three controls (the
    //◆  browser root's loss, the driver's loss, and a request that resolves by itself). Each arm reads its task
    //◆  within this control's own 10 s completion bound, which the records and messages name: an unsettled task
    //◆  is reported as unsettled within that bound and never as one that never settles.
    public sealed class PendingRequestSettlementAssumptionTest
    {
        private readonly ITestOutputHelper _output;

        public PendingRequestSettlementAssumptionTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◆ The subject, and the only arm whose answer is open: the owner disposes its own driver while BOTH
        //◆  peers are still alive and one of its requests is still outstanding. That is the lifetime the caller
        //◆  contract is about, and the duty asserted is the healthy one — such a request settles, one way or
        //◆  another, once its owner has disposed the connection it was submitted on and that driver's exit is
        //◆  observed. The browser root is killed only afterwards, as this arm's own cleanup.
        //◆ It replaces an earlier arm that killed the browser root FIRST. That arrangement could never reach
        //◆  this premise: the run of 2026-11-06 recorded the request already Faulted by then, which is now the
        //◆  separate control below rather than a subject.
        //◇ This cached 1.61 may fail this behaviourally, with every premise met. That red is the causal
        //◇ finding and is deliberately not encoded as a pass. An unsettled task is reported as unsettled within
        //◇ this control's own bound, which the message names; it is never read as "never settles".
        [Fact]
        public void PendingPageRequest_SettlesAfterItsOwnerDisposedTheDriver_WhenChromeAndThatDriverWereBothStillAlive()
        {
            SettlementRun run = Completed(DriverSettlementChild.DisposeAliveArm);
            Assert.Equal("true", run.Record.Read("rootAliveBeforeDispose"));
            Assert.Equal("true", run.Record.Read("driverAliveBeforeDispose"));
            Assert.Equal("true", run.Record.Read("requestPendingBeforeDispose"));
            Assert.Equal("true", run.Record.Read("disposeReturned"));
            Assert.Equal("true", run.Record.Read("driverExitObserved"));
            Assert.True(run.Record.Flag("completed"),
                "the request was still unsettled " + run.Record.Read("completionBoundMs")
                + " ms after its owner's own disposal returned and that exact driver's exit was observed, which is this control's own bound and not a claim that it never settles: "
                + run.Describe());
        }

        //◆ The route control for what the earlier arrangement actually observed, which must pass: with the same
        //◆  outstanding request, the browser ROOT is lost and the request settles as a fault BEFORE this owner
        //◆  has disposed anything. The ordering is its own recorded fact, so nothing is inferred from the order
        //◆  of a record's lines. It separates the routes and is no evidence about any other survivor's identity.
        [Fact]
        public void PendingPageRequest_FaultsOnBrowserRootLoss_BeforeItsOwnerDisposedAnything()
        {
            SettlementRun run = Completed(DriverSettlementChild.RootLossArm);
            Assert.Equal("true", run.Record.Read("requestPendingBeforeRootLoss"));
            Assert.Equal("Faulted", run.Record.Read("statusAfterRootLoss"));
            Assert.Equal("true", run.Record.Read("settledBeforeDispose"));
            Assert.Equal("Faulted", run.Record.Read("statusFinal"));
            Assert.NotEqual("none", run.Record.Read("faultType"));
            Assert.Equal("true", run.Record.Read("disposeReturned"));
            Assert.Equal("true", run.Record.Read("driverExitObserved"));
        }

        //◆ The route control, which must pass: the driver's own transport closes while the owner has disposed
        //◆  nothing. That is a different path through the SDK, and keeping it separate is what stops the two
        //◆  being conflated. The request must settle, and it must settle as a fault rather than a value.
        [Fact]
        public void PendingPageRequest_FaultsOnDriverLoss_WhenTheTransportClosedBeforeItsOwnerDisposedAnything()
        {
            SettlementRun run = Completed(DriverSettlementChild.DriverLossArm);
            Assert.Equal("false", run.Record.Read("driverAliveBeforeDispose"));
            Assert.Equal("true", run.Record.Read("driverExitObserved"));
            Assert.True(run.Record.Flag("completed"), "the request never settled after the driver's transport closed: " + run.Describe());
            Assert.Equal("Faulted", run.Record.Read("statusFinal"));
            Assert.NotEqual("none", run.Record.Read("faultType"));
        }

        //◆ The healthy control, which must pass: the same admitted request resolves by itself and carries the
        //◆  page's own value, so a request that never settles in another arm cannot be this arrangement's doing.
        [Fact]
        public void PendingPageRequest_CompletesWithThePagesOwnValue_WhenItsPromiseResolves()
        {
            SettlementRun run = Completed(DriverSettlementChild.HealthyArm);
            Assert.Equal("RanToCompletion", run.Record.Read("statusFinal"));
            Assert.Equal("settled-by-the-page", run.Record.Read("value"));
            Assert.Equal("none", run.Record.Read("faultType"));
            Assert.Equal("true", run.Record.Read("disposeReturned"));
            Assert.Equal("true", run.Record.Read("driverExitObserved"));
        }

        //◆ one arm's child, with the containment and premise facts every arm owes before its own claim: the
        //◆  child ended normally inside its Job with no live member and no forced cleanup, it wrote its record,
        //◆  it established the pinned browser and staged driver, it identified exactly one driver of its own, and
        //◆  Chrome itself witnessed the request. The arm's own outcome is asserted by its caller.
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
            //◆ exactly one candidate driver, its handle retained before anything was required of it, and its
            //◆  main module either the expected image or honestly unavailable. The birth agreement itself is the
            //◆  child's own refusal: a drift past the query's resolution leaves a premise line instead.
            Assert.Equal("1", run.Record.Read("driverCandidates"));
            Assert.Equal("true", run.Record.Read("driverHandleRetained"));
            Assert.Contains(run.Record.Read("driverMainModule"), new[] { "expected", "unavailable" });
            //◆ the browser root's loss is this arm's own observation through the handle it held, so an
            //◆  unconfirmed or unestablished kill never stands in for it.
            Assert.Equal("exited", run.Record.Read("chromeKilled"));
            return run;
        }
    }
}
