//◆ Scope: Checks the real driver nonce barrier and independently confirmed owned cleanup.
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
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a short explicit marker bound and compare the reported wait to total launch elapsed.
        //◇   Because:    The barrier wait must be independently observable on both permission and timeout.
        private const int MarkerBoundMs = 1500;

        //◆ Scope:
        //◆   Covers:     A barrier-only driver script.
        //◆   Excludes:   Slim instances or product answers.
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

            long waited = Number(ChildText.Decode(matched[3]));
            Assert.True(waited >= 0 && waited <= MarkerBoundMs, "marker wait " + matched[3] + " " + pass.Describe());
            Assert.True(waited < pass.Launch.ElapsedMs, "marker wait " + waited + " vs launch " + pass.Launch.ElapsedMs);

            var refused = new StockRunnerCase();
            string expected = Guid.NewGuid().ToString("N"), published = Guid.NewGuid().ToString("N");
            string other = refused.NewFile("barrier-marker.txt");
            File.WriteAllText(other, published, new UTF8Encoding(false));
            SlimRun stop = refused.Run(StockRunnerCase.Step("await-marker", other, expected, Bound()));

            //◆ Scope:
            //◆   Covers:     Wrong or missing nonce times out with its exact path, bound and read text, while the
            //◆               driver itself completes and cleanup is independently confirmed.
            //◆   Excludes:   Healthy product progress or a platform guarantee about whether the runner exits normally
            //◆               or needs confirmed Job retirement.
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
