//◆ Scope: Constructs the shared runner gate and each fixture's separate endpoint resources.
using System;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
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
