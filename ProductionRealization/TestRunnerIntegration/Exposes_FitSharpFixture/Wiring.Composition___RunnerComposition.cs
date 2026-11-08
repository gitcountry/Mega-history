//◆ Constructs the stock fixture's runner-scoped dependencies from acquired options.
//◆ Best-known arts: composition root; explicit lifetime scoping.
//◇ Minimal sufficiency: one runner scope behind the pinned fixture; no per-row root rebuild.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

//◆ Namespace and assembly stay Mega.Automation.RunnerIntegration although the folder is
//◆  TestRunnerIntegration/Exposes_FitSharpFixture: FitNesse pages load this assembly and name the type
//◆  Mega.Automation.RunnerIntegration.Mega.
namespace Mega.Automation.RunnerIntegration
{
    public sealed class RunnerOptions
    {
        public RunnerOptions(OwnedProcessesOptions processes, FixtureOptions fixture) { Processes = processes; Fixture = fixture; }
        public OwnedProcessesOptions Processes { get; }
        public FixtureOptions Fixture { get; }
    }

    //◆ the runner scope, and the next-test gate inside it, composed once from ready RunnerOptions. The
    //◆  single per-runner root is held privately by the entry (Mega.Root), not by a static initializer here; no product
    //◆  box holds static state.
    //◆ Owns: OwnedProcessesBox's Control and Read for the runner's life; Read reaches the launch seam
    //◆  through every CreateFixture, where its ReadMembers gives the launching runner's exact Self. Excludes: the
    //◆  box's Retirement, which is never held: retiring it terminates owned processes, and a healthy private host is
    //◆  never killed (REQ-034). Each host's pin is released by its launch owner after the host's observed exit
    //◆  (IRuntimeLaunch); at runner exit the OS closes the handles.
    internal sealed class RunnerComposition
    {
        private RunnerComposition(FixtureOptions fixture, IOwnedProcessControl processes, IOwnedProcessRead read, RunnerScope runner, IFixtureRandomness randomness) { Fixture = fixture; Processes = processes; Read = read; Runner = runner; Randomness = randomness; }
        private FixtureOptions Fixture { get; }
        private IOwnedProcessControl Processes { get; }
        private IOwnedProcessRead Read { get; }
        private RunnerScope Runner { get; }

        //◆ the entry's one platform-randomness source, shared by every fixture of this runner; each
        //◆  NewInvocationId/DrawLaunchSecret call is independent.
        internal IFixtureRandomness Randomness { get; }

        //◆ Precondition: every TimeProvider the options carry is one instance (RequireOneClock), checked
        //◆  before any participant is constructed; a differing reference throws ArgumentException naming the options.
        //◆  Construction only: no environment read, no started work.
        internal static RunnerComposition Compose(RunnerOptions options)
        {
            RequireOneClock(options.Processes.Time, options.Fixture.Time);
            var owned = OwnedProcessesBox.Create(options.Processes);
            return new RunnerComposition(options.Fixture, owned.Control, owned.Read, FitSharpToRuntimeBox.CreateRunnerScope(), new FixtureRandomness());
        }

        //◆ The entry's one deployment adapter, returned as an offer this composition's factory supplies, so
        //◆  Entry startup asks where its own package is without naming the platform itself. Construction only: it
        //◆  reads nothing until asked, holds nothing and keeps no resolved location.
        internal static IFixtureDeployment CreateDeployment()
        {
            return new FixtureDeployment();
        }

        //◆ One fixture execution per FitSharp fixture object, all sharing the given runner's scope. Static,
        //◆  so the entry holds the returned IScriptExecution as an offer its own composition's factory returns
        //◆  (Guide.Rules___SourceAndTests.md, Supplied capabilities, Entry R4); an instance method's result is not such
        //◆  an offer.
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
