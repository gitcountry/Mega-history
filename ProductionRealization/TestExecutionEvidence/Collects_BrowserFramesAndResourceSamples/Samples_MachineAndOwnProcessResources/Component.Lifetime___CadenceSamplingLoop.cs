// ◆ Samples at the frozen cadence and queues samples for submission; a missed tick is a gap, never a block.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    // [Constraint] Protocol: each tick passes the loop's last successful sample as Previous (a failed tick changes
    //   nothing), so every stored CPU value covers the interval since the loop's previous successful sample (stored or
    //   not; a lost batch is a gap, not a longer interval); only the series' first sample has CPU Unavailable. Each
    //   tick reads IOwnedProcessRead.ReadMembers(the execution's scope) and samples Self plus the current Members (so
    //   the set follows registration and retirement); a member whose reading fails stays in the sample as Unavailable,
    //   never dropped; an absent Self (its identity unreadable at that read) is an explicit gap for this host in that
    //   sample (REQ-016), never a block. Machine processes outside that set are never sampled. The tick then calls
    //   QueueSamples on this thread.
    internal sealed class CadenceSamplingLoop : ISeriesControl, IDisposable
    {
        internal CadenceSamplingLoop(IHostObservation observation, IEvidenceSubmission submission, IOwnedProcessRead owned, TimeProvider time) { throw new NotImplementedException(); }
        public void Start(TimeSpan cadence, string storageRoot, OwnedScope scope) { throw new NotImplementedException(); }
        public SeriesStopAnswer Stop(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Dispose() { throw new NotImplementedException(); }
    }
}
