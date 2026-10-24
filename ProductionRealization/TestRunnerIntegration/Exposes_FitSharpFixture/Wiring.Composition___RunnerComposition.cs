// ◆ The stock FitSharp entry's runner-process composition, behind the pinned public fixture
//   (Component.Entry___FitSharpFixture). Inert: it builds from options the entry already acquired.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

// [Constraint] Namespace and assembly stay Mega.Automation.RunnerIntegration although the folder is
//   TestRunnerIntegration/Exposes_FitSharpFixture: FitNesse pages load this assembly and name the type
//   Mega.Automation.RunnerIntegration.Mega.
namespace Mega.Automation.RunnerIntegration
{
    public sealed class RunnerOptions
    {
        public RunnerOptions(OwnedProcessesOptions processes, FixtureOptions fixture) { Processes = processes; Fixture = fixture; }
        public OwnedProcessesOptions Processes { get; }
        public FixtureOptions Fixture { get; }
    }

    // [Constraint] the runner scope, and the next-test gate inside it, composed once from ready RunnerOptions. The
    //   single per-runner root is held privately by the entry (Mega.Root), not by a static initializer here; no product
    //   box holds static state.
    internal sealed class RunnerComposition
    {
        private RunnerComposition(FixtureOptions fixture, IOwnedProcessControl processes, IOwnedProcessRead read, RunnerScope runner) { Fixture = fixture; Processes = processes; Read = read; Runner = runner; }
        private FixtureOptions Fixture { get; }
        private IOwnedProcessControl Processes { get; }
        private IOwnedProcessRead Read { get; }
        private RunnerScope Runner { get; }

        // [Constraint] Precondition: every TimeProvider the options carry is one instance (RequireOneClock), checked
        //   before any participant is constructed; a differing reference throws ArgumentException naming the options.
        //   Construction only: no environment read, no started work.
        internal static RunnerComposition Compose(RunnerOptions options)
        {
            RequireOneClock(options.Processes.Time, options.Fixture.Time);
            var owned = OwnedProcessesBox.Create(options.Processes);
            return new RunnerComposition(options.Fixture, owned.Control, owned.Read, FitSharpToRuntimeBox.CreateRunnerScope());
        }

        // [Constraint] One fixture execution per FitSharp fixture object, all sharing this runner's scope.
        internal IScriptExecution CreateFixture()
        {
            return FitSharpToRuntimeBox.CreateFixture(Fixture, Processes, Read, Runner);
        }

        private static void RequireOneClock(TimeProvider processes, TimeProvider fixture)
        {
            if (processes == null || !ReferenceEquals(processes, fixture)) throw new ArgumentException("RunnerOptions must carry one TimeProvider instance: Processes.Time and Fixture.Time differ or are missing.");
        }
    }
}
