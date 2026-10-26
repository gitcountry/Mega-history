// ◆ Product cases for RecoverAcceptedEvidence: the shipping shared-worker start and the recovery kick's native worker
//   launch through the EXE; the named-kill case and the budget pass-through case stay owed and fail when selected.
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
        //   native quoting (carried by RecoverAcceptedEvidenceLaunchObligationsProductTest). The layout/refusal rule is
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
        //   a configured one starts the worker. The distinct configured-values pass-through is carried by the owed
        //   RecoverAcceptedEvidenceLaunchObligationsProductTest, not observed here.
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
                configured.Remove("MEGA_RUNTIME_EXECUTABLE");
                configured["MEGA_WORKER_LAUNCH_TIMEOUT_MS"] = "ignored malformed setting";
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

    // [Constraint] Shipping obligations of the kick's worker launch, over the actual executable in recovery mode; a
    //   direct Setup-launched worker proves neither. The budget pass-through stays owed.
    public sealed class RecoverAcceptedEvidenceLaunchObligationsProductTest
    {
        private const string RecoverMode = "--mega-recover";
        private const string WorkerMode = "--mega-shared-worker";
        // [Constraint] An absent kicked record selects the 60000-ms operational linger, so the kicked worker runs at
        //   least that long before its final census and exit.
        private const int WatchBoundMs = 200000;

        // [Constraint] Shipping and I1 intent over the actual executable and the process owner's native quoting,
        //   with literal expected vectors, never ones generated by the kick's formatter; the SO kick's substitute Fact
        //   is not this proof. The layout and refusal rule are WorkerLaunchTerms'.
        // [Constraint] The literal vector [--mega-shared-worker, <case root>\mega data\root, execution-1,
        //   activation-1] (a root with a space) is the expectation. Recovery runs as a child of the recovery-watch Job
        //   root, so the worker its kick launches is a member of the same owned Job and is observed to its end, never
        //   ended by the case. Observed: recovery's admitted kick and its launched, created attempt; exactly one worker
        //   started by recovery from the configured image, whose raw command line splits to exactly that vector; its
        //   exit 0 (a refused vector exits 2) after the absent binding's operational linger; the dispatch exclusion
        //   child; and the kicked-first reconciliation's acquisition of execution-1, whose directory segment under the
        //   data root (ExecutionBinding's rule) is the only execution folder there: an absent record is never
        //   census-selected, so only the kicked binding reaches the authority.
        //   The activation id has no durable effect for an absent record; its arrival is observed in the vector only.
        [Fact]
        public void RecoverAcceptedEvidence_RoundTripsTheLiteralKickedVector_ThroughTheNativeKickWorkerLaunch()
        {
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateRecovery);
            using (var command = new ShippingRuntimeCommand("mega data\\root"))
            {
                string[] expected = { WorkerMode, Path.Combine(command.Root, "mega data", "root"), "execution-1", "activation-1" };
                Assert.Contains(" ", expected[1]);
                WatchedRecovery run = RecoveryWatchLaunch.Run(command, command.CompleteEnvironment(), WatchBoundMs, RecoverMode, "execution-1", "activation-1");

                Assert.True(run.Launch.NormalCompletion && run.Launch.ExitCode == RecoveryWatch.Settled, run.Describe());
                Assert.True(run.RecoveryExitCode == 0, run.Describe());
                Assert.Contains("mega: recovery kick admission Enqueued", run.Output);
                Assert.Contains("mega: kick retired: finished attempts 1; last attempt disposition Launched, creation Created", run.Output);
                Assert.DoesNotContain("mega: refused:", run.Output);
                Assert.All(run.Members, member => Assert.True(member.State == "exited" || member.State == "gone", run.Describe()));
                WatchedMember[] workers = Array.FindAll(run.Members, member => member.StartedImage);
                Assert.True(workers.Length == 1 && workers[0].Parent == run.RecoveryPid, run.Describe());
                WatchedMember worker = workers[0];
                string[] vector = worker.Arguments();
                Assert.True(vector != null && vector.Length == 5, run.Describe());
                Assert.Equal(ShippingRuntimeCommand.ExecutablePath, vector[0], StringComparer.OrdinalIgnoreCase);
                Assert.Equal(expected, new ArraySegment<string>(vector, 1, 4));
                Assert.True(worker.ExitCode == 0, run.Describe());
                Assert.True(worker.Created.HasValue && worker.Exited.HasValue && (worker.Exited.Value - worker.Created.Value).TotalMilliseconds >= 60000, run.Describe());

                Assert.True(Directory.Exists(Path.Combine(command.DataRoot, ".dispatch-exclusion")), run.Describe());
                Assert.Equal(new[] { "execution-1" }, Array.FindAll(Array.ConvertAll(Directory.GetDirectories(command.DataRoot), Path.GetFileName), leaf => leaf[0] != '.'));
            }
        }

        // [Constraint] Not observable at this boundary: no reconciliation step waits until its attempt's cut, and nothing
        //   durable or reported carries that bound. DispatchLoop's unit case pins the per-attempt cut from the supplied
        //   budget; the Entry-to-RunDispatchRequest pass-through stays owed here.
        [Fact]
        public void RecoverAcceptedEvidence_PassesTwoDistinctConfiguredReconciliationBudgets_ToTheAttemptsUnchanged()
        {
            _ = nameof(global::Mega.TestExecution.Runs_RuntimeCommands.RuntimeHostComposition.CreateSharedWorker);
            throw new NotImplementedException("owed: I1/M5: the shared worker's typed deployment configuration supplies RunDispatchRequest.ReconciliationBudget (two distinct configured values reach the attempts unchanged); a missing, zero, negative or infinite budget refuses startup visibly with no default");
        }
    }
}
