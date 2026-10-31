//◆ Construct live kick or background dispatch without starting either during composition.
//◆ Best-known arts: composition root; explicit independent lifetimes; least authority.
//◇ Minimal sufficiency: foreground callers need only launch retirement, not recovery and encoder owners.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public static class UnitFactory
    {
        public static void CreateKick(IIndependentLaunch launch, TimeSpan launchBudget, TimeProvider time,
            out IWorkKick kick, out IKickRetirement retirement)
        { throw new System.NotImplementedException(); }
        public static IWorkDispatch CreateDispatch(StorageRoot root, IRecovery recovery, IRecordRead record,
            string exclusionDirectory, int pageItems, TimeSpan idleBound, TimeProvider time)
        { throw new System.NotImplementedException(); }
    }
}
