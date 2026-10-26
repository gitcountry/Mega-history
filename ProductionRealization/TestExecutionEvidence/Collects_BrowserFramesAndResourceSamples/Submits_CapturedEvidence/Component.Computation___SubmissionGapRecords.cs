// ◆ The producer-bound gap records submission derives itself (sampling facts, retirement disclosures) and its
//   recognition of the four final frame-loss summaries by their canonical full-producer identity.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    internal static class SubmissionGapRecords
    {
        // [Constraint] the one conversion of a sampling fact, as IEvidenceSubmission.QueueSamplingGap declares it: a
        //   pure function of the fact and the scope, so the same fact is always the same GapId and content.
        internal static EvidenceGap SamplingGap(SubmissionScope scope, ResourceSamplingGap gap)
        {
            string cause = CauseName(gap.Cause);
            string first = gap.FirstDue.ToString(CultureInfo.InvariantCulture);
            string id = Identity(scope.ResourceProducer, "resource-sampling", cause, first);
            string diagnostics = "due " + first + " count " + gap.DueCount.ToString(CultureInfo.InvariantCulture);
            return new EvidenceGap(id, Series(scope), scope.Samples, GapKind.Degraded, cause, gap.From, gap.Finding, diagnostics);
        }

        // [Constraint] one producer's final gaps: its owed gaps unchanged (their own GapIds and content), then one gap
        //   per still still owed (DeliveryUnconfirmed, stage StillReplyUnknown, when an attempt began, since its record
        //   may exist; otherwise Degraded, stage StillNotSubmitted), of its still obligation and requirement, From and
        //   To its frame's Source time, then the coalesced never-stored samples (Degraded, stage SamplesNotStored) and
        //   unconfirmed batches (DeliveryUnconfirmed, stage BatchReplyUnknown) when present, then one Degraded
        //   OwedRecordsDropped gap per dropped obligation and requirement, with no invented endpoints. Disclosure
        //   GapIds bind the whole `producer`, so a retry and every recomputation give the same identity; a still's
        //   binds its command's AdmissionId and its obligation's class (or "run").
        internal static ImmutableArray<EvidenceGap> FinalGaps(SubmissionScope scope, ProducerRef producer, RetirementFacts facts)
        {
            EvidenceGap[] gaps = new EvidenceGap[facts.Owed.Length + facts.Stills.Length + 2 + facts.Dropped.Length];
            int count = 0;
            for (int i = 0; i < facts.Owed.Length; i++) gaps[count++] = facts.Owed[i];
            for (int i = 0; i < facts.Stills.Length; i++)
            {
                UndeliveredStill undelivered = facts.Stills[i];
                PendingStill still = undelivered.Still;
                EvidenceObligation o = still.Still;
                string id = Identity(producer, "still-undelivered", still.Command.AdmissionId, o.TriggerClass.HasValue ? ClassName(o.TriggerClass.Value) : "run");
                gaps[count++] = undelivered.Attempted
                    ? new EvidenceGap(id, o, o.Requirement, GapKind.DeliveryUnconfirmed, "StillReplyUnknown", still.Frame.Source, still.Frame.Source, "")
                    : new EvidenceGap(id, o, o.Requirement, GapKind.Degraded, "StillNotSubmitted", still.Frame.Source, still.Frame.Source, "");
            }
            if (facts.Degraded != null)
                gaps[count++] = Disclosure(scope, producer, GapKind.Degraded, "Degraded", "SamplesNotStored", facts.Degraded);
            if (facts.Unconfirmed != null)
                gaps[count++] = Disclosure(scope, producer, GapKind.DeliveryUnconfirmed, "DeliveryUnconfirmed", "BatchReplyUnknown", facts.Unconfirmed);
            for (int i = 0; i < facts.Dropped.Length; i++)
            {
                DroppedRecords dropped = facts.Dropped[i];
                EvidenceObligation o = dropped.Obligation;
                string key = SourceName(o.Source) + "|" + (o.TriggerClass.HasValue ? ClassName(o.TriggerClass.Value) : "") + "|" + RequirementName(o.Requirement);
                string id = Identity(producer, "owed-records-dropped", key, RequirementName(dropped.Requirement));
                gaps[count++] = new EvidenceGap(id, o, dropped.Requirement, GapKind.Degraded, "OwedRecordsDropped", null, null, "records " + dropped.Count.ToString(CultureInfo.InvariantCulture));
            }
            EvidenceGap[] fixedGaps = new EvidenceGap[count];
            for (int i = 0; i < count; i++) fixedGaps[i] = gaps[i];
            return ImmutableArray.Create(fixedGaps);
        }

        // [Constraint] whether `gap` is one of `frameProducer`'s four final raw frame-loss summaries in their existing
        //   form (IEvidenceSubmission.RecordGap); the identity is recomputed from the producer, never read from Stage.
        //   The stage and group names are FrameLossStage's and FrameLossGroup's declared enum names.
        internal static bool IsFrameLossSummary(ProducerRef frameProducer, EvidenceGap gap)
        {
            EvidenceObligation o = gap.Obligation;
            if (frameProducer == null || o == null || o.Source != EvidenceSourceKind.BrowserFrames || o.Requirement != EvidenceRequirement.Optional
                || o.TriggerClass.HasValue || gap.Requirement != EvidenceRequirement.Optional || gap.Kind != GapKind.Degraded) return false;
            return string.Equals(gap.GapId, Identity(frameProducer, "frame-loss", "Provider", "Ordinary"))
                || string.Equals(gap.GapId, Identity(frameProducer, "frame-loss", "Ingress", "Ordinary"))
                || string.Equals(gap.GapId, Identity(frameProducer, "frame-loss", "Ingress", "Cutoff"))
                || string.Equals(gap.GapId, Identity(frameProducer, "frame-loss", "TemporaryStorage", "Ordinary"));
        }

        private static EvidenceGap Disclosure(SubmissionScope scope, ProducerRef producer, GapKind kind, string part, string stage, SampleSpan span)
        {
            string id = Identity(producer, "resource-samples", part, "");
            return new EvidenceGap(id, Series(scope), scope.Samples, kind, stage, span.From, span.To, "samples " + span.Count.ToString(CultureInfo.InvariantCulture));
        }

        // [Constraint] the frozen per-run resource-series obligation of the scope, never a default coverage.
        private static EvidenceObligation Series(SubmissionScope scope)
        {
            return new EvidenceObligation(EvidenceSourceKind.ResourceSeries, scope.Samples, null);
        }

        private static string Identity(ProducerRef producer, string kind, string part, string detail)
        {
            return ValueDigest.Of(ImmutableArray.Create(producer.ExecutionId, producer.ProducerId, SourceName(producer.Source), producer.Generation.ToString(CultureInfo.InvariantCulture), kind, part, detail));
        }

        private static string CauseName(SamplingGapCause cause)
        {
            switch (cause)
            {
                case SamplingGapCause.MissedScheduledInterval: return "MissedScheduledInterval";
                case SamplingGapCause.SampleReadUnestablished: return "SampleReadUnestablished";
                default: return "SelfUnestablished";
            }
        }

        private static string SourceName(EvidenceSourceKind source)
        {
            switch (source)
            {
                case EvidenceSourceKind.BrowserFrames: return "BrowserFrames";
                case EvidenceSourceKind.BrowserDiagnostics: return "BrowserDiagnostics";
                case EvidenceSourceKind.LifecycleObservations: return "LifecycleObservations";
                case EvidenceSourceKind.ResourceSeries: return "ResourceSeries";
                case EvidenceSourceKind.VerificationStills: return "VerificationStills";
                default: return "FailureVideo";
            }
        }

        private static string ClassName(TriggerClass triggerClass)
        {
            switch (triggerClass)
            {
                case TriggerClass.ContinuedFailure: return "ContinuedFailure";
                case TriggerClass.BlockingFailure: return "BlockingFailure";
                case TriggerClass.ContinuationThreshold: return "ContinuationThreshold";
                case TriggerClass.ExecutionTimeout: return "ExecutionTimeout";
                case TriggerClass.InterruptionOrBoundaryLoss: return "InterruptionOrBoundaryLoss";
                default: return "EvidenceDegradation";
            }
        }

        private static string RequirementName(EvidenceRequirement requirement)
        {
            return requirement == EvidenceRequirement.Required ? "Required" : "Optional";
        }
    }
}
