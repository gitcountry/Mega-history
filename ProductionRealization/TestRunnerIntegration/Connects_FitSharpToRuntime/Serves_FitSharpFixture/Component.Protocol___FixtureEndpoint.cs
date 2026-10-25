// ◆ FitSharp-side translation and the end protocol: terminal report, then release confirmation; the runner gate decides
//   what a later fixture may ask.
using System;
using System.Threading;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] Protocol: StartOwnedRuntime stamps one cut from its budget, calls launch.Start(script,
    //   request.Bootstrap, cut), then channel.Connect(the actual returned Binding, same cut). Only Connected answers
    //   Started; otherwise Close under that cut, preserve the known Host and primary failed/expired answer, and observe
    //   launch.Retire without killing a published host. Partial connection stays the transport's owned work. No binding
    //   is guessed from script identity.
    // [Constraint] Protocol: Activate: NextTestGate.TryCloseForInvocation(invocation id, the host StartOwnedRuntime
    //   launched) before the first Activate frame (a gate already closed for an earlier execution stays as it is and is
    //   named in this request). A runtime answer of Uncertain, Unavailable or Expired, or a reply lost on a live
    //   channel, is retried with the same invocation id and request within this activation's budget; the runtime
    //   resumes its held startup. An answer that names a binding refines the gate (CloseFor). Only Activated or
    //   Existing lets setup or test activity begin; every other outcome fails the test visibly, and cleanup never turns
    //   it into a successful activation.
    // [Constraint] Protocol: Activation acknowledgement, the producer rule. Each Activate frame names the predecessor
    //   as the gate held it before this fixture's TryCloseForInvocation: Standing None with ActivationAcknowledged
    //   false when the gate was open (never this fixture's own invocation), otherwise the earlier predecessor it held,
    //   with its latch unchanged, true or false. When this fixture answers
    //   ScriptActivateStatus.Activated for its exact invocation (the runtime answered Activated or Existing naming the
    //   binding, including a successful retry after Uncertain, Unavailable, Expired or a lost reply), it calls
    //   NextTestGate.RecordActivationAcknowledged(that binding) before answering. A binding learned from Failed,
    //   Refused, Uncertain, Expired or the startup-failure delivery exit is never acknowledgement, and no other path
    //   sets it.
    // [Constraint] Protocol: Startup-failure delivery exit: after Failed, after Refused, or at the activation budget's
    //   end (Expired), when an answer named a binding, one bounded exit runs within ReleaseBudget over this fixture's
    //   own channel (IChannelClient.Send): an End frame, repeated while it answers Owed, then, when End reported a
    //   terminal or an abandonment (Refused), an AwaitRelease frame naming it. Released opens the gate for that exact
    //   binding (OpenAfterRelease); the test still fails. Owed, Refused or the budget's end: a Retire frame
    //   (ChannelFrameKind.Retire) tells the runtime the runner will not ask for release (the runtime records the
    //   channel loss, so delivery becomes Undeliverable and its own ending proceeds), and the gate stays closed. With
    //   no answer that named a binding (the channel failed first), only the Retire frame is attempted and the gate
    //   stays closed by invocation id. This fixture never kills, stops or relaunches the host; it holds only Start
    //   (IRuntimeLaunch) and Send (IChannelClient), and the host settles and exits through its own lifecycle. A
    //   predecessor the runtime can never settle remains the operator's exact recovery (design 6.8, section 14).
    // [Constraint] Protocol: EndExecution: End, repeated while Owed, then AwaitRelease, within ReleaseBudget. Released
    //   opens the gate. Every other exit (ReleaseOwed, Expired, Cancelled, a refusal, the budget's end) first sends one
    //   Retire frame, so a runner that lives on never leaves the host owing delivery: the runtime records the channel
    //   loss and Undeliverable; the gate stays closed until ReadSettlement reads Settled. On such an exit the answer's
    //   Message names the last End or AwaitRelease blockers (for example TerminalOwed or LineFactRefused), so a held
    //   defect is visible to the runner; the blockers never change the exit.
    // [Constraint] Protocol: Connection exit, owned here on every completed end path. EndExecution: after Released (the
    //   gate already opened by OpenAfterRelease) or after its one Retire frame, IChannelClient.Close within the same
    //   budget. The startup-failure delivery exit: after its End, AwaitRelease or Retire-frame course, Close. Close
    //   always follows AwaitRelease or the Retire frame, never precedes them, and a channel close never opens the gate
    //   or stands for a durable release. A Close answering Owed or failing never replaces the exit's primary answer or
    //   failure; the owed close stays observable by Retire. Ask the launch owner's Retire within that same exit cut as
    //   a bounded observation of its autonomous pin cleanup, not a host-exit wait. A launch Owed never replaces the
    //   primary answer or delays OpenAfterRelease; its real owner keeps progressing it.
    // [Constraint] Protocol: Retire(budget), the idempotent abandonment exit (the Entry's Dispose; not a required
    //   runner hook): stamp one cut; when neither Released nor a Retire frame was reached, send one Retire frame first;
    //   then Close and launch.Retire: Retired only when both joined; otherwise Owed, and a later Retire is a new
    //   operation with its own budget. It never opens the gate, never kills or relaunches the runtime, and is never
    //   called concurrently with another member of the same fixture (a serial owner).
    internal sealed class FixtureEndpoint : IScriptExecution
    {
        // [Constraint] The gate is the runner scope's, shared by every fixture object of this runner process; the
        //   channel and launch are this fixture's own. It arrives as this unit's opaque IRunnerGate and is recovered
        //   here as the NextTestGate UnitFactory.CreateGate made; any other IRunnerGate is refused at construction.
        internal FixtureEndpoint(IChannelClient channel, IRuntimeLaunch launch, IRunnerGate gate, TimeProvider time) { throw new NotImplementedException(); }
        public StartRuntimeAnswer StartOwnedRuntime(StartRuntimeRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ScriptActivateAnswer Activate(ScriptActivateRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ScriptRowAnswer Execute(ScriptRowRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ScriptEndAnswer EndExecution(ScriptEndRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ScriptRetireAnswer Retire(ScriptRetireRequest request, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
