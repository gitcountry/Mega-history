// ◆ Construction surface of unit Serves_FitSharpFixture (box Connects_FitSharpToRuntime): inert wiring of its own
//   components and Adapters.
using System;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] used only by Connects_FitSharpToRuntime's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the runner process's one next-test gate, returned as its opaque identity: only this unit can
        //   operate it.
        public static IRunnerGate CreateGate()
        {
            return new NextTestGate();
        }

        // [Constraint] one fixture endpoint per FitSharp fixture object, sharing the runner's gate, with its own channel,
        //   launch and payload codec, and its own retry pause on the same clock.
        public static IScriptExecution CreateFixture(IChannelClient channel, IRuntimeLaunch launch, IPayloadCodec codec, IRunnerGate gate, TimeProvider time)
        {
            return new FixtureEndpoint(channel, launch, codec, gate, new RetryPause(time), time);
        }
    }
}
