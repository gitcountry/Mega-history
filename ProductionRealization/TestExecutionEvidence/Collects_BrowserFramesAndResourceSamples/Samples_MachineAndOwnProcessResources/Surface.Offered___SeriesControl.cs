//◆ Own resource-only cadence, one frozen uncertain sample and its disclosed gap through actual join.
//◆ Best-known arts: explicit activity lifetime; immutable retry values; bounded backpressure.
//◇ Minimal sufficiency: one sample and one merged gap replace batches, another queue and a probe/retry engine.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    public interface ISampleAdmission
    {
        //◆ Implemented by Conducts Protocol: short priority decision, release its State lock, then Record append here.
        //◆ Admit [REQ-016]: answer Written only for an established append of this sample, and Refused only when it
        //◆  will never be taken. An answer whose write is Uncertain, a thrown call and no answer at all each leave
        //◆  custody unknown rather than establishing a loss; the series then offers that same frozen value under
        //◆  that same original cut again, never a value read afresh for the same tick.
        SampleAdmissionAnswer Admit(ResourceSample sample, MonotonicCut originalCut, CancellationToken cancellation);
    }
    public interface ISeriesControl
    {
        //◆ The gap in either closure answer below is a bounded snapshot of this series' merged missingness at that
        //◆  moment, for the caller to choose from, never an instruction to append. The capture owner appends at
        //◆  most ONE gap for the series: the last snapshot it holds at its own closure, including unknown custody
        //◆  when a join was never observed, under the one stable identity this series gives it. A second append, or
        //◆  another payload under that key, is a conflicting Record write; this series issues no revision, no
        //◆  second identity and no queue, and an owed retirement still reports its snapshot.
        //◆ Start [REQ-016]: begin one resource series for this execution, independent of frame and video policy, at
        //◆  the frozen policy's sample cadence, or at the owner's baseline cadence when that policy resolved to no
        //◆  configured coverage. Any other resolution yields no cadence: Degraded, with the whole series disclosed
        //◆  as an unavailable gap and no configured value invented.
        //◆ Outcomes: Started; Degraded; Refused (no activation binding, no sink, or already started); Expired or
        //◆  Cancelled, decided elapsed-first against executionCut. Samples are read and offered on this owner's own
        //◆  activity under that one original cut, never on the caller's thread.
        CaptureAnswer Start(ActivationSnapshot activation, ISampleAdmission admission, MonotonicCut executionCut,
            CancellationToken cancellation);
        //◆ Stop [REQ-016, REQ-047]: request closure at sourceCutoff and answer StopRequested at once. It never waits
        //◆  for a held admission, a cut or a cancellation and takes no join, so the one pending sample and the
        //◆  acting wake stay this owner's until Retire observes their actual end. The cutoff bounds the reported
        //◆  extent only where it shares the clock domain of this series' own observations; it retimes none of them.
        SeriesStopAnswer Stop(ObservationTime sourceCutoff);
        //◆ Retire [REQ-016]: dispose this series' timer exactly once and join the wakes it admitted. Retired only
        //◆  after that join, so an admission returning late completes inside this call rather than needing a later
        //◆  operation; otherwise elapsed-first Expired, Cancelled or Owed, with the remaining duty intact.
        //◆ Repeatable: a further call answers from the actual join state and never counts one lost interval twice.
        SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
