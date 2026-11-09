//◆ Scope:        Construct resource sampling independently of optional frame capture.
//◆ Best-known arts: composition root; producer-declared sink; dependency inversion.
//◇ Minimal sufficiency: no Lifecycle or RecordCapture back-reference enters the sampling unit.
using System;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public static class UnitFactory
    {
        //◆ Scope:
        //◆   Owns:       One series activity over the two observations and the clock, with admission supplied at Start.
        //◆   Excludes:   Capture lifecycle, frames and Record are outside this construction.
        public static ISeriesControl Create(IHostObservation observation, IOwnedProcessRead own, TimeProvider time)
        { return new ResourceSampling(observation, own, time); }
    }
}
