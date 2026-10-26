// ◆ Host side: authenticates the exact peer, stamps one MonotonicCut per received request from the agreed exchange
//   budget, dispatches to run control, and supplies itself as the stop contract.
using System;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Protocol: StartServing, once: stamp one cut from the exchange budget, then Accept(endpoint, the
    //   request's ExpectedPeer and AuthenticationDigest, that cut, the caller's token). Done:
    //   IRunnerConnection.Start(onRequest, onLoss); Started alone answers Serving. Failed/Stopped answers Unavailable
    //   and closes OutstandingRequests, retaining partial work for retirement. A first Accept Refused answers Refused,
    //   any other Accept failure Unavailable; both close admission and retain any transport cleanup. No request
    //   dispatch occurs before successful connection startup. A second StartServing answers Refused without closing an
    //   already healthy serving connection. Failure is not a fabricated runner-loss/process-death observation.
    // [Constraint] Protocol: onRequest(frame, receiptTimestamp), on the connection's dispatch: stamp this request's one
    //   cut from that receipt timestamp and the exchange budget (never restamped; a request is dispatched once), call
    //   IRunControl for the frame's kind (Activate supplies this server as IScriptStop), then
    //   OutstandingRequests.TryAnswerFirst(id, reply, that cut), and when it answers First,
    //   IRunnerConnection.NotifyReplyQueued() outside the State's gate.
    // [Constraint] Protocol: decoding. An Activate payload decodes into RunActivationRequest with its Predecessor
    //   field for field, ActivationAcknowledged unchanged (true stays true, false stays false). A payload missing a
    //   required field, that one included, or truncated before it is malformed: it is answered
    //   RunActivationStatus.Refused with RefusalExplanation.Invalid, never dispatched to IRunControl and never decoded
    //   with a defaulted false. An Execute payload decodes into ExecuteRequest and its typed AuthoredLine field for
    //   field. A payload missing a required field (Intent, WaitIntent and OperationTimeout, present or null, included)
    //   or truncated before it is malformed: it is answered LineStatus.Refused, never dispatched to IRunControl and
    //   never decoded with a defaulted value.
    // [Constraint] Protocol: AnswerTimeout(request): stamp one cut now from the exchange budget and
    //   TryAnswerFirst(request id, the timeout reply, that cut): First answers Enqueued after
    //   IRunnerConnection.NotifyReplyQueued() (outside the State's gate); AlreadyAnswered or
    //   NoOutstanding answer NoOutstanding; ChannelGone answers ChannelGone. It never waits for the blocked dispatch or
    //   for storage, so a timeout still answers while dispatch is blocked; the first answer wins and a later one is
    //   dropped.
    // [Constraint] Protocol: a Retire frame from the authenticated peer, or a definitive loss of its channel (onLoss:
    //   transport loss, failed write or peer overrun), is reported once to IRunControl.ObserveBoundary(Runner,
    //   Disconnected) with its observation time (IHostObservation.ReadClock), the invocation id of the Activate frame
    //   this server relayed (known before any reply) and the binding a reply named, if any: the channel is known
    //   closed, so terminal delivery becomes Undeliverable. The controller latches it at once without its lifecycle
    //   attempt slot and answers Recorded, so one report suffices; OutstandingRequests is then closed. A request that
    //   merely timed out, or silence, is not reported as a loss and is never Delivered.
    // [Constraint] Protocol: Retire(budget): stamps one cut for this call; while the authenticated peer is still
    //   connected it answers Owed and closes nothing (an established answer may still be served to it, REQ-034). This
    //   healthy-serving rule does not strand failed initial setup: OutstandingRequests.IsClosed establishes either a
    //   reported peer end or failed serving setup, never mere silence. With that actual closure,
    //   IRunControl.Retire(cut) is asked, then IRunnerConnection.Stop(cut): Retired only when the controller answered
    //   Retired and the connection joined, so the entry may let the process exit; otherwise Owed, and the entry asks
    //   again with a new budget (a new operation, never this call's cut extended). The server decides nothing about the
    //   run: quiescence is the controller's answer, process exit the entry's.
    internal sealed class RuntimeChannelServer : IScriptServer, IScriptStop
    {
        internal RuntimeChannelServer(IRunControl run, IHostObservation observation, ITransport transport, OutstandingRequests requests, IRunnerConnection connection, string endpoint, TimeSpan exchangeBudget, TimeProvider time) { throw new NotImplementedException(); }
        public ServeAnswer StartServing(ServeRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ServeRetireAnswer Retire(ServeRetireRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request) { throw new NotImplementedException(); }
    }
}
