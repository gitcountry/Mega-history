//◆ Constructs the shared runner gate and each fixture's separate endpoint resources.
//◆ Best-known arts: composition root; explicit lifetime scoping.
//◇ Minimal sufficiency: gate shared by runner, channel owned by fixture; no global connection pool.
using System;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    //◆ used only by Connects_FitSharpToRuntime's box composition or this unit's own unit test
    //◆  (boundary guard MEGA003); each call builds new instances and forwards no operation.
    public static class UnitFactory
    {
        public static IRunnerGate CreateGate()
        {
            return new NextTestGate();
        }

        //◆ one fixture endpoint per FitSharp fixture object, sharing the runner's gate, with its own
        //◆  channel, launch and payload codec, and its own retry pause on the same clock.
        public static IScriptExecution CreateFixture(IChannelClient channel, IRuntimeLaunch launch, IPayloadCodec codec, IRunnerGate gate, TimeProvider time)
        {
            return new FixtureEndpoint(channel, launch, codec, gate, new RetryPause(time), time);
        }
    }
}
