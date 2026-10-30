// ◆ Exercises the neutral SlimSteps await-marker barrier through the real owned driver: an exact pre-published nonce
//   lets the script complete, a wrong one fails visibly on the marker's own short bound. Driver/helper scope: no Mega
//   instance is made, so no product state, host, browser or media behavior is exercised or claimed.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class LiveSuccessorMarkerBarrierToolTest
    {
        // [Constraint] The marker wait this control gives the barrier, short on purpose: the permitted run's own
        //   reported span must fit inside it and stay below the whole launch, and the refused run must report this
        //   exact clamped bound, so the barrier's wait is read apart from the driver's start, handshake and cleanup.
        private const int MarkerBoundMs = 1500;

        // [Constraint] Scripts hold only the barrier step, so the driver makes no Slim instance and answers nothing;
        //   a reported answer here would mean the control had reached product behavior it must not touch.
        private const int NoAnswers = 0;

        [Fact]
        public void AwaitMarker_LetsTheScriptCompleteOnItsExactNonce_AndFailsVisiblyWithOwnedCleanupOnAWrongOne()
        {
            var permitted = new StockRunnerCase();
            string nonce = Guid.NewGuid().ToString("N");
            string marker = permitted.NewFile("barrier-marker.txt");
            File.WriteAllText(marker, nonce, new UTF8Encoding(false));
            SlimRun pass = permitted.Run(StockRunnerCase.Step("await-marker", marker, nonce, Bound()));

            Assert.True(pass.Launch.NormalCompletion && pass.Launch.ExitCode == FixtureEntryChild.Completed, pass.Describe());
            Assert.True(pass.Transport == null && pass.RunnerExit == "0" && pass.Drained, pass.Describe());
            Assert.Equal(NoAnswers, pass.Answers.Length);
            string[] matched = Reported(pass, "await-marker matched");
            Assert.True(matched != null && matched.Length == 4, pass.Describe());
            Assert.Equal(marker, ChildText.Decode(matched[2]));

            // [Constraint] The barrier's own waited span, from its own report line: at most the bound it was given,
            //   and strictly less than the whole launch, so the pass is the marker's and not the process's elapsed.
            long waited = Number(ChildText.Decode(matched[3]));
            Assert.True(waited >= 0 && waited <= MarkerBoundMs, "marker wait " + matched[3] + " " + pass.Describe());
            Assert.True(waited < pass.Launch.ElapsedMs, "marker wait " + waited + " vs launch " + pass.Launch.ElapsedMs);

            var refused = new StockRunnerCase();
            string expected = Guid.NewGuid().ToString("N"), published = Guid.NewGuid().ToString("N");
            string other = refused.NewFile("barrier-marker.txt");
            File.WriteAllText(other, published, new UTF8Encoding(false));
            SlimRun stop = refused.Run(StockRunnerCase.Step("await-marker", other, expected, Bound()));

            // [Constraint] A wrong nonce is a clearly negative run that still establishes exact owned cleanup, and it
            //   certifies no healthy-path promise of any kind. What this control requires is intrinsic to this
            //   repository's own driver: the barrier reports a timeout naming its own path, clamped bound and the text
            //   it actually read; that fault stops the steps, so bye is skipped and no answer exists; the driver child
            //   itself still completes and reports; and the launch settles with no timeout, nothing unestablished and
            //   cleanup confirmed. A missing marker takes this same route, since an absent or unreadable marker reads
            //   as "not published yet".
            // [Constraint] Whether the stock runner exits on stdin EOF after a mid-script fault is NOT asserted: one
            //   observed run (runs/cm27q06-marker) left Runner.exe and its conhost alive, so the owned Job's own
            //   kill-on-close retired them with forced cleanup confirmed. One observation is no stock-runner fact, so
            //   the requirement here is only that nothing is left unexplained: either the runner exited 0 itself, or
            //   the owned Job forced and confirmed its retirement.
            Assert.Equal(FixtureEntryChild.Completed, stop.Launch.ExitCode);
            Assert.Equal(NoAnswers, stop.Answers.Length);
            string[] timeout = Reported(stop, "await-marker timeout");
            Assert.True(timeout != null && timeout.Length == 5, stop.Describe());
            Assert.Equal(other, ChildText.Decode(timeout[2]));
            Assert.Equal(MarkerBoundMs, Number(ChildText.Decode(timeout[3])));
            Assert.Equal(published, ChildText.Decode(timeout[4]));
            Assert.True(stop.Transport != null && stop.Transport.Contains("await-marker"), stop.Describe());
            Assert.True(!stop.Launch.TimedOut && stop.Launch.Unestablished == null && stop.Launch.CleanupConfirmed, stop.Describe());
            Assert.True(stop.RunnerExit == "0" || stop.Launch.ForcedCleanup, stop.Describe());
        }

        private static string Bound()
        {
            return MarkerBoundMs.ToString(CultureInfo.InvariantCulture);
        }

        // [Constraint] The driver's own report line with this prefix, split into its space-separated fields, or null
        //   when the driver never reported one.
        private static string[] Reported(SlimRun run, string prefix)
        {
            return run.Report.Where(line => line.StartsWith(prefix + " ", StringComparison.Ordinal))
                .Select(line => line.Split(' ')).FirstOrDefault();
        }

        private static long Number(string field)
        {
            long value;
            return long.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : -1;
        }
    }
}
