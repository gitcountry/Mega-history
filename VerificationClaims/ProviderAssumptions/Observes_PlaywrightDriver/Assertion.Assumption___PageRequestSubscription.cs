//◆ Scope: Observe that one page's Request subscription sees each of its own fetches once.
using System.Globalization;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ Scope:
    //◆   Covers:     Pinned Chrome and the cached SDK in one clean child Job. A page with Request and Response
    //◆               handlers fetches one loopback path a fixed number of times; its Request handler sees each fetch
    //◆               exactly once, its Response handler sees each answer, and the server's own log served each one.
    //◆   Excludes:   What the subscription costs. Mega's provider.
    public sealed class PageRequestSubscriptionAssumptionTest
    {
        private readonly ITestOutputHelper _output;

        public PageRequestSubscriptionAssumptionTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count the server's own log beside the page's events.
        //◇   Because:    The events alone cannot show that each fetch reached the server rather than a cache.
        [Fact]
        public void PageRequestSubscription_SeesEachOfItsPagesFetchesOnce_AndTheServerServesEachOne()
        {
            SettlementRun run = DriverSettlementChild.Run(DriverSettlementChild.RequestSubscriptionArm);
            run.Check(() =>
            {
                _output.WriteLine(run.Describe());
                Assert.NotNull(run.Job);
                Assert.True(run.Job.NormalCompletion, "the arm's own child did not complete normally: " + run.Describe());
                Assert.False(run.Job.ForcedCleanup);
                Assert.True(run.Job.CleanupConfirmed);
                Assert.Equal(0, run.Job.LiveMembers);
                Assert.NotNull(run.Record);
                Assert.Null(run.Record.Read("premise"));
                Assert.Null(run.Record.Read("childFault"));
                Assert.Equal(0, run.Job.ExitCode);
                Assert.Equal(DriverSettlementChild.RequestSubscriptionArm, run.Record.Read("arm"));
                Assert.Equal(PinnedProof.ChromeSha256, run.Record.Read("chromeSha256"));
                Assert.Equal("1", run.Record.Read("driverCandidates"));
                Assert.Equal("exited", run.Record.Read("chromeKilled"));
                Assert.Equal("self-only", run.Record.Read("jobJoin"));

                string each = PageRequestSubscription.Fetches.ToString(CultureInfo.InvariantCulture);
                Assert.Equal(each, run.Record.Read("subscriptionRequests"));
                Assert.Equal(each, run.Record.Read("subscriptionResponses"));
                Assert.Equal(each, run.Record.Read("subscriptionServedPings"));
            });
        }
    }
}
