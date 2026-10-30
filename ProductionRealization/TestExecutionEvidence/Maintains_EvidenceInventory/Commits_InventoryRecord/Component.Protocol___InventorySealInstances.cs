// ◆ Original obligation-instance order and single parent/source witnesses; no command registry or use ledger copy.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed partial class InventoryCommitter
    {
        private Outcome SealAssessedGap(InventorySealBasis basis, CancellationToken cancellation, long wanted,
            long otherHeld, out EvidenceGap gap, out long gapBytes, out bool end)
        {
            gap = null; gapBytes = 0; end = false;
            FrozenPolicyResolution policy = basis.Execution.Summary.Activation.Policy;
            int terms = policy == null || policy.Terms == null || policy.Terms.Obligations.IsDefault ? 0 : policy.Terms.Obligations.Length;
            long held = SealPlus(otherHeld, 4096 + 32L * (terms + 1L));
            if (terms == int.MaxValue || !SealFits(basis, held)) return Outcome.Unavailable;
            ImmutableArray<EvidenceObligation> expected = _obligations.Expected(policy);
            if (expected.IsDefault) return Outcome.Unavailable;
            long seen = 0;
            foreach (EvidenceObligation obligation in expected)
            {
                if (obligation == null) return Outcome.Unavailable;
                bool commands = obligation.Source == EvidenceSourceKind.BrowserDiagnostics ||
                    obligation.Source == EvidenceSourceKind.VerificationStills;
                if (!obligation.TriggerClass.HasValue)
                {
                    if (commands)
                        for (long i = 0; i < basis.CommandRows; i++)
                        {
                            CommandFact command; LifecycleFact unused; bool known;
                            Outcome outcome = SealHistoryRow(basis, cancellation, true, i, held, out command, out unused, out known);
                            if (outcome != Outcome.Done) return outcome;
                            if (!known || command == null) return Outcome.Unavailable;
                            bool? applies = _obligations.AppliesToInstance(obligation, command, null, policy);
                            if (!applies.HasValue) return Outcome.Unavailable;
                            if (!applies.Value) continue;
                            outcome = SelectSealInstance(basis, cancellation, obligation, command, null,
                                SealPlus(held, _readLimits.MaxDecodedRowBytes), wanted, ref seen, out gap, out gapBytes);
                            if (outcome != Outcome.Done || gap != null) return outcome;
                        }
                    else if (obligation.Source == EvidenceSourceKind.ResourceSeries || obligation.Source == EvidenceSourceKind.LifecycleObservations)
                    {
                        Outcome outcome = SelectSealInstance(basis, cancellation, obligation, null, null, held,
                            wanted, ref seen, out gap, out gapBytes);
                        if (outcome != Outcome.Done || gap != null) return outcome;
                    }
                    // BrowserFrames has no supported duty scope; FailureVideo is class-scoped only. Keep the
                    // original frozen terms but do not manufacture an instance the original rule never named.
                    continue;
                }
                // Classed diagnostics/stills disclose all unassociated triggers before associated-command
                // instances. Both passes retain original first qualifying trigger-context order.
                int passes = commands ? 2 : 1;
                for (int pass = 0; pass < passes; pass++)
                    for (long i = 0; i < SealSourceCount(basis); i++)
                    {
                        TriggerSourceView source; long sourceBytes;
                        Outcome outcome = SealTriggerSource(basis, cancellation, i, held, out source, out sourceBytes);
                        if (outcome != Outcome.Done) return outcome;
                        TriggerDecision trigger; long triggerHeld;
                        outcome = SealTrigger(basis, cancellation, source, SealPlus(held, sourceBytes), out trigger, out triggerHeld);
                        if (outcome != Outcome.Done) return outcome;
                        if (trigger.Trigger == null || trigger.Trigger.TriggerClass != obligation.TriggerClass.Value) continue;
                        bool first;
                        outcome = FirstSealTrigger(basis, cancellation, i, trigger, triggerHeld, out first);
                        if (outcome != Outcome.Done) return outcome;
                        if (!first) continue;
                        if (commands && (pass == 0) != (trigger.Trigger.Command == null)) continue;
                        CommandFact command = null;
                        if (commands && trigger.Trigger.Command != null)
                        {
                            outcome = SealCommand(basis, cancellation, trigger.Trigger.Command, triggerHeld, out command);
                            if (outcome != Outcome.Done) return outcome;
                            if (command == null) return Outcome.Unavailable;
                            bool? applies = _obligations.AppliesToInstance(obligation, command, source, policy);
                            if (!applies.HasValue) return Outcome.Unavailable;
                            if (!applies.Value) continue;
                            outcome = FirstSealCommandInstance(basis, cancellation, obligation, i,
                                trigger.Trigger.Command, SealPlus(triggerHeld, _readLimits.MaxDecodedRowBytes), out first);
                            if (outcome != Outcome.Done) return outcome;
                            if (!first) continue;
                            triggerHeld = SealPlus(triggerHeld, _readLimits.MaxDecodedRowBytes);
                        }
                        outcome = SelectSealInstance(basis, cancellation, obligation, command, trigger, triggerHeld,
                            wanted, ref seen, out gap, out gapBytes);
                        if (outcome != Outcome.Done || gap != null) return outcome;
                    }
            }
            end = true;
            return Late(basis.Request.Cut, cancellation);
        }

        private Outcome FirstSealCommandInstance(InventorySealBasis basis, CancellationToken cancellation,
            EvidenceObligation obligation, long ordinal, CommandReference command, long held, out bool first)
        {
            first = true;
            for (long i = 0; i < ordinal; i++)
            {
                TriggerSourceView source; long bytes;
                Outcome outcome = SealTriggerSource(basis, cancellation, i, held, out source, out bytes);
                if (outcome != Outcome.Done) return outcome;
                TriggerDecision trigger; long triggerHeld;
                outcome = SealTrigger(basis, cancellation, source, SealPlus(held, bytes), out trigger, out triggerHeld);
                if (outcome != Outcome.Done) return outcome;
                if (trigger.Trigger == null || trigger.Trigger.TriggerClass != obligation.TriggerClass ||
                    !InventoryCensusRules.SameCommand(command, trigger.Trigger.Command)) continue;
                bool original;
                outcome = FirstSealTrigger(basis, cancellation, i, trigger, triggerHeld, out original);
                if (outcome != Outcome.Done) return outcome;
                if (!original) continue;
                CommandFact fact;
                outcome = SealCommand(basis, cancellation, command, triggerHeld, out fact);
                if (outcome != Outcome.Done) return outcome;
                if (fact == null) return Outcome.Unavailable;
                bool? applies = _obligations.AppliesToInstance(obligation, fact, source, basis.Execution.Summary.Activation.Policy);
                if (!applies.HasValue) return Outcome.Unavailable;
                if (applies.Value) { first = false; return Outcome.Done; }
            }
            return Outcome.Done;
        }

        private Outcome SelectSealInstance(InventorySealBasis basis, CancellationToken cancellation,
            EvidenceObligation obligation, CommandFact command, TriggerDecision trigger, long held,
            long wanted, ref long seen, out EvidenceGap gap, out long gapBytes)
        {
            gap = null; gapBytes = 0;
            if (!SealFits(basis, SealPlus(held, 4096))) return Outcome.Unavailable;
            bool? still = null, life = null, resource = null;
            EvidenceReference stillParent = null; ItemUse stillUse = null;
            LifecycleFact lifecycle = null; ProducerSummary producer = null;
            Outcome outcome = Outcome.Done;
            if (obligation.Source == EvidenceSourceKind.VerificationStills && command != null)
                outcome = SealStillWitness(basis, cancellation, command.Admission.Reference, obligation.TriggerClass,
                    held, out still, out stillParent, out stillUse, out gapBytes);
            else if (obligation.Source == EvidenceSourceKind.LifecycleObservations)
                outcome = SealLifecycleWitness(basis, cancellation, trigger == null ? null : trigger.Trigger,
                    held, out life, out lifecycle, out gapBytes);
            else if (obligation.Source == EvidenceSourceKind.ResourceSeries)
                outcome = SealResourceWitness(basis, cancellation, held, out resource, out producer, out gapBytes);
            if (outcome != Outcome.Done) return outcome;
            held = SealPlus(held, SealPlus(4096, gapBytes));
            if (!SealFits(basis, held)) return Outcome.Unavailable;
            SampleSeriesReference series = basis.Inventory.Census.Series == null ? null : new SampleSeriesReference(
                basis.Inventory.Census.Samples, basis.Inventory.Census.Series.Digest, basis.Inventory.Census.Series.Revision);
            ObligationInstanceDecision decision = _obligations.Assess(new ObligationInstanceView(
                WritePin(basis.Binding, basis.Inventory), basis.Execution.Pin, obligation, command, trigger, true,
                still, stillParent, stillUse, life, lifecycle, resource, producer, series), basis.Execution.Summary.Activation.Policy);
            if (decision == null || !decision.Established) return Outcome.Unavailable;
            if (decision.Gap == null) return Late(basis.Request.Cut, cancellation);
            if (seen == wanted) { gap = decision.Gap; gapBytes = SealPlus(512, InventoryDeltaMemory.Gap(gap));
                return Late(basis.Request.Cut, cancellation); }
            if (seen == long.MaxValue) return Outcome.Unavailable;
            seen++;
            return Outcome.Done;
        }

        private Outcome SealStillWitness(InventorySealBasis basis, CancellationToken cancellation,
            CommandReference command, TriggerClass? triggerClass, long held, out bool? present,
            out EvidenceReference parent, out ItemUse use, out long bytes)
        {
            present = null; parent = null; use = null; bytes = 0;
            bool unknown = false;
            for (long i = 0; i < basis.Inventory.Census.Items.Value; i++)
            {
                InventoryCensusRead item;
                Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForItems(), i, held, out item);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    if (item.Row == null || item.Row.Item == null || item.Row.UseFacts == null) return Outcome.Unavailable;
                    CloseCensus(item.Ticket);
                    InventoryUseCensus uses = item.Row.UseFacts;
                    unknown |= uses.LegacyMissing || uses.UnknownMember;
                    if (!uses.AdmittedStill) continue;
                    for (long ordinal = 0; ordinal < uses.NextOrdinal; ordinal++)
                    {
                        InventoryCensusRead row;
                        outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForItemUses(item.Row.Item.Item), ordinal,
                            SealPlus(held, item.HeldBytes), out row);
                        try
                        {
                            if (outcome != Outcome.Done) return outcome;
                            if (row.Row == null) return Outcome.Unavailable;
                            ItemUse candidate = row.Row.Use;
                            if (candidate == null || candidate.Role != ItemRole.AdmittedStill || candidate.TriggerClass != triggerClass ||
                                !InventoryCensusRules.SameCommand(candidate.Command, command)) continue;
                            present = true; parent = item.Row.Item.Item; use = candidate;
                            bytes = SealPlus(item.Row.RetainedBytes, row.Row.RetainedBytes);
                            return Outcome.Done;
                        }
                        finally { CloseCensus(row.Ticket); }
                    }
                }
                finally { CloseCensus(item.Ticket); }
            }
            present = unknown ? (bool?)null : false;
            return Outcome.Done;
        }

        private Outcome SealLifecycleWitness(InventorySealBasis basis, CancellationToken cancellation,
            TriggerFact trigger, long held, out bool? present, out LifecycleFact witness, out long bytes)
        {
            present = false; witness = null; bytes = 0;
            if (trigger != null && trigger.Source != null && trigger.Source.Kind == TriggerSourceKind.Lifecycle) return Outcome.Done;
            if (trigger != null && trigger.Command == null) return Outcome.Done;
            for (long i = 0; i < basis.LifecycleRows; i++)
            {
                CommandFact unused; bool known;
                Outcome outcome = SealHistoryRow(basis, cancellation, false, i, held, out unused, out witness, out known);
                if (outcome != Outcome.Done) return outcome;
                if (!known || witness == null) return Outcome.Unavailable;
                if (trigger != null && !InventoryCensusRules.SameCommand(trigger.Command, witness.Command)) continue;
                present = true; bytes = _readLimits.MaxDecodedRowBytes; return Outcome.Done;
            }
            witness = null;
            return Outcome.Done;
        }

        private Outcome SealResourceWitness(InventorySealBasis basis, CancellationToken cancellation, long held,
            out bool? present, out ProducerSummary producer, out long bytes)
        {
            present = false; producer = null; bytes = 0;
            for (long i = 0; i < basis.Inventory.Census.Producers.Value; i++)
            {
                InventoryCensusRead read;
                Outcome outcome = SealRow(basis, cancellation, EvidenceReadSelection.ForProducers(), i, held, out read);
                try
                {
                    if (outcome != Outcome.Done) return outcome;
                    if (read.Row == null || read.Row.Producer == null || read.Row.Producer.Producer == null) return Outcome.Unavailable;
                    if (read.Row.Producer.Producer.Source != EvidenceSourceKind.ResourceSeries) continue;
                    present = true; producer = read.Row.Producer; bytes = read.Row.RetainedBytes; return Outcome.Done;
                }
                finally { CloseCensus(read.Ticket); }
            }
            return Outcome.Done;
        }
    }
}
