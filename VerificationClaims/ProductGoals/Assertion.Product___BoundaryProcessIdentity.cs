// ◆ The shipping rows command retains a known process association from real seeded durable records.
//   Browser exit production, sealed publication and native loss are separate claims.
using System;
using System.Globalization;
using System.Linq;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class BoundaryProcessIdentityProductTest
    {
        [Fact]
        public void RuntimeCommand_RowsKeepAKnownBoundaryProcess_AndAnUnknownOneStaysUnknown()
        {
            ShippingRuntimeCommand.WithRoots("data", command =>
            {
                var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(17);
                ExecutionBinding binding = BoundaryProcessRecord.Seed(command, birth);

                CommandRun rows = command.Run(command.CompleteEnvironment(), 30000, "--mega-review", "rows",
                    "--execution", binding.ExecutionId, binding.ActivationId, "--max-items", "20");

                Assert.True(rows.Launch.NormalCompletion && rows.Launch.SingleProcess && rows.Launch.ExitCode == 0, rows.Describe());
                var lifecycle = TimelineText.Lifecycles(rows.Output);
                Assert.Equal(4, lifecycle.Count);
                TimelineLifecycle known = lifecycle.Single(entry => entry.Identity == "loss:known");
                Assert.Equal("BoundaryObservation", known.Kind);
                Assert.Equal("7001", known.Fact["participant"]["pid"].Value);
                Assert.Equal(birth.AddTicks(1).Ticks.ToString(CultureInfo.InvariantCulture), known.Fact["participant"]["start-ticks"].Value);
                Assert.Equal(birth.Offset.Ticks.ToString(CultureInfo.InvariantCulture), known.Fact["participant"]["start-offset-ticks"].Value);
                Assert.Equal("BrowserMember", known.Fact["participant"]["role"].Value);
                Assert.True(known.Fact["participant-id"].IsNone);
                Assert.True(lifecycle.Single(entry => entry.Identity == "loss:unknown").Fact["participant"].IsNone);
            });
        }
    }
}
