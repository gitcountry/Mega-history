//◆ Scope:        Wires client, codec and host server over the authenticated native transport.
//◆ Best-known arts: composition root; explicit capability injection.
//◇ Minimal sufficiency: shared framing limits; no parallel transport implementation.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public static class UnitFactory
    {
        public static IChannelClient CreateClient(int maxFrameBytes, TimeProvider time)
        {
            return new RuntimeChannelClient(new NamedPipeTransport(time), maxFrameBytes);
        }

        //◆ Invariant:    The fixture codec uses the same byte ceiling its client uses to read.
        public static IPayloadCodec CreateCodec(int maxFrameBytes)
        {
            return new PayloadCodec(maxFrameBytes);
        }

        public static IScriptServer CreateServer(IRunControl run, IHostObservation observation, string endpoint, int maxFrameBytes, TimeSpan exchangeBudget, TimeProvider time)
        {
            NamedPipeTransport transport = new NamedPipeTransport(time);
            OutstandingRequests requests = new OutstandingRequests();
            return new RuntimeChannelServer(run, observation, transport, requests, new RunnerConnection(transport, requests, maxFrameBytes, time), new PayloadCodec(maxFrameBytes), maxFrameBytes, endpoint, exchangeBudget, time);
        }
    }
}
