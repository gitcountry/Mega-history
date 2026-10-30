// ◆ Inert construction of the authenticated channel: the fixture-side client and payload codec, and the host-side
//   script server.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] used only by Connects_FitSharpToRuntime's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the fixture side of the channel with its named-pipe transport Mechanism.
        public static IChannelClient CreateClient(int maxFrameBytes, TimeProvider time)
        {
            return new RuntimeChannelClient(new NamedPipeTransport(time), maxFrameBytes);
        }

        // [Constraint] the fixture side's typed payload codec, bounded by the same maxFrameBytes its client reads with.
        public static IPayloadCodec CreateCodec(int maxFrameBytes)
        {
            return new PayloadCodec(maxFrameBytes);
        }

        // [Constraint] the host side of the channel with its own named-pipe transport Mechanism, one
        //   OutstandingRequests State and the runner connection Lifetime over both, offered as the box's script server.
        public static IScriptServer CreateServer(IRunControl run, IHostObservation observation, string endpoint, int maxFrameBytes, TimeSpan exchangeBudget, TimeProvider time)
        {
            NamedPipeTransport transport = new NamedPipeTransport(time);
            OutstandingRequests requests = new OutstandingRequests();
            return new RuntimeChannelServer(run, observation, transport, requests, new RunnerConnection(transport, requests, maxFrameBytes, time), new PayloadCodec(maxFrameBytes), maxFrameBytes, endpoint, exchangeBudget, time);
        }
    }
}
