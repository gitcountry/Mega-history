//◆ Checks the real driver nonce barrier and independently confirmed owned cleanup.
//◆ Best-known arts: positive rendezvous; adversarial control.
//◇ Minimal sufficiency: One marker barrier avoids guessed scheduling pauses.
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
        //◇ The marker wait this control gives the barrier, short on purpose: the permitted run's own
        //◇  reported span must fit inside it and stay below the whole launch, and the refused run must report this
        //◇  exact clamped bound, so the barrier's wait is read apart from the driver's start, handshake and cleanup.
        private const int MarkerBoundMs = 1500;

        //◇ Scripts hold only the barrier step, so the driver makes no Slim instance and answers nothing;
        //◇  a reported answer here would mean the control had reached product behavior it must not touch.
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

            //◆ The barrier's own waited span, from its own report line: at most the bound it was given,
            //◆  and strictly less than the whole launch, so the pass is the marker's and not the process's elapsed.
            long waited = Number(ChildText.Decode(matched[3]));
            Assert.True(waited >= 0 && waited <= MarkerBoundMs, "marker wait " + matched[3] + " " + pass.Describe());
            Assert.True(waited < pass.Launch.ElapsedMs, "marker wait " + waited + " vs launch " + pass.Launch.ElapsedMs);

            var refused = new StockRunnerCase();
            string expected = Guid.NewGuid().ToString("N"), published = Guid.NewGuid().ToString("N");
            string other = refused.NewFile("barrier-marker.txt");
            File.WriteAllText(other, published, new UTF8Encoding(false));
            SlimRun stop = refused.Run(StockRunnerCase.Step("await-marker", other, expected, Bound()));

            //◆ Wrong/missing nonce times out with exact path/bound/read text and stops further steps, never
            //◆ certifies healthy progress.
            //◆ The neutral child still reports; independently require normal driver completion and whole owned cleanup.
            //◆ Either actual runner exit or confirmed Job-forced retirement is acceptable; no historical run becomes
            //◆ a platform promise.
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

        //◆ The driver's own report line with this prefix, split into its space-separated fields, or null
        //◆  when the driver never reported one.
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
