// ◆ Start and stop of the steady resource sampling.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public interface ISeriesControl
    {
        void Start(TimeSpan cadence, string storageRoot, OwnedScope scope);
        // [Constraint] Stopped only after the sampling loop is joined and its queued samples were handed to
        //   Submits_CapturedEvidence; otherwise Owed.
        SeriesStopAnswer Stop(MonotonicCut cut, CancellationToken cancellation);
    }

}
