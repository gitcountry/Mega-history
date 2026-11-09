//◆ Scope:        Constructs the shared runner gate and each fixture's separate endpoint resources.
//◆ Best-known arts: composition root; explicit lifetime scoping.
//◇ Minimal sufficiency: gate shared by runner, channel owned by fixture; no global connection pool.
using System;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    public static class UnitFactory
    {
        public static IRunnerGate CreateGate()
        {
            return new NextTestGate();
        }

        //◆ Invariant:    Each fixture has its own channel, launch, codec and retry pause on the supplied clock, while
        //◆               sharing the runner gate.
        public static IScriptExecution CreateFixture(IChannelClient channel, IRuntimeLaunch launch, IPayloadCodec codec, IRunnerGate gate, TimeProvider time)
        {
            return new FixtureEndpoint(channel, launch, codec, gate, new RetryPause(time), time);
        }
    }
}
