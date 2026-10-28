// ◆ Characterizes one fixed failing execution followed by a healthy successor on the same real runner, with and
//   without required failure video. Every attempted sample is retained; functional qualification is no numeric budget.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class EvidenceCostComparisonProductTest
    {
        [Fact]
        public void RequiredFailureVideo_AndNoVideo_RunTheSameRows_WithPublicResourcesAndNormalOwnedCompletion()
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-cost-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            // [Constraint] One warmup per treatment, then four counterbalanced pairs; preserve noise and failures.
            bool[] treatments = { false, true, false, true, true, false, true, false, false, true };
            var failures = new List<Exception>();
            string pageHash = null;
            for (int i = 0; i < treatments.Length; i++)
            {
                EvidenceCostComparisonCase sample = null;
                try
                {
                    sample = new EvidenceCostComparisonCase(root, i, treatments[i]);
                    SlimRun run = sample.Run();
                    Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == FixtureEntryChild.Completed, run.Describe());
                    Assert.True(run.Transport == null && run.RunnerExit == "0" && run.Drained, run.Describe());
                    Assert.Equal(15, run.Answers.Length);
                    Assert.Equal("OK", run.Answers[0]);
                    Assert.StartsWith("Mega ", run.Answers[1]);
                    foreach (int row in new[] { 2, 3, 9, 10, 11, 12 }) Assert.StartsWith("Passed:", run.Answers[row]);
                    Assert.Contains("FailedContinue:", run.Answers[4]);
                    Assert.StartsWith("__EXCEPTION__:", run.Answers[4]);
                    Assert.Equal("Released: Failed", run.Answers[5]);
                    Assert.Equal("/__VOID__/", run.Answers[6]);
                    Assert.Equal("OK", run.Answers[7]);
                    Assert.StartsWith("Mega ", run.Answers[8]);
                    Assert.Equal("Released: Succeeded", run.Answers[13]);
                    Assert.Equal("/__VOID__/", run.Answers[14]);
                    Assert.NotEqual(run.Answers[1], run.Answers[8]);
                    Assert.Equal(treatments[i], sample.VideoEnabled);
                    if (pageHash == null) pageHash = sample.PageHash;
                    Assert.Equal(pageHash, sample.PageHash);

                    foreach (EvidenceCostExecution execution in sample.Executions)
                    {
                        Assert.True(execution.Rows.Contains("rows: Found\r\n") && execution.Rows.Contains("final: true\r\n"), execution.Rows);
                        Assert.Equal(0, execution.UnknownExcluded);
                        Assert.True(execution.SeriesCount > 0 && execution.SampleRows == execution.SeriesCount, execution.Overview);
                        Assert.Equal(execution.SeriesCount, execution.OwnProjectionRows);
                        Assert.Equal(execution.ExpectedCommands, TimelineText.Commands(execution.Rows).Count);
                        Assert.All(TimelineText.Commands(execution.Rows), row => Assert.Equal("Completed", row.Stage));
                    }
                    Assert.Equal(treatments[i] ? 1 : 0, sample.Executions[0].Jobs.Length);
                    Assert.Empty(sample.Executions[1].Jobs);
                    if (treatments[i])
                    {
                        Assert.Contains(" ContinuedFailure Completed output --item-id ", sample.Executions[0].Jobs[0]);
                        Assert.True(sample.ExportedLength > 0);
                        Assert.Equal(sample.ExpectedVideoLength, sample.ExportedLength);
                        Assert.Equal(sample.ExpectedVideoHash, sample.ExportedHash, StringComparer.OrdinalIgnoreCase);
                    }
                    Assert.True(sample.EndToBeginMilliseconds >= 0 && sample.DriverWorkMilliseconds >= sample.EndToBeginMilliseconds);
                    sample.RecordQualified();
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(root, "failed-sample-" + i + ".txt"), error.ToString());
                    failures.Add(error);
                    // [Constraint] A functional red may continue only after actual owned cleanup; never overlap an
                    //   unjoined sample with the next treatment and call that a comparable measurement.
                    if (sample != null && !sample.OwnedCleanupEstablished) break;
                }
            }
            if (failures.Count != 0) throw new AggregateException("unqualified evidence-cost samples; every attempted sample retained at " + root, failures);
            File.WriteAllText(Path.Combine(root, "course-qualified.txt"),
                "10 functional samples qualified; two warmups and four measured pairs. Numeric acceptance remains separate.\n");
        }
    }
}
