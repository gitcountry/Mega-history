//◆ Scope: Observe one page's Request subscription and write out its cost per request against a page without one.
using System.Globalization;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ Scope:
    //◆   Covers:     Pinned Chrome and the cached SDK in one clean child Job. A page with Request and Response
    //◆               handlers and a page with a Response handler alone fetch one loopback path in alternating blocks;
    //◆               the watched page's Request handler sees each of its page's fetches once, and every fetch of both
    //◆               pages is served and answered. Each block's in-page, driver and child times are written out.
    //◆   Excludes:   Any bound on the cost itself, which depends on the host's load. Mega's provider.
    public sealed class RequestSubscriptionCostAssumptionTest
    {
        private readonly ITestOutputHelper _output;

        public RequestSubscriptionCostAssumptionTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare against a page that keeps a Response handler, not one with no handler at all.
        //◇   Because:    Every Mega page already subscribes to responses; only the Request subscription is added.
        [Fact]
        public void PageRequestSubscription_SeesEachOfItsPagesFetchesOnce_BesideAPageServedAlikeWithoutOne()
        {
            SettlementRun run = DriverSettlementChild.Run(DriverSettlementChild.RequestCostArm);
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
            Assert.Equal(DriverSettlementChild.RequestCostArm, run.Record.Read("arm"));
            Assert.Equal(PinnedProof.ChromeSha256, run.Record.Read("chromeSha256"));
            Assert.Equal("1", run.Record.Read("driverCandidates"));
            Assert.Equal("exited", run.Record.Read("chromeKilled"));

            int each = RequestSubscriptionCost.Warm + RequestSubscriptionCost.Blocks * RequestSubscriptionCost.Fetches;
            Assert.Equal(Number(each), run.Record.Read("costWatchedRequests"));
            Assert.Equal(Number(each), run.Record.Read("costWatchedResponses"));
            Assert.Equal(Number(each), run.Record.Read("costPlainResponses"));
            Assert.Equal(Number(2 * each), run.Record.Read("costServedPings"));
            foreach (string name in new[] { "PageMs", "DriverCpuMs", "ChildCpuMs" })
            {
                double plain = Median(run.Record.Read("costPlain" + name));
                double watched = Median(run.Record.Read("costWatched" + name));
                _output.WriteLine(name + " median per block of " + Number(RequestSubscriptionCost.Fetches)
                    + ": plain " + Text(plain) + ", watched " + Text(watched) + "; difference per request "
                    + Text((watched - plain) / RequestSubscriptionCost.Fetches));
            }
        }

        private static double Median(string blocks)
        {
            Assert.NotNull(blocks);
            double[] values = blocks.Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture))
                .OrderBy(v => v).ToArray();
            Assert.Equal(RequestSubscriptionCost.Blocks, values.Length);
            int middle = values.Length / 2;
            return values.Length % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Text(double value)
        {
            return value.ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
