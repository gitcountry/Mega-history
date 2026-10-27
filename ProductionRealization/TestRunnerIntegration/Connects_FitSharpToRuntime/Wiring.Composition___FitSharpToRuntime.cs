// ◆ Box Connects_FitSharpToRuntime. Owns the FitSharp boundary: vocabulary translation, the authenticated channel, the
//   private host launch and the runner's next-test gate. Hides named pipes, FitSharp vocabulary and launch. Changes for
//   the FitSharp surface or the transport. Does not own run semantics.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    // [Constraint] Two compositions: the fixture side in FitSharp (one runner scope, one fixture per fixture object)
    //   and the server side in the host.
    public sealed class FixtureOptions
    {
        public FixtureOptions(string hostImage, int maxFrameBytes, TimeProvider time) { HostImage = hostImage; MaxFrameBytes = maxFrameBytes; Time = time; }
        public string HostImage { get; }
        public int MaxFrameBytes { get; }
        public TimeProvider Time { get; }
    }

    public sealed class ServerOptions
    {
        // [Constraint] ExchangeBudget: the agreed exchange duration; the host stamps one MonotonicCut from it when a
        //   request frame arrives.
        public ServerOptions(string endpoint, int maxFrameBytes, TimeSpan exchangeBudget, TimeProvider time) { Endpoint = endpoint; MaxFrameBytes = maxFrameBytes; ExchangeBudget = exchangeBudget; Time = time; }
        public string Endpoint { get; }
        public int MaxFrameBytes { get; }
        public TimeSpan ExchangeBudget { get; }
        public TimeProvider Time { get; }
    }

    // [Constraint] One originating runner process's fixture-side scope. Stock FitSharp creates a new fixture object per
    //   test, so the next-test gate cannot live in a fixture object: the fixture entry creates one scope per runner
    //   process and passes it to every CreateFixture. Opaque outside this box, and opaque to this composition too: it
    //   carries the fixture unit's memberless IRunnerGate; the gate behind it (NextTestGate) is internal to that unit,
    //   which alone creates and operates it.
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
