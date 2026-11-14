//◆ Scope: Measure one page's Request subscription against a page without one, inside the settlement child.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Microsoft.Playwright;

namespace Mega.Tests.ProviderAssumptions.Observes_PlaywrightDriver
{
    //◆ Scope:
    //◆   Covers:     Two pages of one context on one loopback origin fetch one path in alternating blocks. Both carry
    //◆               a Response handler, as every Mega page does; only the watched page also carries a Request
    //◆               handler that, like Mega's with no window open, counts under a lock and returns. Each block
    //◆               records its in-page time, the driver's processor time and this child's processor time.
    //◆   Excludes:   Mega's provider. Assertions, which the assumption test owns.
    internal static class RequestSubscriptionCost
    {
        internal const int Blocks = 6;
        internal const int Fetches = 500;
        internal const int Warm = 10;
        private const int SettleWaitMs = 30000;
        private const int PollMs = 5;
        private const string Loop = "async (n) => { const start = performance.now(); for (let i = 0; i < n; i++) {"
            + " const answer = await fetch('/ping'); await answer.text(); } return performance.now() - start; }";

        //◆ Invariant:    Read processor time only after the block's last response event reached this process, so
        //◆               the driver's and this process's work for that block has already happened.
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows process times.
        //◇   Fact:       They advance in scheduler ticks of about 15.6 ms, so a block needs hundreds of fetches before
        //◇               a difference per fetch is finer than a tenth of a millisecond.
        internal static int Observe(StringBuilder record, IBrowserContext context, IPage watched, Process driver)
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, "<p>cost</p>", "text/html; charset=utf-8"));
                server.Answer("/ping", new LoopbackHttpAnswer(200, "pong"));
                IPage plain = context.NewPageAsync().GetAwaiter().GetResult();
                var gate = new object();
                var counts = new int[3];
                watched.Request += (sender, request) => { lock (gate) { if (Pinged(request.Url)) counts[0]++; } };
                watched.Response += (sender, response) => { lock (gate) { if (Pinged(response.Url)) counts[1]++; } };
                plain.Response += (sender, response) => { lock (gate) { if (Pinged(response.Url)) counts[2]++; } };
                watched.GotoAsync(server.Origin + "/page").GetAwaiter().GetResult();
                plain.GotoAsync(server.Origin + "/page").GetAwaiter().GetResult();
                watched.EvaluateAsync<double>(Loop, Warm).GetAwaiter().GetResult();
                plain.EvaluateAsync<double>(Loop, Warm).GetAwaiter().GetResult();
                if (!Reached(gate, counts, 1, Warm) || !Reached(gate, counts, 2, Warm))
                {
                    record.Append("premise=warm-responses-unseen\n");
                    return 3;
                }
                var pageMs = new[] { new StringBuilder(), new StringBuilder() };
                var driverMs = new[] { new StringBuilder(), new StringBuilder() };
                var childMs = new[] { new StringBuilder(), new StringBuilder() };
                using (Process self = Process.GetCurrentProcess())
                {
                    for (int block = 0; block < Blocks * 2; block++)
                    {
                        int side = block % 2;
                        IPage page = side == 0 ? plain : watched;
                        int expected = Warm + (block / 2 + 1) * Fetches;
                        driver.Refresh();
                        self.Refresh();
                        TimeSpan driverBefore = driver.TotalProcessorTime;
                        TimeSpan childBefore = self.TotalProcessorTime;
                        double inPage = page.EvaluateAsync<double>(Loop, Fetches).GetAwaiter().GetResult();
                        if (!Reached(gate, counts, side == 0 ? 2 : 1, expected))
                        {
                            record.Append("premise=block-responses-unseen\n");
                            return 3;
                        }
                        driver.Refresh();
                        self.Refresh();
                        Append(pageMs[side], inPage);
                        Append(driverMs[side], (driver.TotalProcessorTime - driverBefore).TotalMilliseconds);
                        Append(childMs[side], (self.TotalProcessorTime - childBefore).TotalMilliseconds);
                    }
                }
                lock (gate)
                {
                    record.Append("costBlocks=").Append(Number(Blocks)).Append('\n');
                    record.Append("costFetches=").Append(Number(Fetches)).Append('\n');
                    record.Append("costWatchedRequests=").Append(Number(counts[0])).Append('\n');
                    record.Append("costWatchedResponses=").Append(Number(counts[1])).Append('\n');
                    record.Append("costPlainResponses=").Append(Number(counts[2])).Append('\n');
                }
                int served = 0;
                foreach (LoopbackHttpRequest request in server.Requests()) if (request.Path == "/ping") served++;
                record.Append("costServedPings=").Append(Number(served)).Append('\n');
                record.Append("costPlainPageMs=").Append(pageMs[0]).Append('\n');
                record.Append("costWatchedPageMs=").Append(pageMs[1]).Append('\n');
                record.Append("costPlainDriverCpuMs=").Append(driverMs[0]).Append('\n');
                record.Append("costWatchedDriverCpuMs=").Append(driverMs[1]).Append('\n');
                record.Append("costPlainChildCpuMs=").Append(childMs[0]).Append('\n');
                record.Append("costWatchedChildCpuMs=").Append(childMs[1]).Append('\n');
                plain.CloseAsync().GetAwaiter().GetResult();
                return 0;
            }
        }

        private static bool Pinged(string url)
        {
            return url != null && url.EndsWith("/ping", StringComparison.Ordinal);
        }

        private static bool Reached(object gate, int[] counts, int at, int expected)
        {
            Stopwatch wall = Stopwatch.StartNew();
            while (wall.ElapsedMilliseconds < SettleWaitMs)
            {
                lock (gate) if (counts[at] >= expected) return true;
                Thread.Sleep(PollMs);
            }
            return false;
        }

        private static void Append(StringBuilder list, double milliseconds)
        {
            if (list.Length > 0) list.Append(',');
            list.Append(milliseconds.ToString("F1", CultureInfo.InvariantCulture));
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
