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
            Check(ContextResponseRouting.HostHttpArm, record =>
            {
                Assert.Equal("200", record.Read("documentStatus"));
                Assert.Equal("fetch-body", record.Read("fetchBody"));
                Assert.Equal("worker-body", record.Read("workerBody"));
                Assert.Equal("popup-body", record.Read("popupBody"));
                Assert.Equal("true", record.Read("beaconQueued"));
                foreach (string path in new[] { "/page", "/fetch", "/worker.js", "/worker-data", "/popup", "/beacon" })
                    Assert.Equal("true", record.Read("routed" + path));
                Assert.Equal("0", record.Read("unknownRoutes"));
                Assert.Equal(record.Read("httpRoutes"), record.Read("httpRouteExits"));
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
                Assert.Equal("registered", record.Read("workerControlRegistration"));
                Assert.Equal("1", record.Read("workerControlCount"));
                Assert.Equal("1", record.Read("workerControlRequests"));
                Assert.Equal("1", record.Read("socketControlRequests"));
                Assert.Equal("blocked", record.Read("serviceWorkerRegistration"));
                Assert.Equal("0", record.Read("serviceWorkers"));
                Assert.Equal("1", record.Read("websocketRoutes"));
                Assert.Equal("1008", record.Read("websocketCloseCode"));
                Assert.Equal("0", record.Read("websocketBackendRequests"));
                Assert.Equal("1", record.Read("serviceWorkerBackendRequests"));
                Assert.Equal("0", record.Read("blockedWorkerRoutes"));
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
                Assert.Equal("true", record.Read("closeCompletedBeforeRelease"));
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

        //◇ CiteReliedOnFact:
        //◇   Source: Chrome.HostRules@b798f9e53a98
        //◇   Fact: The pinned browser's start-time mapping must affect direct and redirected endpoints.
        [Fact]
        public void BrowserHostRules_KeepAllowedNativeNavigationAndFakes_AndFenceADeniedNameAndIPv4Literal()
        {
            Check(ContextResponseRouting.HostControlArm, record =>
            {
                Assert.Equal("completed", record.Read("hostFence/denied-name"));
                Assert.Equal("1", record.Read("hostFenceBackend/denied-name"));
                Assert.Equal("1", record.Read("hostFenceBackend/hop-denied"));
                Assert.Equal("1", record.Read("hostFenceBackend/worker-target"));
                Assert.Equal("1", record.Read("hostFenceBackend/socket-target"));
                foreach (string path in new[] { "/denied-ip", "/denied-ipv6", "/denied-https" })
                    Assert.Contains("ERR_CONNECTION_REFUSED", record.Read("hostFenceFault" + path));
            });
            Check(ContextResponseRouting.HostFenceArm, record =>
            {
                Assert.Equal("true", record.Read("hostFenceOnline"));
                Assert.Equal("200", record.Read("hostFenceAllowed"));
                Assert.Equal("200", record.Read("hostFenceAllowedRedirect"));
                Assert.Equal("127.0.0.1", record.Read("hostFenceRedirectHost"));
                Assert.Equal("200", record.Read("hostFenceFake"));
                Assert.Equal("host-fenced fake", record.Read("hostFenceFakeBody"));
                foreach (string path in new[] { "/denied-name", "/denied-ip", "/denied-redirect", "/denied-ipv6", "/denied-https" })
                {
                    Assert.Equal("failed", record.Read("hostFence" + path));
                    Assert.Contains("ERR_NAME_NOT_RESOLVED", record.Read("hostFenceFault" + path));
                }
                Assert.Equal("1", record.Read("hostFenceBackend/denied-redirect"));
                Assert.Equal("finished", record.Read("hostFenceWorker"));
                Assert.Equal("true", record.Read("hostFenceSocketEnded"));
                foreach (string path in new[] { "/denied-name", "/denied-ip", "/hop-denied", "/worker-target", "/socket-target" })
                    Assert.Equal("0", record.Read("hostFenceBackend" + path));
                Assert.Equal("blocked", record.Read("routedFavicon"));
                Assert.Equal("0", record.Read("hostFenceBackend/favicon.ico"));
                Assert.Equal("icon-body", record.Read("unroutedFavicon"));
                Assert.Equal("1", record.Read("unroutedFaviconRequests"));
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: Chrome.HostRules@b798f9e53a98
        //◇   Fact: A native subresource from a fulfilled document still obeys the browser's own network checks.
        [Fact]
        public void FulfilledLoopbackDocument_IsBlockedFromNativeLocalScripts_WhileTheLiveDocumentKeepsItsPermission()
        {
            foreach (string arm in new[] { ContextResponseRouting.ScriptIpArm, ContextResponseRouting.ScriptDnsArm })
                Check(arm, record =>
                {
                    output.WriteLine(arm + " result=" + record.Read("scriptResult") + " routes="
                        + record.Read("scriptRoutes") + " backend=" + record.Read("scriptBackend") + " fault="
                        + record.Read("scriptFailure") + " console=" + record.Read("scriptConsole")
                        + " network=" + record.Read("scriptNetwork") + " issue=" + record.Read("scriptIssue"));
                    Assert.Equal("error", record.Read("scriptResult"));
                    Assert.Equal("1", record.Read("scriptRoutes"));
                    Assert.Equal("0", record.Read("scriptBackend"));
                    Assert.Contains("LocalNetworkAccessPermissionDenied", record.Read("scriptNetwork"));
                    Assert.Contains("\"initiatorIPAddressSpace\":\"Unknown\"", record.Read("scriptIssue"));
                    Assert.Equal("loaded", record.Read("liveScriptResult"));
                    Assert.Equal("1", record.Read("liveScriptBackend"));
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
