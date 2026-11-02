//◆ Controls the resource series' start, stop request and retirement, and keeps the admission it was handed.
//◆ Best-known arts: one-collaborator protocol substitute; producer-supplied sink; recorded interaction.
//◇ Minimal sufficiency: the captured admission port replaces a cadence activity, thread or sampler of its own.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Retains the exact activation it was started with and the admission port capture handed it, so a case
    //◆  drives one inline sample exactly as the real sampler would and can state that the series was started
    //◆  for a run whose settings froze no coverage at all. Its own cadence stays its owner's business.
    //◆ This substitute establishes only what capture asked of the series and what it did with a scripted stop
    //◆  or final gap. Real cadence, readings and missed intervals are the sampler owner's own claims.
    internal sealed class SeriesControl : ISeriesControl
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private CaptureStanding _start = CaptureStanding.Started;
        private CaptureStanding _retire = CaptureStanding.Retired;
        private GapFact _stopGap;
        private GapFact _retireGap;

        internal SeriesControl(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            Activations = new List<ActivationSnapshot>();
            StopCutoffs = new List<ObservationTime>();
        }

        internal List<ActivationSnapshot> Activations { get; }
        internal List<ObservationTime> StopCutoffs { get; }
        internal ISampleAdmission Admission { get; private set; }
        internal int RetireCalls { get; private set; }

        internal void RefuseStart() { _start = CaptureStanding.Refused; }

        //◆ The gap the stop REQUEST hands back. It must not reach the record: the one appended series gap is
        //◆  the final frozen snapshot retirement hands back, so a case scripts both and asserts which appeared.
        internal void AnswerStopGap(GapFact gap) { _stopGap = gap; }

        internal void AnswerRetireGap(GapFact gap) { _retireGap = gap; }

        internal void AnswerOwedRetirement() { _retire = CaptureStanding.Owed; }

        internal void AnswerRetired() { _retire = CaptureStanding.Retired; }

        public CaptureAnswer Start(ActivationSnapshot activation, ISampleAdmission admission,
            MonotonicCut executionCut, CancellationToken cancellation)
        {
            Activations.Add(activation);
            Admission = admission;
            _journal.Note("series.start");
            return new CaptureAnswer(_start, null, RecordFault.None, null);
        }

        public SeriesStopAnswer Stop(ObservationTime sourceCutoff)
        {
            StopCutoffs.Add(sourceCutoff);
            _journal.Note("series.stop");
            return new SeriesStopAnswer(CaptureStanding.StopRequested, _stopGap);
        }

        public SeriesStopAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            RetireCalls++;
            _journal.Note("series.retire");
            return new SeriesStopAnswer(_retire, _retire == CaptureStanding.Retired ? _retireGap : null);
        }
    }
}
