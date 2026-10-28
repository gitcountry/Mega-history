// ◆ Bounded diagnostic characterization of this owner's real history paths; no performance acceptance threshold.
using System;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class HistoryScaleCharacterizationUnitTest
    {
        // [Constraint] Characterization only, not a regression or shipping memory guarantee. The four modest
        //   matrices stay below the assignment's aggregate32MiB encoded-input budget. The existing owned runner's
        //   120-second outer bound covers this whole synchronous Fact and therefore each step. No forced-GC timing,
        //   quiet-machine premise, product clock, profiler or new dependency is introduced.
        [Fact]
        public void Characterization_HistoryPaths_ReportBoundedScaleWithoutAPerformanceThreshold()
        {
            long encoded = 0;
            foreach (int commands in new[] { 64, 256, 1024, 64 })
            {
                bool larger = encoded > 0 && commands == 64;
                HistoryScaleResult result = HistoryScaleSetup.Run(commands, commands * 2, larger);
                encoded += result.EncodedBytes;
                Assert.Equal(commands, result.Commands);
                Assert.Equal(commands * 2, result.Events);
                Assert.Equal(larger ? 32768 : 2048, result.LastPayloadCodeUnits);
                Assert.InRange(encoded, 1, 32L * 1024 * 1024);
            }
            Console.WriteLine("history-scale-total|encodedInputBytes=" + encoded);
        }
    }
}
