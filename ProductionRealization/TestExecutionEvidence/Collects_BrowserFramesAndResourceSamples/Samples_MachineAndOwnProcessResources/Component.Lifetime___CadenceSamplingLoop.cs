// ◆ Samples at the frozen cadence and queues samples for submission; a missed tick is a gap, never a block.
using System;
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
    // [Constraint] Protocol: schedule and bound. The first tick runs when Start admits it, at timestamp t0 of the
    //   process TimeProvider (after executionCut's entry); tick k is due at t0 + k x cadence, never relative to an
    //   earlier tick's completion. A tick is admitted only while Stop has not been requested and executionCut has not
    //   lapsed (elapsed read first), so at most 1 + floor((executionCut end - t0) / cadence) ticks are admitted, never
    //   more than 1 + floor(executionCut.Bound / cadence); "at most" is the claim, the exact count follows from the
    //   first tick's actual time and this schedule, and no tail count or persistence cap is added. At most one tick
    //   acts at a time. The gap rule: due time k runs once, only if no tick still acts when it arrives and due time
    //   k + 1 has not been reached; a tick due while the previous one is still held, or a due time a late timer
    //   reaches after k + 1, is a gap, never a late sample and never part of a burst. Once admission has closed, due
    //   times that will not come are no gap (an intentionally closed future window is not missing evidence).
    // [Constraint] Protocol: closing tick admission (Stop or executionCut's lapse) is not retirement. A tick, a held
    //   IHostObservation or IOwnedProcessRead call or a QueueSamples hand-off still acting stays owed until it actually
    //   returns, its late result kept, and is never reported joined. Stop only closes admission and reports: the
    //   loop's own lifetime joins the acting tick and makes the final hand-off to Submits_CapturedEvidence by itself;
    //   its flush, final gaps and producer retirement stay with the capture lifecycle. The loop enforces executionCut
    //   itself, independently of storage or ending progress.
    internal sealed class CadenceSamplingLoop : ISeriesControl, IDisposable
    {
        internal CadenceSamplingLoop(IHostObservation observation, IEvidenceSubmission submission, IOwnedProcessRead owned, TimeProvider time) { throw new NotImplementedException(); }
        public void Start(TimeSpan cadence, string storageRoot, OwnedScope scope, MonotonicCut executionCut) { throw new NotImplementedException(); }
        public SeriesStopAnswer Stop() { throw new NotImplementedException(); }
        public void Dispose() { throw new NotImplementedException(); }
    }
}
