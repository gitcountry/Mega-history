//◆ Construct the read-only original-host release observer.
//◆ Best-known arts: composition root; least authority.
//◇ Minimal sufficiency: no general writer or Evidence capability reaches settlement.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Observes_HostMachine;
namespace Mega.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease
{
    public static class UnitFactory
    {
        public static ILiveHandoff Create(IRecordRead record, IHostObservation observation)
        {
            return new LiveReleaseObservation(record, observation);
        }
    }
}
