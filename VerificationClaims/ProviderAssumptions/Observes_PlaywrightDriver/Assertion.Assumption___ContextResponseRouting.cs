//◆ Scope: Pin context HTTP interception, independent API traffic, blocked channels and held-handler cleanup.
using System;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◇ CiteReliedOnFact:
    //◇   Source: Playwright.ContextRouting@1.63.0
    //◇   Fact: Context routes precede all test pages; worker and WebSocket boundaries need actual SDK observations.
    public sealed class ContextResponseRoutingAssumptionTest
    {
        private readonly ITestOutputHelper output;
        public ContextResponseRoutingAssumptionTest(ITestOutputHelper output) { this.output = output; }

        [Fact]
        public void ContextRoutes_SeeFirstDocumentFetchWorkerPopupAndBeacon_AndAbortAnUnmatchedDocument()
        {
            Check(ContextResponseRouting.HttpArm, record =>
            {
                Assert.Equal("200", record.Read("documentStatus"));
                Assert.Equal("fetch-body", record.Read("fetchBody"));
                Assert.Equal("worker-body", record.Read("workerBody"));
                Assert.Equal("popup-body", record.Read("popupBody"));
                Assert.Equal("true", record.Read("beaconQueued"));
                foreach (string path in new[] { "/page", "/fetch", "/worker.js", "/worker-data", "/popup", "/beacon" })
                    Assert.Equal("true", record.Read("routed" + path));
                Assert.Equal("0", record.Read("unknownRoutes"));
                Assert.Equal("0", record.Read("fakeBackendRequests"));
                Assert.Equal("1", record.Read("abortedRoutes"));
                Assert.Equal("failed", record.Read("unmatchedNavigation"));
                Assert.Equal("true", record.Read("unmatchedBlockedCode"));
                Assert.Equal("0", record.Read("unmatchedBackendRequests"));
            });
        }

        [Fact]
        public void ContextPolicy_BlocksServiceWorkerRegistrationAndClosesRoutedSockets_WithoutBackendTraffic()
        {
            Check(ContextResponseRouting.BlockArm, record =>
            {
                Assert.Equal("true", record.Read("serviceWorkerAvailable"));
                Assert.Equal("blocked", record.Read("serviceWorkerRegistration"));
                Assert.Equal("0", record.Read("serviceWorkers"));
                Assert.Equal("1", record.Read("websocketRoutes"));
                Assert.Equal("true", record.Read("websocketEnded"));
                Assert.Equal("0", record.Read("websocketBackendRequests"));
                Assert.Equal("0", record.Read("serviceWorkerBackendRequests"));
            });
        }

        [Fact]
        public void IndependentApiContext_BypassesBrowserRoutes_AndReachesTheCalibratedBackend()
        {
            Check(ContextResponseRouting.ApiArm, record =>
            {
                Assert.Equal("203", record.Read("isolatedStatus"));
                Assert.Equal("isolated-body", record.Read("isolatedBody"));
                Assert.Equal("0", record.Read("apiBrowserRoutes"));
                Assert.Equal("1", record.Read("isolatedBackendRequests"));
            });
        }

        [Fact]
        public void HeldRoute_SettlesAfterContextCloseAndExplicitRelease_AndLeavesAFreshContextUsable()
        {
            Check(ContextResponseRouting.CloseArm, record =>
            {
                Assert.Equal("1", record.Read("heldCallbacks"));
                Assert.Equal("true", record.Read("heldHandlerSettled"));
                Assert.Equal("0", record.Read("heldBackendRequests"));
                Assert.Equal("200", record.Read("healthyAfterClose"));
                //◆ BoundInference:
                //◆   From: One collected terminal SDK task and the arm's confirmed unforced Job cleanup.
                //◆   Warrants: No handler or SDK operation from this course was silently left acting.
                //◆   LeavesOpen: Whether close alone cancelled it before the test released its own gate.
                Assert.Contains(record.Read("heldFulfillmentStatus"), new[] { "RanToCompletion", "Faulted", "Canceled" });
                Assert.Contains(record.Read("heldNavigation"), new[] { "completed", "closed" });
            });
        }

        private void Check(string arm, Action<SettlementRecord> assertion)
        {
            SettlementRun run = DriverSettlementChild.Run(arm);
            run.Check(() =>
            {
                output.WriteLine(run.Describe());
                Assert.NotNull(run.Job);
                Assert.True(run.Job.NormalCompletion, run.Describe());
                Assert.True(run.Job.CleanupConfirmed, run.Describe());
                Assert.False(run.Job.ForcedCleanup);
                Assert.Equal(0, run.Job.LiveMembers);
                Assert.Equal(0, run.Job.ExitCode);
                Assert.NotNull(run.Record);
                Assert.Null(run.Record.Read("premise"));
                Assert.Null(run.Record.Read("childFault"));
                Assert.Equal(arm, run.Record.Read("arm"));
                Assert.Equal(PinnedProof.ChromeSha256, run.Record.Read("chromeSha256"));
                Assert.Equal("1", run.Record.Read("driverCandidates"));
                Assert.Equal("self-only", run.Record.Read("jobJoin"));
                Assert.Equal("200", run.Record.Read("calibrationStatus"));
                Assert.Equal("1", run.Record.Read("calibrationServed"));
                assertion(run.Record);
            });
        }
    }
}
