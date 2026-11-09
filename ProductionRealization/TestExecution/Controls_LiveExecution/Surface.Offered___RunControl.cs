//◆ Own one live execution from original activation through actual foreground release.
//◆ Best-known arts: single lifecycle owner; one original deadline; exact-request idempotency.
//◇ Minimal sufficiency: two append courses replace write grants; no next-test wait for background media.
using System.Threading;


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IRunControl
    {
        //◆ Predecessor settlement precedes acquisition; an accepted activation is never restarted on another host.
        //◆ That settlement is sampled ONCE per activation and waits on nothing. PredecessorWriterBusy is the one
        //◆  refusal it names as retryable — the predecessor's exact origin writer is held now, after that host is
        //◆  gone — and it carries no binding, no policy and no refusal payload; a caller that re-asks does so
        //◆  under its OWN original cut, and only an actually settled predecessor is ever admitted.
        RunActivationAnswer Activate(RunActivationRequest request, IScriptStop stop, CancellationToken cancellation);
        //◆ Freeze one authored meaning/cut and retry it exactly; only fresh issuance permits a native effect.
        LineAnswer Execute(ExecuteRequest request, CancellationToken cancellation);
        ObservationAnswer ObserveBoundary(BoundaryObservationRequest request, CancellationToken cancellation);
        //◆ End receipt precedes other work; only the original elapsed-first deadline decides normal End versus timeout.
        EndAnswer End(EndRequest request, CancellationToken cancellation);
        //◆ Released requires handoff plus actual handles/native custody closed; terminal or video status alone is
        //◆ insufficient.
        ReleaseAnswer AwaitRelease(AwaitReleaseRequest request, CancellationToken cancellation);
        RunRetireAnswer Retire(RunRetireRequest request, CancellationToken cancellation);
    }
}
