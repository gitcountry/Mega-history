// ◆ Source matches the registered producer; bounds and priority before acceptance; exact-retry identity.
using System.Collections.Immutable;
using System;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_EvidenceIntake
{
    internal sealed class IntakeRules : IIntakeRules
    {
        public IntakeDecision Register(IntakeView view, ProducerRef producer)
        {
            if (!ValidView(view) || !ValidProducer(producer)) return Refuse(EvidenceRefusal.Invalid);
            if (!SameExecution(producer.ExecutionId, view.ExecutionId)) return Refuse(EvidenceRefusal.Foreign);
            ProducerSummary recorded = FindProducer(view.Producers, producer);
            if (recorded != null)
            {
                return recorded.Standing == ProducerStanding.Registered
                    ? new IntakeDecision(IntakeDecisionKind.NoChange, new IntakeProposal(recorded, null, false, null, 0), EvidenceRequirement.Required, EvidenceRefusal.None)
                    : Refuse(EvidenceRefusal.ProducerRetired);
            }
            if (view.HandoffBound) return Refuse(EvidenceRefusal.HandoffBound);
            ProducerSummary registered = new ProducerSummary(producer, ProducerStanding.Registered, null);
            return new IntakeDecision(IntakeDecisionKind.Proposed, new IntakeProposal(registered, null, false, null, 0), EvidenceRequirement.Required, EvidenceRefusal.None);
        }

        public RetirementDecision Retire(ProducerRetirementView view, ProducerRef producer, ImmutableArray<EvidenceGap> finalGaps)
        {
            if (view == null || view.RecordedGaps.IsDefault || !ValidProducer(producer) || finalGaps.IsDefault) return RefuseRetirement(EvidenceRefusal.Invalid);
            if (!SameExecution(producer.ExecutionId, view.ExecutionId)) return RefuseRetirement(EvidenceRefusal.Foreign);
            if (view.Producer != null && !SameProducer(view.Producer.Producer, producer)) return RefuseRetirement(EvidenceRefusal.Invalid);
            if (view.Revision == long.MaxValue) return RefuseRetirement(EvidenceRefusal.Invalid);
            EvidenceGap[] fresh = new EvidenceGap[finalGaps.Length];
            int count = 0;
            for (int i = 0; i < finalGaps.Length; i++)
            {
                EvidenceGap gap = finalGaps[i];
                if (!ValidGap(gap)) return RefuseRetirement(EvidenceRefusal.Invalid);
                EvidenceGap earlier = FindGap(finalGaps, gap.GapId, i);
                if (earlier != null)
                {
                    if (!SameGap(earlier, gap)) return RefuseRetirement(EvidenceRefusal.Invalid);
                    continue;
                }
                EvidenceGap recorded = FindGap(view.RecordedGaps, gap.GapId, view.RecordedGaps.Length);
                if (recorded == null) fresh[count++] = gap;
                else if (!SameGap(recorded, gap)) return RefuseRetirement(EvidenceRefusal.Conflict);
            }
            if (view.Producer != null && view.Producer.Standing == ProducerStanding.Retired)
            {
                return count == 0
                    ? new RetirementDecision(RetirementDecisionKind.Existing, null, EvidenceRefusal.None)
                    : RefuseRetirement(EvidenceRefusal.Conflict);
            }
            EvidenceGap[] added = new EvidenceGap[count];
            for (int i = 0; i < count; i++) added[i] = fresh[i];
            var proposal = new ProducerRetirementProposal(producer, ImmutableArray.Create(added), view.RequesterPurpose);
            return new RetirementDecision(RetirementDecisionKind.Proposed, proposal, EvidenceRefusal.None);
        }

        public IntakeDecision Accept(IntakeView view, PolicyTerms terms, CandidateRequest request, QualifiedRepresentation qualified)
        {
            if (!ValidView(view) || terms == null || terms.Capture == null || terms.Obligations.IsDefault || request == null) return Refuse(EvidenceRefusal.Invalid);
            SourceOccurrence occurrence = request.Occurrence;
            ItemUse use = request.Use;
            if (!ValidProducer(request.Producer) || occurrence == null || string.IsNullOrEmpty(occurrence.OccurrenceId) || occurrence.Binding == null
                || occurrence.Captured == null || use == null || request.Bytes.IsDefault) return Refuse(EvidenceRefusal.Invalid);
            if (!SameExecution(request.Producer.ExecutionId, view.ExecutionId)) return Refuse(EvidenceRefusal.Foreign);
            if (use.Command != null && !SameExecution(use.Command.ExecutionId, view.ExecutionId)) return Refuse(EvidenceRefusal.Foreign);
            if (request.Kind != CandidateKind.Jpeg || (use.Role != ItemRole.VideoInput && use.Role != ItemRole.AdmittedStill)) return Refuse(EvidenceRefusal.Invalid);
            if (use.Role == ItemRole.VideoInput && (!use.TriggerClass.HasValue || string.IsNullOrEmpty(use.WindowId))) return Refuse(EvidenceRefusal.Invalid);
            if (use.Role == ItemRole.AdmittedStill && !string.IsNullOrEmpty(use.WindowId)) return Refuse(EvidenceRefusal.Invalid);
            EvidenceObligation obligation = FindObligation(terms.Obligations, use.Role == ItemRole.VideoInput ? EvidenceSourceKind.FailureVideo : EvidenceSourceKind.VerificationStills, use.TriggerClass);
            if (obligation == null) return Refuse(EvidenceRefusal.Invalid);
            if (qualified == null || qualified.Kind != RepresentationKind.Jpeg || qualified.Length != occurrence.Binding.Length
                || !string.Equals(qualified.Sha256, occurrence.Binding.Sha256)) return Refuse(EvidenceRefusal.QualificationRefused);
            ProducerSummary producer = FindProducer(view.Producers, request.Producer);
            ItemUse owned = new ItemUse(use.Role, obligation.Requirement, use.Command, use.Role == ItemRole.AdmittedStill ? "" : use.WindowId, use.TriggerClass);
            ItemSummary recorded = FindOccurrence(view.Items, request.Producer, occurrence.OccurrenceId);
            if (recorded != null)
            {
                if (!SameOccurrence(recorded.Occurrence, occurrence)) return Refuse(EvidenceRefusal.Conflict);
                ItemUse equal = FindUse(recorded.Uses, owned);
                if (equal != null) return new IntakeDecision(IntakeDecisionKind.NoChange, new IntakeProposal(producer, recorded, false, null, 0), equal.Requirement, EvidenceRefusal.None);
                if (recorded.RetirementMarked || recorded.DeletionEstablished) return Refuse(EvidenceRefusal.InputRetired);
            }
            if (producer == null) return Refuse(EvidenceRefusal.Invalid);
            if (producer.Standing != ProducerStanding.Registered) return Refuse(EvidenceRefusal.ProducerRetired);
            if (view.Revision == long.MaxValue) return Refuse(EvidenceRefusal.Invalid);
            if (recorded != null) return AddUse(producer, recorded, owned, terms.Capture);
            return NewItem(view, producer, occurrence, owned, terms.Capture);
        }

        public IntakeDecision Recorded(IntakeView view, CandidateRequest request)
        {
            if (!ValidView(view) || request == null) return null;
            SourceOccurrence occurrence = request.Occurrence;
            ItemUse use = request.Use;
            if (!ValidProducer(request.Producer) || occurrence == null || string.IsNullOrEmpty(occurrence.OccurrenceId) || occurrence.Binding == null
                || occurrence.Captured == null || use == null || request.Bytes.IsDefault || request.Kind != CandidateKind.Jpeg) return null;
            if (!SameExecution(request.Producer.ExecutionId, view.ExecutionId)) return null;
            ItemSummary recorded = FindOccurrence(view.Items, request.Producer, occurrence.OccurrenceId);
            if (recorded == null || !SameOccurrence(recorded.Occurrence, occurrence)) return null;
            ItemUse equal = FindUse(recorded.Uses, new ItemUse(use.Role, use.Requirement, use.Command, string.IsNullOrEmpty(use.WindowId) ? "" : use.WindowId, use.TriggerClass));
            if (equal == null) return null;
            return new IntakeDecision(IntakeDecisionKind.NoChange, new IntakeProposal(FindProducer(view.Producers, request.Producer), recorded, false, null, 0), equal.Requirement, EvidenceRefusal.None);
        }

        public IntakeDecision Gap(IntakeView view, ProducerRef producer, EvidenceGap gap)
        {
            if (!ValidView(view) || !ValidProducer(producer) || !ValidGap(gap)) return Refuse(EvidenceRefusal.Invalid);
            if (!SameExecution(producer.ExecutionId, view.ExecutionId)) return Refuse(EvidenceRefusal.Foreign);
            EvidenceGap recorded = FindGap(view.RecordedGaps, gap.GapId, view.RecordedGaps.Length);
            if (recorded != null)
            {
                return SameGap(recorded, gap)
                    ? new IntakeDecision(IntakeDecisionKind.NoChange, null, recorded.Requirement, EvidenceRefusal.None)
                    : Refuse(EvidenceRefusal.Conflict);
            }
            ProducerSummary summary = FindProducer(view.Producers, producer);
            if (summary == null) return Refuse(EvidenceRefusal.Invalid);
            if (summary.Standing != ProducerStanding.Registered) return Refuse(EvidenceRefusal.ProducerRetired);
            if (view.Revision == long.MaxValue) return Refuse(EvidenceRefusal.Invalid);
            return new IntakeDecision(IntakeDecisionKind.Proposed, new IntakeProposal(summary, null, false, gap, 0), gap.Requirement, EvidenceRefusal.None);
        }

        public IntakeDecision Samples(IntakeView view, ProducerRef producer, PolicyTerms terms, int count)
        {
            if (!ValidView(view) || !ValidProducer(producer) || producer.Source != EvidenceSourceKind.ResourceSeries || count < 1) return Refuse(EvidenceRefusal.Invalid);
            if (!SameExecution(producer.ExecutionId, view.ExecutionId)) return Refuse(EvidenceRefusal.Foreign);
            ProducerSummary summary = FindProducer(view.Producers, producer);
            if (summary == null) return Refuse(EvidenceRefusal.Invalid);
            if (summary.Standing != ProducerStanding.Registered) return Refuse(EvidenceRefusal.ProducerRetired);
            if (view.Revision == long.MaxValue) return Refuse(EvidenceRefusal.Invalid);
            return new IntakeDecision(IntakeDecisionKind.Proposed, new IntakeProposal(summary, null, false, null, count), EvidenceRequirement.Required, EvidenceRefusal.None);
        }

        private static IntakeDecision AddUse(ProducerSummary producer, ItemSummary recorded, ItemUse owned, CaptureTerms capture)
        {
            if (owned.Role == ItemRole.VideoInput)
            {
                int windows = 0;
                for (int i = 0; i < recorded.Uses.Length; i++)
                {
                    ItemUse prior = recorded.Uses[i];
                    if (prior.Role != ItemRole.VideoInput) continue;
                    if (string.Equals(prior.WindowId, owned.WindowId)) return Refuse(EvidenceRefusal.Conflict);
                    windows++;
                }
                if (windows >= capture.MaxWindows) return Refuse(EvidenceRefusal.OverBound);
            }
            ItemUse[] uses = new ItemUse[recorded.Uses.Length + 1];
            for (int i = 0; i < recorded.Uses.Length; i++) uses[i] = recorded.Uses[i];
            uses[recorded.Uses.Length] = owned;
            ItemSummary item = new ItemSummary(recorded.Item, recorded.Producer, recorded.Occurrence, ImmutableArray.Create(uses), recorded.RetirementMarked, recorded.DeletionEstablished);
            return new IntakeDecision(IntakeDecisionKind.Proposed, new IntakeProposal(producer, item, false, null, 0), owned.Requirement, EvidenceRefusal.None);
        }

        private static IntakeDecision NewItem(IntakeView view, ProducerSummary producer, SourceOccurrence occurrence, ItemUse owned, CaptureTerms capture)
        {
            long length = occurrence.Binding.Length;
            if (length <= 0 || length > capture.MaxJpegBytes) return Refuse(EvidenceRefusal.OverBound);
            if (owned.Role == ItemRole.VideoInput && capture.MaxWindows < 1) return Refuse(EvidenceRefusal.OverBound);
            if (view.AcceptedFrames < 0 || view.AcceptedBytes < 0) return Refuse(EvidenceRefusal.Invalid);
            if (view.AcceptedFrames >= capture.MaxExecutionFrames) return Refuse(EvidenceRefusal.OverBound);
            long ceiling = capture.EvidenceByteBound;
            if (owned.Requirement == EvidenceRequirement.Optional) ceiling -= capture.RequiredReserveBytes;
            if (view.AcceptedBytes > ceiling || length > ceiling - view.AcceptedBytes) return Refuse(EvidenceRefusal.OverBound);
            long revision = view.Revision + 1;
            string itemId = "item-" + (view.Items.Length + 1).ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < view.Items.Length; i++)
            {
                if (string.Equals(view.Items[i].Item.ItemId, itemId)) return Refuse(EvidenceRefusal.Invalid);
            }
            string generation = itemId + "-r" + revision.ToString(CultureInfo.InvariantCulture);
            EvidenceReference reference = new EvidenceReference(view.ExecutionId, itemId, revision, generation, length, occurrence.Binding.Sha256);
            ItemSummary item = new ItemSummary(reference, producer.Producer, occurrence, ImmutableArray.Create(owned), false, false);
            return new IntakeDecision(IntakeDecisionKind.Proposed, new IntakeProposal(producer, item, true, null, 0), owned.Requirement, EvidenceRefusal.None);
        }

        private static bool ValidView(IntakeView view)
        {
            return view != null && !string.IsNullOrEmpty(view.ExecutionId) && !view.Producers.IsDefault && !view.Items.IsDefault && !view.RecordedGaps.IsDefault;
        }

        private static bool ValidProducer(ProducerRef producer)
        {
            return producer != null && !string.IsNullOrEmpty(producer.ExecutionId) && !string.IsNullOrEmpty(producer.ProducerId) && producer.Generation >= 0;
        }

        private static bool ValidGap(EvidenceGap gap)
        {
            return gap != null && !string.IsNullOrEmpty(gap.GapId) && gap.Obligation != null;
        }

        private static ProducerSummary FindProducer(ImmutableArray<ProducerSummary> producers, ProducerRef producer)
        {
            for (int i = 0; i < producers.Length; i++)
            {
                if (SameProducer(producers[i].Producer, producer)) return producers[i];
            }
            return null;
        }

        private static ItemSummary FindOccurrence(ImmutableArray<ItemSummary> items, ProducerRef producer, string occurrenceId)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (SameProducer(items[i].Producer, producer) && string.Equals(items[i].Occurrence.OccurrenceId, occurrenceId)) return items[i];
            }
            return null;
        }

        private static ItemUse FindUse(ImmutableArray<ItemUse> uses, ItemUse use)
        {
            for (int i = 0; i < uses.Length; i++)
            {
                ItemUse u = uses[i];
                if (u.Role == use.Role && SameCommand(u.Command, use.Command) && string.Equals(u.WindowId, use.WindowId) && SameClass(u.TriggerClass, use.TriggerClass)) return u;
            }
            return null;
        }

        private static EvidenceGap FindGap(ImmutableArray<EvidenceGap> gaps, string gapId, int before)
        {
            for (int i = 0; i < before; i++)
            {
                if (string.Equals(gaps[i].GapId, gapId)) return gaps[i];
            }
            return null;
        }

        private static EvidenceObligation FindObligation(ImmutableArray<EvidenceObligation> obligations, EvidenceSourceKind source, TriggerClass? triggerClass)
        {
            for (int i = 0; i < obligations.Length; i++)
            {
                EvidenceObligation o = obligations[i];
                if (o != null && o.Source == source && SameClass(o.TriggerClass, triggerClass)) return o;
            }
            return null;
        }

        private static bool SameProducer(ProducerRef a, ProducerRef b)
        {
            if (a == null || b == null) return false;
            return SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.ProducerId, b.ProducerId) && a.Source == b.Source && a.Generation == b.Generation;
        }

        private static bool SameOccurrence(SourceOccurrence a, SourceOccurrence b)
        {
            return string.Equals(a.OccurrenceId, b.OccurrenceId) && a.Held == b.Held && SameSession(a.Session, b.Session) && SameTime(a.Captured, b.Captured)
                && a.Binding.Length == b.Binding.Length && string.Equals(a.Binding.Sha256, b.Binding.Sha256);
        }

        private static bool SameGap(EvidenceGap a, EvidenceGap b)
        {
            return string.Equals(a.GapId, b.GapId) && a.Obligation.Source == b.Obligation.Source && a.Obligation.Requirement == b.Obligation.Requirement
                && SameClass(a.Obligation.TriggerClass, b.Obligation.TriggerClass) && a.Requirement == b.Requirement && a.Kind == b.Kind
                && string.Equals(a.Stage, b.Stage) && SameTime(a.From, b.From) && SameTime(a.To, b.To) && string.Equals(a.Diagnostics, b.Diagnostics);
        }

        private static bool SameClass(TriggerClass? a, TriggerClass? b)
        {
            if (!a.HasValue || !b.HasValue) return !a.HasValue && !b.HasValue;
            return a.Value == b.Value;
        }

        private static bool SameCommand(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return a == null && b == null;
            return SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }

        // [Constraint] execution ids differing only in ASCII case name one execution (ordinal comparison ignoring
        //   case); producer, admission, occurrence and window ids stay exact.
        private static bool SameExecution(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static bool SameSession(ObservedSession a, ObservedSession b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.SessionId, b.SessionId) && a.Occurrence == b.Occurrence;
        }

        private static bool SameTime(ObservationTime a, ObservationTime b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ClockDomain, b.ClockDomain) && a.SourceKnown == b.SourceKnown && a.SourceTick == b.SourceTick
                && a.ReceiptTick == b.ReceiptTick && a.UtcDisposition == b.UtcDisposition && a.UtcBefore.UtcTicks == b.UtcBefore.UtcTicks
                && a.UtcAfter.UtcTicks == b.UtcAfter.UtcTicks && a.Shape == b.Shape && a.Precision.Ticks == b.Precision.Ticks;
        }

        private static IntakeDecision Refuse(EvidenceRefusal why)
        {
            return new IntakeDecision(IntakeDecisionKind.Refused, null, EvidenceRequirement.Required, why);
        }

        private static RetirementDecision RefuseRetirement(EvidenceRefusal why)
        {
            return new RetirementDecision(RetirementDecisionKind.Refused, null, why);
        }
    }
}
