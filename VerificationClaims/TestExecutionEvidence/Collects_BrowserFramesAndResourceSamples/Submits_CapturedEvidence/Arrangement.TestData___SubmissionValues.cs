// ◆ Closed values for submission cases: one execution's grants, its two source producers, numbered samples with their
//   own observation times, gaps of each supported form, and the identities the declared conventions name.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    internal static class SubmissionValues
    {
        internal const string Execution = "execution-7";
        internal static readonly TimeSpan Cadence = TimeSpan.FromSeconds(1);

        internal static WriterGrant Grant(long epoch) { return Grant(Execution, epoch); }

        internal static WriterGrant Grant(string execution, long epoch)
        {
            return new WriterGrant(new ExecutionBinding(new StorageRoot(@"C:\mega root"), execution, "activation-1"), "holder-1", epoch, "fence-" + epoch, GrantPurpose.Live);
        }

        internal static ProducerRef Resource(long generation) { return new ProducerRef(Execution, "capture", EvidenceSourceKind.ResourceSeries, generation); }
        internal static ProducerRef Frames(long generation) { return new ProducerRef(Execution, "capture", EvidenceSourceKind.BrowserFrames, generation); }

        internal static SubmissionScope Scope(long generation, int maxOwedRecords) { return Scope(generation, maxOwedRecords, EvidenceRequirement.Required); }

        internal static SubmissionScope Scope(long generation, int maxOwedRecords, EvidenceRequirement series)
        {
            return new SubmissionScope(Frames(generation), Resource(generation), maxOwedRecords, series, Grant(generation), Cadence, null);
        }

        internal static MachineSample Sample(int n)
        {
            var observed = new ObservationTime("mega-clock-test", false, 0, 1000 + n, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
            var seconds = new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(n));
            var bytes = new Measured<long>(Disposition.Observed, n);
            return new MachineSample(new Measured<double>(Disposition.Observed, n), seconds, seconds, bytes, bytes, bytes, ImmutableArray<OwnProcessSample>.Empty, observed);
        }

        internal static ImmutableArray<MachineSample> One(MachineSample sample) { return ImmutableArray.Create(sample); }

        internal static EvidenceGap Gap(string id, EvidenceSourceKind source, EvidenceRequirement requirement, TriggerClass? triggerClass)
        {
            return new EvidenceGap(id, new EvidenceObligation(source, requirement, triggerClass), requirement, GapKind.CaptureMissing, "Temporary", null, null, null);
        }

        // [Constraint] one of the four final raw frame-loss summaries, with EvidenceGap's frame-loss GapId of
        //   `producer` computed here from FrameLossStage/FrameLossGroup's declared names.
        internal static EvidenceGap FrameLoss(ProducerRef producer, FrameLossStage stage, FrameLossGroup group, EvidenceRequirement requirement)
        {
            string id = ValueDigest.Of(ImmutableArray.Create(producer.ExecutionId, producer.ProducerId, producer.Source.ToString(), producer.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture), "frame-loss", stage.ToString(), group.ToString()));
            return new EvidenceGap(id, new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null), requirement, GapKind.Degraded, "FrameLoss", null, null, "losses 2");
        }

        // [Constraint] the GapId the QueueSamplingGap declaration names for a fact of `producer`.
        internal static string SamplingGapId(ProducerRef producer, SamplingGapCause cause, long firstDue)
        {
            return ValueDigest.Of(ImmutableArray.Create(producer.ExecutionId, producer.ProducerId, producer.Source.ToString(), producer.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture), "resource-sampling", cause.ToString(), firstDue.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
    }
}
