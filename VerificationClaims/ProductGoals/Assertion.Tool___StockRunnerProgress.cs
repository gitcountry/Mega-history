//◆ Scope: Checks complete stock-runner report records without starting Mega.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using Xunit;
namespace Mega.Tests.ProductGoals
{
    public sealed class StockRunnerProgressToolTest
    {
        [Fact]
        public void StockProgress_RequiresCompleteRecords_AndKeepsExactRunnerAndMemberBirths()
        {
            string root = Path.Combine(Path.GetTempPath(), "jenkins-progress-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root); string report = Path.Combine(root, "report.txt");
            try
            {
                const long birth = 638500000000000007;
                string prefix = "runner 321 " + birth.ToString(CultureInfo.InvariantCulture) + "\nobserve\nmember 456 " + birth.ToString(CultureInfo.InvariantCulture) + " " + ChildText.Encode("C:\\owned\\chrome.exe") + " " + ChildText.Encode("owned command 雪🙂") + "\nobserved";
                File.WriteAllText(report, prefix, new UTF8Encoding(false, true));
                StockRunnerProgress partial = StockRunnerProgress.Read(report);
                Assert.Equal(321, partial.RunnerPid); Assert.Equal(birth, partial.RunnerCreatedTicks); Assert.Empty(partial.Observations);
                File.AppendAllText(report, "\n", new UTF8Encoding(false, true));
                StockRunnerProgress complete = StockRunnerProgress.Read(report);
                SlimMember member = Assert.Single(Assert.Single(complete.Observations).Members);
                Assert.Equal(456, member.Pid); Assert.Equal(birth, member.CreatedTicks); Assert.Equal("owned command 雪🙂", member.CommandLine);
                string clock = "driver-clock " + ChildText.Encode("first-session-ready") + " " + ChildText.Encode("domain") + " " + ChildText.Encode("1") + " " + ChildText.Encode("10000000");
                File.AppendAllText(report, clock, new UTF8Encoding(false, true)); Assert.Empty(StockRunnerProgress.Read(report).ClockLabels);
                File.AppendAllText(report, "\n", new UTF8Encoding(false, true)); Assert.Equal("first-session-ready", Assert.Single(StockRunnerProgress.Read(report).ClockLabels));
            }
            catch (Exception failure) { throw new AggregateException("Stock-runner progress report retained at " + root, failure); }
            Directory.Delete(root, true);
        }
    }
}
