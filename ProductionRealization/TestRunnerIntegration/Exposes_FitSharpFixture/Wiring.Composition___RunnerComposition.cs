//◆ Scope: Constructs the stock fixture's runner-scoped dependencies from acquired options.
//◆ Best-known arts: composition root; explicit lifetime scoping.
//◇ Minimal sufficiency: one runner scope behind the pinned fixture; no per-row root rebuild.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

//◇ CiteReliedOnFact:
//◇   Source:     FitNesse pages that load the stock fixture.
//◇   Fact:       They bind the Mega.Automation.RunnerIntegration assembly and Mega.Automation.RunnerIntegration.Mega
//◇               type.
namespace Mega.Automation.RunnerIntegration
{
    public sealed class RunnerOptions
    {
        public RunnerOptions(OwnedProcessesOptions processes, FixtureOptions fixture) { Processes = processes; Fixture = fixture; }
        public OwnedProcessesOptions Processes { get; }
        public FixtureOptions Fixture { get; }
    }

    //◆ Scope:
    //◆   Covers:     The runner scope and next-test gate, plus the owned-process Control and Read capabilities for the
    //◆               runner's lifetime. Each fixture launch uses Read to establish the launching runner's exact Self.
    //◆   Excludes:   Static scope in the box and the owned-process Retirement capability, which could terminate a
    //◆               healthy private host (REQ-034). The launch owner releases its exact host pin after observed exit.
    //◆               The OS closes the runner's handles at process exit.
    internal sealed class RunnerComposition
    {
        private RunnerComposition(FixtureOptions fixture, IOwnedProcessControl processes, IOwnedProcessRead read, RunnerScope runner, IFixtureRandomness randomness) { Fixture = fixture; Processes = processes; Read = read; Runner = runner; Randomness = randomness; }
        private FixtureOptions Fixture { get; }
        private IOwnedProcessControl Processes { get; }
        private IOwnedProcessRead Read { get; }
        private RunnerScope Runner { get; }

        //◆ Invariant:    All fixtures of the runner share the randomness provider, with independent draws for each
        //◆               call.
        internal IFixtureRandomness Randomness { get; }

        //◆ Precondition:
        //◆   Requires:   Every clock in the options is the same non-null TimeProvider instance.
        //◆   By:         RequireOneClock before any participant is constructed. A different or missing reference throws
        //◆               ArgumentException naming the options.
        //◆ Scope:
        //◆   Covers:     Composition only.
        //◆   Excludes:   Environment reads and starting work.
        internal static RunnerComposition Compose(RunnerOptions options)
        {
            RequireOneClock(options.Processes.Time, options.Fixture.Time);
            var owned = OwnedProcessesBox.Create(options.Processes);
            return new RunnerComposition(options.Fixture, owned.Control, owned.Read, FitSharpToRuntimeBox.CreateRunnerScope(), new FixtureRandomness());
        }

        //◆ Scope:
        //◆   Covers:     Supplying Entry's deployment adapter.
        //◆   Excludes:   Reading or retaining a location during composition.
        internal static IFixtureDeployment CreateDeployment()
        {
            return new FixtureDeployment();
        }

        //◆ Invariant:    Each fixture object has its own script execution and shares the supplied runner scope.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Supply the script execution through a static composition factory.
        //◇   Because:    Entry R4 admits the result as an offer from Entry's own composition under CHECKS, Supplied
        //◇               capabilities.
        internal static IScriptExecution CreateFixture(RunnerComposition runner)
        {
            return FitSharpToRuntimeBox.CreateFixture(runner.Fixture, runner.Processes, runner.Read, runner.Runner);
        }

        private static void RequireOneClock(TimeProvider processes, TimeProvider fixture)
        {
            if (processes == null || !ReferenceEquals(processes, fixture)) throw new ArgumentException("RunnerOptions must carry one TimeProvider instance: Processes.Time and Fixture.Time differ or are missing.");
        }
    }
}
