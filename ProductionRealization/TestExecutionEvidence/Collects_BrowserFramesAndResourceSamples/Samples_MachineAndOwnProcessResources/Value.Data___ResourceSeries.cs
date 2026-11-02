//◆ Inline sample admission and the actual missed or unconfirmed close span.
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
    public enum SampleAdmissionStanding { Written, Deferred, Owed, Refused }

    public sealed class SampleAdmissionAnswer
    {
        public SampleAdmissionAnswer(
            SampleAdmissionStanding standing,
            FactWriteAnswer write)
        {
            Standing = standing;
            Write = write;
        }
        public SampleAdmissionStanding Standing { get; }
        public FactWriteAnswer Write { get; }
    }

    public sealed class SeriesStopAnswer
    {
        public SeriesStopAnswer(
            CaptureStanding standing,
            GapFact gap)
        {
            Standing = standing;
            Gap = gap;
        }
        public CaptureStanding Standing { get; }
        public GapFact Gap { get; }
    }
}
