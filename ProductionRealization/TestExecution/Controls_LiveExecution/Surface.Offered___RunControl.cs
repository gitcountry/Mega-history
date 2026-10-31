//◆ Own one live execution from original activation through actual foreground release.
//◆ Best-known arts: single lifecycle owner; one original deadline; exact-request idempotency.
//◇ Minimal sufficiency: two append courses replace write grants; no next-test wait for background media.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IRunControl
    {
        //◆ Predecessor settlement precedes acquisition; an accepted activation is never restarted on another host.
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
