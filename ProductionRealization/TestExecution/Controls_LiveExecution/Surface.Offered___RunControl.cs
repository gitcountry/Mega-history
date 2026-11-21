//◆ Scope: Owns one live execution from original activation through observed foreground release.
using System.Threading;


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IRunControl
    {
        //◆ Precondition: Settle the runner's predecessor before acquiring this execution. An accepted activation cannot
        //◆               restart on another host.
        //◆ BoundInference:
        //◆   From:       PredecessorWriterBusy.
        //◆   Warrants:   A writer holds the exact predecessor origin now.
        //◆   LeavesOpen: Whether that host is gone, and whether a later answer will establish settlement.
        //◆ Duty:
        //◆   When:       The predecessor refusal is PredecessorWriterBusy.
        //◆   Actor:      Activation caller.
        //◆   Do:         Re-ask only within the caller’s existing cut. Admit only an actually settled predecessor.
        //◆ Duty:
        //◆   Actor:      The caller.
        //◆   Do:         Ask again under its own original cut. This owner samples the settlement once per
        //◆               activation, answers before acquiring anything, and waits on nothing.
        //◆ BoundInference:
        //◆   From:       Any answer with no binding other than Failed.
        //◆   Warrants:   This call accepted no activation fact and retained no proposal.
        //◆   LeavesOpen: Whether another call holds one. Earlier Record or native custody may remain and still
        //◆               needs its owner's retirement.
        RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Run control.
        //◆   Do:         Freeze one authored meaning and cut. Retry those exact values and permit a native effect only
        //◆               on fresh issuance.
        LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation);
        ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Run control.
        //◆   Do:         Receive End before other work. Decide normal End or timeout by reading elapsed time against
        //◆               the original execution cut first.
        //◆ BoundInference:
        //◆   From:       End after Released.
        //◆   Warrants:   The accepted terminal and absence of release blockers. The ending pass stays closed.
        //◆ Duty:
        //◆   When:       End leaves release owed and the caller's cut is live.
        //◆   Actor:      The caller.
        //◆   Do:         Observe AwaitRelease under that same cut, naming the returned terminal when one was returned.
        //◆               An owed reply admits no successor, even when it names no blocker.
        EndAnswer End(EndRequest request, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       Released.
        //◆   Warrants:   The handoff is bound, both Record streams closed and foreground handles joined. The scope's
        //◆               owned processes were retired or held only under an accepted stop of its exact Job. A
        //◆               terminal or video standing alone establishes no release. A named terminal matches the one
        //◆               accepted for that execution, and the answer carries that terminal, including when End could
        //◆               not return it earlier.
        //◆   LeavesOpen: Chrome's exit, browser profile disposition and launch retirement. Release does not
        //◆               establish them.
        ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation);
        //◆ BoundInference:
        //◆   From:       Owed.
        //◆   Warrants:   An owner is not joined yet or an attempt still holds the slot. This can follow an observed
        //◆               Released. Retirement ends no execution.
        RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation);
    }
}
