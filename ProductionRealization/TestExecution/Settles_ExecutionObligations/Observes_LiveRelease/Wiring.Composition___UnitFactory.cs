//◆ Scope: Construct the read-only original-host release observer.
using Mega.TestExecution.Keeps_ExecutionFacts;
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
