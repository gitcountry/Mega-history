// ◆ Product cases for RecoverAcceptedEvidence: the shipping shared-worker start through the EXE; the named-kill case
//   stays owed and fails when selected.
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Mega.Tests.ProductGoals
{
    public sealed class RecoverAcceptedEvidenceProductTest
    {
        private const string WorkerMode = "--mega-shared-worker";
        private const int RefusalBoundMs = 30000;
        // [Constraint] An absent kicked binding selects the 60000-ms operational linger, so a healthy worker runs at
        //   least that long before its final census and exit.
        private const int WorkerBoundMs = 240000;

        [global::Xunit.Fact]
        public void RecoverAcceptedEvidence_CompletesInReplacementRuntime_WhenNamedRuntimeKilledBeforeEncoding()
        {
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateLiveHost);
            throw new global::System.NotImplementedException("owed: C14: source-bound to the B7 named kill at the validated pre-encoding boundary; no-replay of a browser effect is planned, not implemented");
        }

        // [Constraint] shared-worker startup over the actual executable with a literal vector whose root holds a space.
        //   The vector crosses this Setup's standard argument quoting, not the kick's formatter or the process owner's
        //   native quoting (that launch chain is recovery's owed case). The layout and refusal rule are
        //   WorkerLaunchTerms'. RunDispatchRequest.Kicked is observed through its effects: the configured root's
        //   dispatch exclusion child appears and the absent kicked binding selects the disclosed operational linger.
        [Fact]
        public void RecoverAcceptedEvidence_StartsTheSharedWorker_ForTheExactKickedVector()
        {
            using (var command = new ShippingRuntimeCommand("mega data\\root"))
            {
                Assert.Contains(" ", command.DataRoot);
                CommandRun run = command.Run(command.CompleteEnvironment(), WorkerBoundMs, WorkerMode, command.DataRoot, "execution-1", "activation-1");
                AssertIdleWorker(run, command);
            }
        }

        [Fact]
        public void RecoverAcceptedEvidence_RefusesTheSharedWorkerStart_WhenTheVectorIsMalformed()
        {
            using (var command = new ShippingRuntimeCommand("mega data\\root"))
            {
                Dictionary<string, string> environment = command.CompleteEnvironment();
                string root = command.DataRoot;
                AssertRefused(command, environment, "exactly the mode", WorkerMode, root, "execution-1");
                AssertRefused(command, environment, "exactly the mode", WorkerMode, root, "execution-1", "activation-1", "extra");
                AssertRefused(command, environment, "nonempty", WorkerMode, "", "execution-1", "activation-1");
                AssertRefused(command, environment, "nonempty", WorkerMode, root, "", "activation-1");
                AssertRefused(command, environment, "nonempty", WorkerMode, root, "execution-1", "");
                AssertRefused(command, environment, "unknown mode", "--mega-shared-workers", root, "execution-1", "activation-1");
                AssertRefused(command, environment, "root differs", WorkerMode, root.ToUpperInvariant() == root ? root.ToLowerInvariant() : root.ToUpperInvariant(), "execution-1", "activation-1");
                AssertRefused(command, environment, "root differs", WorkerMode, root + "\\", "execution-1", "activation-1");
                AssertRefused(command, environment, "root differs", WorkerMode, Path.Combine(command.Root, "other"), "execution-1", "activation-1");
                // [Constraint] No fallback dispatch ran: the healthy worker's dispatch exclusion child is absent.
                Assert.False(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")));
            }
        }

        // [Constraint] Observable at the shipping boundary: a missing or non-positive-finite budget refuses startup and
        //   a configured one starts the worker. That the configured value reaches each attempt unchanged is a source
        //   fact of SharedWorkerEntry, not observed here.
        [Fact]
        public void RecoverAcceptedEvidence_TakesTheReconciliationBudget_FromTheWorkersTypedConfiguration()
        {
            using (var command = new ShippingRuntimeCommand("data"))
            {
                Dictionary<string, string> absent = command.CompleteEnvironment();
                absent.Remove("MEGA_RECONCILIATION_TIMEOUT_MS");
                AssertRefused(command, absent, "MEGA_RECONCILIATION_TIMEOUT_MS is missing", WorkerMode, command.DataRoot, "execution-1", "activation-1");
                foreach (string budget in new[] { "0", "-1", "infinite", "922337203685478" })
                {
                    Dictionary<string, string> malformed = command.CompleteEnvironment();
                    malformed["MEGA_RECONCILIATION_TIMEOUT_MS"] = budget;
                    AssertRefused(command, malformed, "MEGA_RECONCILIATION_TIMEOUT_MS is not a positive finite", WorkerMode, command.DataRoot, "execution-1", "activation-1");
                }
                Assert.False(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")));
                Dictionary<string, string> configured = command.CompleteEnvironment();
                configured["MEGA_RECONCILIATION_TIMEOUT_MS"] = "7000";
                AssertIdleWorker(command.Run(configured, WorkerBoundMs, WorkerMode, command.DataRoot, "execution-2", "activation-2"), command);
            }
        }

        private static void AssertIdleWorker(CommandRun run, ShippingRuntimeCommand command)
        {
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 0, run.Describe());
            Assert.DoesNotContain("mega: refused:", run.Output);
            Assert.Contains("worker linger 60000 ms, origin OperationalDefault", run.Output);
            Assert.Contains("dispatch ended Idle", run.Output);
            Assert.True(run.Launch.ElapsedMs >= 60000, run.Describe());
            Assert.True(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")), run.Describe());
        }

        private static void AssertRefused(ShippingRuntimeCommand command, IDictionary<string, string> environment, string reason, params string[] arguments)
        {
            CommandRun run = command.Run(environment, RefusalBoundMs, arguments);
            Assert.True(run.Launch.NormalCompletion && run.Launch.SingleProcess && run.Launch.ExitCode == 2, "[" + string.Join("|", arguments) + "] " + run.Describe());
            Assert.True(run.Output.Contains("mega: refused:") && run.Output.Contains(reason), "[" + string.Join("|", arguments) + "] expected " + reason + ": " + run.Describe());
        }
    }
}
