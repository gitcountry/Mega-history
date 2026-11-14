//◆ Scope: Count one page's Request and Response events for its own fetches, inside the settlement child.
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
    //◆   Covers:     One page on a loopback origin fetches one path a fixed number of times, one after another. Its
    //◆               Request handler, like Mega's with no window open, counts under a lock and returns; its Response
    //◆               handler, which every Mega page carries, counts beside it. The server's own log counts what it
    //◆               served.
    //◆   Excludes:   Mega's provider. Assertions, which the assumption test owns. Any timing.
    internal static class PageRequestSubscription
    {
        internal const int Fetches = 50;
        private const int SettleWaitMs = 30000;
        private const int PollMs = 5;
        private const string Loop = "async (n) => { for (let i = 0; i < n; i++) {"
            + " const answer = await fetch('/ping'); await answer.text(); } return n; }";

        //◆ Invariant:    Read the counts only after the page's last response event reached this process.
        internal static int Observe(StringBuilder record, IPage page)
        {
            using (var server = new LoopbackHttpServer())
            {
                server.Answer("/page", new LoopbackHttpAnswer(200, "<p>requests</p>", "text/html; charset=utf-8"));
                server.Answer("/ping", new LoopbackHttpAnswer(200, "pong"));
                var gate = new object();
                var counts = new int[2];
                page.Request += (sender, request) => { lock (gate) { if (Pinged(request.Url)) counts[0]++; } };
                page.Response += (sender, response) => { lock (gate) { if (Pinged(response.Url)) counts[1]++; } };
                page.GotoAsync(server.Origin + "/page").GetAwaiter().GetResult();
                page.EvaluateAsync<int>(Loop, Fetches).GetAwaiter().GetResult();
                if (!Reached(gate, counts, 1, Fetches))
                {
                    record.Append("premise=responses-unseen\n");
                    return 3;
                }
                lock (gate)
                {
                    record.Append("subscriptionRequests=").Append(Number(counts[0])).Append('\n');
                    record.Append("subscriptionResponses=").Append(Number(counts[1])).Append('\n');
                }
                int served = 0;
                foreach (LoopbackHttpRequest request in server.Requests()) if (request.Path == "/ping") served++;
                record.Append("subscriptionServedPings=").Append(Number(served)).Append('\n');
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

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
