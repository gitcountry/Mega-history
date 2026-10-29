// ◆ Marks verified encoding inputs for removal; keeps stills, other uses, live producers and unfinished pins.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    // [Constraint] Decide's proposal: Marked holds the eligible requested inputs whose deletion is not established
    //   (already marked or to be marked now), Established the requested inputs whose deletion is already established;
    //   every other requested input is Kept with its reason. Refused: Invalid for a malformed request, an unknown job
    //   or input, or one input twice; Conflict for a JobRef or input reference that differs from the recorded one;
    //   OutputMismatch unless `job` is Completed with exactly `verifiedOutput`. Kept reasons, first that applies: an
    //   AdmittedStill use (AdmittedStill), any other use than VideoInput or no use (NotEncodingOwned), not pinned by
    //   `job` (NoMatchingVerifiedOutput), a pin of a Pending or Processing job (PinnedByNonTerminalJob), its producer
    //   not recorded Retired (ProducerNotRetired). Required is never a keep reason once the containing job verified.
    internal sealed class RetentionRules : IRetentionRules
    {
        public RetentionDecision Decide(RetentionView view, JobRef job, EvidenceReference verifiedOutput, ImmutableArray<EvidenceReference> inputs)
        {
            if (!ValidView(view) || job == null || verifiedOutput == null || inputs.IsDefault || inputs.Length == 0) return Refuse(EvidenceRefusal.Invalid);
            JobSummary recorded = FindJob(view.Jobs, job.JobId);
            if (recorded == null) return Refuse(EvidenceRefusal.Invalid);
            if (!SameJobRef(recorded.Job, job)) return Refuse(EvidenceRefusal.Conflict);
            if (recorded.Disposition != JobDisposition.Completed || recorded.VerifiedOutput == null || !SameReference(recorded.VerifiedOutput, verifiedOutput)) return Refuse(EvidenceRefusal.OutputMismatch);
            EvidenceReference[] marked = new EvidenceReference[0];
            EvidenceReference[] established = new EvidenceReference[0];
            KeptInput[] kept = new KeptInput[0];
            for (int i = 0; i < inputs.Length; i++)
            {
                EvidenceReference input = inputs[i];
                if (input == null || string.IsNullOrEmpty(input.ItemId)) return Refuse(EvidenceRefusal.Invalid);
                for (int e = 0; e < i; e++) if (string.Equals(inputs[e].ItemId, input.ItemId)) return Refuse(EvidenceRefusal.Invalid);
                ItemSummary item = FindItem(view.Items, input.ItemId);
                if (item == null) return Refuse(EvidenceRefusal.Invalid);
                if (!SameReference(item.Item, input)) return Refuse(EvidenceRefusal.Conflict);
                if (item.DeletionEstablished) { established = Append(established, item.Item); continue; }
                bool invalidPinFacts;
                KeepReason? reason = Keep(view, recorded, item, out invalidPinFacts);
                if (invalidPinFacts) return Refuse(EvidenceRefusal.Invalid);
                if (reason.HasValue) kept = Append(kept, new KeptInput(item.Item, reason.Value));
                else marked = Append(marked, item.Item);
            }
            return new RetentionDecision(new RetirementProposal(ImmutableArray.Create(marked), ImmutableArray.Create(established)), ImmutableArray.Create(kept), EvidenceRefusal.None);
        }

        // [Constraint] Established exactly for Absent (or a deletion already established); StillPresent and Unknown
        //   keep the input in Marked, its deletion owed. An unmarked input is Refused(Conflict): no removal of an input
        //   this record never marked is confirmed. An ObservedRevision other than the view's (an observation made under
        //   another record than the one judged) is Refused(Invalid).
        public RetentionDecision ConfirmDeletion(RetentionView view, RemovalObservation observed)
        {
            if (!ValidView(view) || observed == null || observed.Input == null || string.IsNullOrEmpty(observed.Input.ItemId)) return Refuse(EvidenceRefusal.Invalid);
            ItemSummary item = FindItem(view.Items, observed.Input.ItemId);
            if (item == null) return Refuse(EvidenceRefusal.Invalid);
            if (!SameReference(item.Item, observed.Input)) return Refuse(EvidenceRefusal.Conflict);
            ImmutableArray<EvidenceReference> one = ImmutableArray.Create(item.Item);
            ImmutableArray<EvidenceReference> none = ImmutableArray<EvidenceReference>.Empty;
            if (item.DeletionEstablished) return new RetentionDecision(new RetirementProposal(none, one), ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
            if (!item.RetirementMarked) return Refuse(EvidenceRefusal.Conflict);
            if (observed.ObservedRevision != view.Revision) return Refuse(EvidenceRefusal.Invalid);
            bool absent = observed.Status == RemovalStatus.Absent;
            return new RetentionDecision(new RetirementProposal(absent ? none : one, absent ? one : none), ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
        }

        private static KeepReason? Keep(RetentionView view, JobSummary job, ItemSummary item, out bool invalidPinFacts)
        {
            invalidPinFacts = false;
            ItemUseSummary uses = item.UseSummary;
            if (uses == null || uses.Item == null || !SameReference(uses.Item, item.Item) ||
                uses.Standing != ItemUseSetStanding.Present || !uses.Count.HasValue || uses.Count.Value <= 0) return KeepReason.NotEncodingOwned;
            if (uses.HasAdmittedStill == true) return KeepReason.AdmittedStill;
            if (uses.HasAdmittedStill != false || uses.AllVideoInput != true) return KeepReason.NotEncodingOwned;
            if (!Pins(job, item.Item.ItemId)) return KeepReason.NoMatchingVerifiedOutput;
            bool pinned;
            if (!TryPinFacts(view, item.Item, out pinned))
            {
                invalidPinFacts = true;
                return null;
            }
            if (pinned) return KeepReason.PinnedByNonTerminalJob;
            ProducerSummary producer = FindProducer(view.Producers, item.Producer);
            if (producer == null || producer.Standing != ProducerStanding.Retired) return KeepReason.ProducerNotRetired;
            return null;
        }

        private static bool TryPinFacts(RetentionView view, EvidenceReference input, out bool anyNonterminalPin)
        {
            anyNonterminalPin = false;
            if (view.PinFacts.IsDefault) return false;
            bool found = false;
            for (int i = 0; i < view.PinFacts.Length; i++)
            {
                InputPinFacts facts = view.PinFacts[i];
                if (facts == null || facts.Input == null) return false;
                if (!string.Equals(facts.Input.ItemId, input.ItemId)) continue;
                if (found || !SameReference(facts.Input, input) || !SameExecution(facts.Input.ExecutionId, view.ExecutionId) ||
                    !facts.AnyNonterminalPin.HasValue) return false;
                found = true;
                anyNonterminalPin = facts.AnyNonterminalPin.Value;
            }
            return found;
        }

        private static bool Pins(JobSummary job, string itemId)
        {
            if (job.Windows.IsDefault) return false;
            for (int w = 0; w < job.Windows.Length; w++)
            {
                JobWindow window = job.Windows[w];
                if (window == null || window.Frames.IsDefault) continue;
                for (int f = 0; f < window.Frames.Length; f++)
                {
                    JobFrame frame = window.Frames[f];
                    if (frame != null && frame.Item != null && string.Equals(frame.Item.ItemId, itemId)) return true;
                }
            }
            return false;
        }

        private static bool ValidView(RetentionView view)
        {
            return view != null && !string.IsNullOrEmpty(view.ExecutionId) && !view.Items.IsDefault && !view.Jobs.IsDefault && !view.Producers.IsDefault;
        }

        private static JobSummary FindJob(ImmutableArray<JobSummary> jobs, string jobId)
        {
            for (int i = 0; i < jobs.Length; i++) if (jobs[i] != null && jobs[i].Job != null && string.Equals(jobs[i].Job.JobId, jobId)) return jobs[i];
            return null;
        }

        private static ItemSummary FindItem(ImmutableArray<ItemSummary> items, string itemId)
        {
            for (int i = 0; i < items.Length; i++) if (items[i] != null && items[i].Item != null && string.Equals(items[i].Item.ItemId, itemId)) return items[i];
            return null;
        }

        private static ProducerSummary FindProducer(ImmutableArray<ProducerSummary> producers, ProducerRef producer)
        {
            if (producer == null) return null;
            for (int i = 0; i < producers.Length; i++)
            {
                ProducerRef p = producers[i] == null ? null : producers[i].Producer;
                if (p != null && SameExecution(p.ExecutionId, producer.ExecutionId) && string.Equals(p.ProducerId, producer.ProducerId) && p.Source == producer.Source
                    && p.Generation == producer.Generation) return producers[i];
            }
            return null;
        }

        private static bool SameJobRef(JobRef a, JobRef b)
        {
            return SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.JobId, b.JobId) && string.Equals(a.TriggerId, b.TriggerId) && a.AcceptedRevision == b.AcceptedRevision;
        }

        private static bool SameReference(EvidenceReference a, EvidenceReference b)
        {
            return SameExecution(a.ExecutionId, b.ExecutionId) && string.Equals(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision && string.Equals(a.Generation, b.Generation)
                && a.Length == b.Length && string.Equals(a.Sha256, b.Sha256);
        }

        // [Constraint] execution ids differing only in ASCII case name one execution; item and job ids stay exact.
        private static bool SameExecution(string a, string b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                char left = a[i], right = b[i];
                if (left >= 'A' && left <= 'Z') left = (char)(left - 'A' + 'a');
                if (right >= 'A' && right <= 'Z') right = (char)(right - 'A' + 'a');
                if (left != right) return false;
            }
            return true;
        }

        private static T[] Append<T>(T[] values, T value)
        {
            T[] copy = new T[values.Length + 1];
            for (int i = 0; i < values.Length; i++) copy[i] = values[i];
            copy[values.Length] = value;
            return copy;
        }

        private static RetentionDecision Refuse(EvidenceRefusal why)
        {
            return new RetentionDecision(null, ImmutableArray<KeptInput>.Empty, why);
        }
    }
}
