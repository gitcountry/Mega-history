//◆ Scope: Composes fixture translation, authenticated channel, private launch and runner admission.
//◆ Best-known arts: composition root; separation of runtime and compatibility policy.
//◇ Minimal sufficiency: one gate per runner; no second execution controller.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    //◆ Scope:        Fixture-side options. The runner scope is shared while each fixture object receives its own
    //◆               endpoint.
    public sealed class FixtureOptions
    {
        public FixtureOptions(string hostImage, int maxFrameBytes, TimeProvider time) { HostImage = hostImage; MaxFrameBytes = maxFrameBytes; Time = time; }
        public string HostImage { get; }
        public int MaxFrameBytes { get; }
        public TimeProvider Time { get; }
    }

    public sealed class ServerOptions
    {
        //◆ Invariant:    The host stamps the exchange cut from request receipt and the configured exchange duration.
        public ServerOptions(string endpoint, int maxFrameBytes, TimeSpan exchangeBudget, TimeProvider time) { Endpoint = endpoint; MaxFrameBytes = maxFrameBytes; ExchangeBudget = exchangeBudget; Time = time; }
        public string Endpoint { get; }
        public int MaxFrameBytes { get; }
        public TimeSpan ExchangeBudget { get; }
        public TimeProvider Time { get; }
    }

    //◆ Scope:        The originating runner's opaque gate identity carried to every fixture.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Keep the gate in the runner scope.
    //◇   Because:    Stock FitSharp replaces fixture objects between tests.
    public sealed class RunnerScope
    {
        internal RunnerScope(Serves_FitSharpFixture.IRunnerGate gate) { Gate = gate; }
        internal Serves_FitSharpFixture.IRunnerGate Gate { get; }
    }

    public static class FitSharpToRuntimeBox
    {
        public static RunnerScope CreateRunnerScope()
        {
            return new RunnerScope(Serves_FitSharpFixture.UnitFactory.CreateGate());
        }

        public static IScriptExecution CreateFixture(FixtureOptions options, IOwnedProcessControl processes, IOwnedProcessRead read, RunnerScope runner)
        {
            TimeProvider time = options.Time;
            return Serves_FitSharpFixture.UnitFactory.CreateFixture(
                Carries_AuthenticatedRequests.UnitFactory.CreateClient(options.MaxFrameBytes, time),
                Launches_PrivateRuntimeHost.UnitFactory.Create(processes, read, options.HostImage, time),
                Carries_AuthenticatedRequests.UnitFactory.CreateCodec(options.MaxFrameBytes),
                runner.Gate, time);
        }

        public static IScriptServer CreateServer(ServerOptions options, IRunControl run, IHostObservation observation)
        {
            return Carries_AuthenticatedRequests.UnitFactory.CreateServer(run, observation, options.Endpoint, options.MaxFrameBytes, options.ExchangeBudget, options.Time);
        }
    }
}
