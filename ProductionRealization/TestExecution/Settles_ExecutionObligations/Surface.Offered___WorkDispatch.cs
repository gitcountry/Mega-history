//◆ Launch and drain ordinary durable owed work through bounded observed folder sweeps.
//◆ Best-known arts: bounded streaming discovery; exact resource lifetime; separate control and completion.
//◇ Minimal sufficiency: coalesced Run/Waiter exclusions replace a permanent background service or durable scheduler.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public interface IWorkKick
    {
        //◆ Admitted means one launch attempt only; Busy admits nothing and never claims settlement.
        KickAnswer Kick(KickRequest request);
    }
    public interface IKickRetirement
    {
        KickRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
    public interface IWorkDispatch
    {
        //◆ A retired Pending attempt yields to healthy work before retry; a still-held native call cannot yield
        //◆ exclusion.
        DispatchSummary RunDispatch(RunDispatchRequest request, CancellationToken cancellation);
    }
}
