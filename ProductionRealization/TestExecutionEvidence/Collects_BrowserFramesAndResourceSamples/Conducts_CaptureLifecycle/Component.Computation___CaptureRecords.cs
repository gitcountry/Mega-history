// ◆ The identities and gap records capture derives itself: trigger and window ids, one frame use's gap, the four
//   final frame-loss summaries and the resource series' late-start gap.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    // [Constraint] pure functions of their inputs, so a retry derives the same identity and content. Every id below
    //   spells the execution id with ASCII letters lowered (as completeness derives its identities), except the
    //   frame-loss ids, which bind the whole ProducerRef exactly as EvidenceGap's convention states.
    internal static class CaptureRecords
    {
        // [Constraint] the shared TriggerFact convention: ValueDigest.Of([execution id, "trigger", the source kind's
        //   declared name, source id]); a command is ("Command", its AdmissionId), a terminal basis is its
        //   BasisKind's name ("Command" or "Lifecycle", TriggerSourceKind's names) and FactId.
        internal static string TriggerId(string executionId, BasisKind kind, string sourceId)
        {
            return Id(Lower(executionId), "trigger", kind == BasisKind.Command ? "Command" : "Lifecycle", sourceId);
        }

        // [Constraint] one protection's execution-unique window: ValueDigest.Of([execution id, "window", the command's
        //   AdmissionId]); a command has at most one protection and so one window.
        internal static string WindowId(string executionId, CommandReference command)
        {
            return Id(Lower(executionId), "window", command.AdmissionId);
        }

        // [Constraint] the one gap of one frame use: its obligation (FailureVideo or VerificationStills) for one
        //   command, GapId = ValueDigest.Of([execution id, "capture-use", the obligation source's name, the command's
        //   AdmissionId, its class name or "run"]). A use settles once, so its id carries no kind; requirement is the
        //   obligation's own; stage names the capture step, never parsed; From/To are the actual bounds, null when
        //   unknown.
        internal static EvidenceGap UseGap(string executionId, EvidenceObligation use, CommandReference command, GapKind kind, string stage, ObservationTime from, ObservationTime to)
        {
            string source = use.Source == EvidenceSourceKind.FailureVideo ? "FailureVideo" : "VerificationStills";
            string scope = use.TriggerClass.HasValue ? ClassName(use.TriggerClass.Value) : "run";
            string id = Id(Lower(executionId), "capture-use", source, command.AdmissionId, scope);
            return new EvidenceGap(id, use, use.Requirement, kind, stage, from, to, "");
        }

        // [Constraint] the resource series' late start: one Degraded gap of the per-run ResourceSeries obligation at
        //   the frozen series requirement (`samples`, FrameUses.Samples), GapId = ValueDigest.Of([execution id,
        //   "capture-series", "start-late"]), stage "series-start-late". The hole between activation and the
        //   series' actual start is not timed by capture: neither the failed attempt's nor the successful attempt's
        //   time is established here, so From and To are null (unestablished, never an observed interval) and the
        //   diagnostics name the cause.
        internal static EvidenceGap LateSeriesStartGap(string executionId, EvidenceRequirement samples)
        {
            var series = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, samples, null);
            string id = Id(Lower(executionId), "capture-series", "start-late");
            return new EvidenceGap(id, series, samples, GapKind.Degraded, "series-start-late", null, null, "series start failed before a later attempt started it; extent unestablished");
        }

        // [Constraint] at most four final Optional Degraded BrowserFrames gaps, one per fixed stage/group with an
        //   observed loss (Provider/Ordinary, Ingress/Ordinary and Ingress/Cutoff from the stream's final summaries,
        //   TemporaryStorage/Ordinary from the buffer's), the first summary of each group only; an empty summary is
        //   observed none and adds no gap. GapId = ValueDigest.Of([producer.ExecutionId, producer.ProducerId,
        //   producer.Source's name, producer.Generation as invariant base-10, "frame-loss", stage name, group name]).
        //   A complete source envelope gives From/To; otherwise both are the receipt bracket marked SourceKnown false.
        //   Diagnostics hold fixed bounded counts, flags and reason bits; no claim of exact holes.
        internal static ImmutableArray<EvidenceGap> FrameLossGaps(ProducerRef frameProducer, ImmutableArray<FrameLoss> stream, ImmutableArray<FrameLoss> storage)
        {
            EvidenceGap[] gaps = new EvidenceGap[4];
            int count = 0;
            FrameLossStage[] stages = { FrameLossStage.Provider, FrameLossStage.Ingress, FrameLossStage.Ingress, FrameLossStage.TemporaryStorage };
            FrameLossGroup[] groups = { FrameLossGroup.Ordinary, FrameLossGroup.Ordinary, FrameLossGroup.Cutoff, FrameLossGroup.Ordinary };
            for (int g = 0; g < 4; g++)
            {
                FrameLoss loss = Find(stages[g] == FrameLossStage.TemporaryStorage ? storage : stream, stages[g], groups[g]);
                if (loss == null || (loss.KnownCount <= 0 && loss.Reports <= 0 && loss.UnknownCountReports <= 0)) continue;
                gaps[count++] = LossGap(frameProducer, loss);
            }
            EvidenceGap[] found = new EvidenceGap[count];
            for (int i = 0; i < count; i++) found[i] = gaps[i];
            return ImmutableArray.Create(found);
        }

        private static EvidenceGap LossGap(ProducerRef producer, FrameLoss loss)
        {
            string stage = StageName(loss.Stage), group = loss.Group == FrameLossGroup.Cutoff ? "Cutoff" : "Ordinary";
            string id = ValueDigest.Of(ImmutableArray.Create(producer.ExecutionId, producer.ProducerId, "BrowserFrames", producer.Generation.ToString(CultureInfo.InvariantCulture), "frame-loss", stage, group));
            bool envelope = loss.SourceComplete && loss.FirstSource != null && loss.LastSource != null;
            ObservationTime from = envelope ? loss.FirstSource : Receipt(loss.FirstReceipt);
            ObservationTime to = envelope ? loss.LastSource : Receipt(loss.LastReceipt);
            string diagnostics = "known " + loss.KnownCount.ToString(CultureInfo.InvariantCulture) + (loss.CountComplete ? " complete" : " partial")
                + " reports " + loss.Reports.ToString(CultureInfo.InvariantCulture) + " uncounted " + loss.UnknownCountReports.ToString(CultureInfo.InvariantCulture)
                + " sources " + loss.KnownSourceCount.ToString(CultureInfo.InvariantCulture) + (loss.SourceComplete ? " complete" : " partial")
                + " reasons " + ((int)loss.Reasons).ToString(CultureInfo.InvariantCulture) + " omitted-bytes " + loss.OmittedStageBytes.ToString(CultureInfo.InvariantCulture);
            EvidenceObligation frames = new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null);
            return new EvidenceGap(id, frames, EvidenceRequirement.Optional, GapKind.Degraded, stage + "/" + group, from, to, diagnostics);
        }

        private static FrameLoss Find(ImmutableArray<FrameLoss> losses, FrameLossStage stage, FrameLossGroup group)
        {
            if (losses.IsDefault) return null;
            foreach (FrameLoss loss in losses)
            {
                if (loss != null && loss.Stage == stage && loss.Group == group) return loss;
            }
            return null;
        }

        // [Constraint] a receipt reading kept as it was taken, with its source marked unknown; null stays null.
        private static ObservationTime Receipt(ObservationTime receipt)
        {
            if (receipt == null) return null;
            return new ObservationTime(receipt.ClockDomain, false, 0, receipt.ReceiptTick, receipt.UtcDisposition, receipt.UtcBefore, receipt.UtcAfter, receipt.Shape, receipt.Precision);
        }

        private static string StageName(FrameLossStage stage)
        {
            switch (stage)
            {
                case FrameLossStage.Provider: return "Provider";
                case FrameLossStage.Ingress: return "Ingress";
                default: return "TemporaryStorage";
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

        private static string Id(params string[] values) { return ValueDigest.Of(ImmutableArray.Create(values)); }

        private static string Lower(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < folded.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c + ('a' - 'A')) : c;
            }
            return new string(folded);
        }
    }
}
