// ◆ Pure single-source/instance evidence decisions and bounded coverage reductions.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] Identity tokens are persisted vocabulary: trigger(execution,"trigger",kind,id),
    //   footage(trigger,"footage"), coverage(trigger,"coverage"), expected-record-missing(execution,item),
    //   source-never-started(execution,"ResourceSeries"), series-unavailable(execution,"ResourceSeries"),
    //   diagnostics/still(execution,AdmissionId,class|"run"), unassociated(execution,kind,"command-unestablished",
    //   class,TriggerId), lifecycle(execution,"run") or(execution,class,TriggerId), cleanup(execution,"TemporaryFrames").
    //   Execution components alone fold ASCII. No other key or raw field is normalized.
    internal sealed class ObligationRules : IObligationRules
    {
        public ImmutableArray<EvidenceObligation> Expected(FrozenPolicyResolution policy)
        {
            PolicyTerms terms = TermsOf(policy);
            int count = 1;
            if (terms != null)
                for (int i = 0; i < terms.Obligations.Length; i++) if (First(terms.Obligations, i)) count++;
            var result = new EvidenceObligation[count];
            result[0] = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
            int at = 1;
            if (terms != null)
                for (int i = 0; i < terms.Obligations.Length; i++) if (First(terms.Obligations, i)) result[at++] = terms.Obligations[i];
            return ImmutableArray.Create(result);
        }

        public TriggerDecision Trigger(TriggerSourceView source, TriggerRelations relations, FrozenPolicyResolution policy)
        {
            if (!SourceValid(source)) return TriggerResult(source, false, null, null);
            TriggerClass? cls = ClassOf(source);
            PolicyTerms terms = TermsOf(policy);
            if (!cls.HasValue || terms == null || !Names(terms, cls.Value)) return TriggerResult(source, true, null, null);
            if (relations == null || !relations.Complete || relations.Jobs.IsDefault ||
                !Same(source.Inventory, relations.Inventory) || !Same(source.History, relations.History)) return TriggerResult(source, false, null, null);
            for (int i = 0; i < relations.Jobs.Length; i++)
            {
                if (!JobValid(relations.Jobs[i], source.Inventory.Binding)) return TriggerResult(source, false, null, null);
                for (int j = 0; j < i; j++) if (SameJob(relations.Jobs[i], relations.Jobs[j])) return TriggerResult(source, false, null, null);
            }
            EvidenceRequirement? requirement = FootageRequirement(terms, cls.Value);
            CoverageFold fold = relations.Coverage;
            if (requirement.HasValue && relations.Jobs.Length != 0 &&
                (fold == null || !fold.Complete || !Same(fold.Inventory, source.Inventory) || fold.Jobs != relations.Jobs.Length ||
                    !fold.Verified.HasValue || !fold.Adequate.HasValue)) return TriggerResult(source, false, null, null);
            string id = TriggerId(source.Inventory.Binding.ExecutionId, source.Source, SourceId(source));
            bool verified = relations.Jobs.Length != 0 && fold != null && fold.Verified == true;
            string footage = requirement.HasValue && !verified ? Id(id, "footage") : null;
            EvidenceGap coverage = null;
            if (requirement.HasValue && verified && fold.Adequate != true)
            {
                if (fold.Best == null || !fold.Unestablished.HasValue || !fold.Reported.HasValue || !fold.Recorded.HasValue)
                    return TriggerResult(source, false, null, null);
                string diagnostics = "unestablished=" + Number(fold.Unestablished.Value) + ";reported-loss=" + Number(fold.Reported.Value) + ";recorded-missing=" + Number(fold.Recorded.Value);
                coverage = new EvidenceGap(Id(id, "coverage"), new EvidenceObligation(EvidenceSourceKind.FailureVideo, requirement.Value, cls),
                    requirement.Value, GapKind.CaptureMissing, StateName(fold.Best.State), fold.Best.From, fold.Best.To, diagnostics);
            }
            var trigger = new TriggerFact(id, cls.Value, new TriggerSource(source.Source, SourceId(source)), SourceCommand(source),
                SourceTime(source), source.Source == TriggerSourceKind.Command ? (ContinuationKind?)source.Command.Continuation : null,
                TerminalBasis(source.Terminal, cls.Value, source.Source, SourceId(source)), requirement, relations.Jobs, footage, coverage == null ? null : coverage.GapId);
            return TriggerResult(source, true, trigger, coverage);
        }

        public bool? RelatesJob(TriggerSourceView source, JobSummary candidate, LifecycleFact candidateContext)
        {
            if (!SourceValid(source) || candidate == null || !JobValid(candidate.Job, source.Inventory.Binding)) return null;
            string target = candidate.Job.TriggerId;
            if (Text(target, TriggerId(source.Inventory.Binding.ExecutionId, source.Source, SourceId(source)))) return true;
            CommandReference command = SourceCommand(source);
            if (source.Source == TriggerSourceKind.Lifecycle && command != null &&
                Text(target, TriggerId(source.Inventory.Binding.ExecutionId, TriggerSourceKind.Command, command.AdmissionId))) return true;
            return source.Source == TriggerSourceKind.Command && candidateContext != null && SameCommand(command, candidateContext.Command) &&
                Text(target, TriggerId(source.Inventory.Binding.ExecutionId, TriggerSourceKind.Lifecycle, candidateContext.Identity));
        }

        public bool? AppliesToInstance(EvidenceObligation obligation, CommandFact candidate, TriggerSourceView candidateTrigger, FrozenPolicyResolution policy)
        {
            if (obligation == null || candidate == null || candidate.Admission == null || candidate.Admission.Reference == null) return null;
            if (obligation.Source != EvidenceSourceKind.BrowserDiagnostics && obligation.Source != EvidenceSourceKind.VerificationStills) return false;
            if (obligation.TriggerClass.HasValue)
            {
                if (!SourceValid(candidateTrigger)) return null;
                PolicyTerms terms = TermsOf(policy);
                TriggerClass? cls = ClassOf(candidateTrigger);
                if (terms == null || !cls.HasValue || !Names(terms, cls.Value) || cls != obligation.TriggerClass) return false;
                if (!SameCommand(candidate.Admission.Reference, SourceCommand(candidateTrigger))) return false;
            }
            else if (candidateTrigger != null) return null;
            if (obligation.Source == EvidenceSourceKind.VerificationStills && !IsVerification(candidate.Admission.Meaning)) return false;
            CommandObservations retained = Retained(candidate);
            return !(obligation.Source == EvidenceSourceKind.BrowserDiagnostics && retained != null && retained.DiagnosticsCollection == DiagnosticsCollection.NotApplicable);
        }

        public ObligationInstanceDecision Assess(ObligationInstanceView view, FrozenPolicyResolution policy)
        {
            if (view == null || !view.Complete || !Pins(view.Inventory, view.History) || view.Obligation == null)
                return Instance(false, null);
            EvidenceObligation o = view.Obligation;
            string execution = Lower(view.Inventory.Binding.ExecutionId);
            TriggerFact trigger = null;
            if (o.TriggerClass.HasValue)
            {
                if (view.Trigger == null || !view.Trigger.Established || !Same(view.Inventory, view.Trigger.Inventory) || !Same(view.History, view.Trigger.History))
                    return Instance(false, null);
                trigger = view.Trigger.Trigger;
                if (trigger == null || trigger.TriggerClass != o.TriggerClass.Value) return Instance(true, null);
            }
            if (o.Source == EvidenceSourceKind.ResourceSeries)
            {
                if (o.TriggerClass.HasValue) return Instance(true, null);
                if (!view.ResourceProducerPresent.HasValue) return Instance(false, null);
                if (view.ResourceProducerPresent == true && (view.ResourceProducer == null || view.ResourceProducer.Producer == null ||
                    view.ResourceProducer.Producer.Source != EvidenceSourceKind.ResourceSeries || !Execution(view.ResourceProducer.Producer.ExecutionId, view.Inventory.Binding.ExecutionId)))
                    return Instance(false, null);
                bool present = view.ResourceProducerPresent == true && view.Series != null && view.Series.Count > 0;
                return Instance(true, present ? null : Derived(Id(execution, "source-never-started", "ResourceSeries"), o, GapKind.SourceNeverStarted, null, null));
            }
            if (o.Source == EvidenceSourceKind.BrowserDiagnostics || o.Source == EvidenceSourceKind.VerificationStills)
            {
                string token = o.Source == EvidenceSourceKind.BrowserDiagnostics ? "diagnostics" : "still";
                if (trigger != null && trigger.Command == null)
                    return Instance(true, new EvidenceGap(Id(execution, token, "command-unestablished", ClassName(trigger.TriggerClass), trigger.TriggerId), o,
                        o.Requirement, GapKind.CaptureMissing, "CommandAssociationUnestablished", trigger.Observed, null, "trigger=" + trigger.TriggerId));
                CommandFact command = view.Command;
                if (command == null || command.Admission == null || !CommandValid(command.Admission.Reference, view.Inventory.Binding) ||
                    trigger != null && !SameCommand(trigger.Command, command.Admission.Reference)) return Instance(false, null);
                if (o.Source == EvidenceSourceKind.VerificationStills && !IsVerification(command.Admission.Meaning)) return Instance(true, null);
                CommandObservations retained = Retained(command);
                if (o.Source == EvidenceSourceKind.BrowserDiagnostics)
                {
                    if (retained != null && (retained.DiagnosticsCollection == DiagnosticsCollection.Observed || retained.DiagnosticsCollection == DiagnosticsCollection.NotApplicable)) return Instance(true, null);
                    return Instance(true, Derived(Id(execution, token, command.Admission.Reference.AdmissionId, Scope(o)), o, GapKind.CaptureMissing,
                        retained == null ? "NoResult" : CollectionName(retained.DiagnosticsCollection), retained == null ? null : retained.Observed));
                }
                if (!view.StillPresent.HasValue) return Instance(false, null);
                if (view.StillPresent == true)
                {
                    if (view.StillParent == null || !Execution(view.StillParent.ExecutionId, view.Inventory.Binding.ExecutionId) || view.StillUse == null ||
                        view.StillUse.Role != ItemRole.AdmittedStill || !SameCommand(view.StillUse.Command, command.Admission.Reference) || view.StillUse.TriggerClass != o.TriggerClass)
                        return Instance(false, null);
                    return Instance(true, null);
                }
                return Instance(true, Derived(Id(execution, token, command.Admission.Reference.AdmissionId, Scope(o)), o, GapKind.CaptureMissing, null, null));
            }
            if (o.Source == EvidenceSourceKind.LifecycleObservations)
            {
                if (trigger != null && trigger.Source != null && trigger.Source.Kind == TriggerSourceKind.Lifecycle) return Instance(true, null);
                if (!view.LifecyclePresent.HasValue) return Instance(false, null);
                if (view.LifecyclePresent == true)
                {
                    if (view.Lifecycle == null || trigger != null && !SameCommand(view.Lifecycle.Command, trigger.Command)) return Instance(false, null);
                    return Instance(true, null);
                }
                string id = trigger == null ? Id(execution, "lifecycle", "run") : Id(execution, "lifecycle", ClassName(trigger.TriggerClass), trigger.TriggerId);
                return Instance(true, Derived(id, o, GapKind.CaptureMissing, null, trigger == null ? null : trigger.Observed));
            }
            if (o.Source == EvidenceSourceKind.FailureVideo)
            {
                if (trigger == null || !trigger.Requirement.HasValue) return Instance(true, null);
                if (trigger.FootageGapId != null) return Instance(true, new EvidenceGap(trigger.FootageGapId, o, trigger.Requirement.Value,
                    GapKind.CaptureMissing, null, trigger.Observed, null, null));
                return Instance(true, view.Trigger.CoverageGap);
            }
            return Instance(false, null);
        }

        public CoverageJobAssessment AssessJobCoverage(JobCoverageView view)
        {
            if (view == null || !view.Complete || !Pin(view.Inventory) || view.Job == null || !JobValid(view.Job.Job, view.Inventory.Binding))
                return JobCoverage(view == null ? null : view.Inventory, false, null, null, null, null, null, null);
            JobSummary job = view.Job;
            bool verified = job.Disposition == JobDisposition.Completed && job.VerifiedOutput != null;
            if (!verified) return JobCoverage(view.Inventory, true, false, false, 0, 0, 0, null);
            if (!Execution(job.VerifiedOutput.ExecutionId, view.Inventory.Binding.ExecutionId) || !view.ProducerPresent.HasValue ||
                view.ProducerPresent == true && (view.Producer == null || !SameProducer(view.Producer.Producer, job.Producer)) ||
                view.ProducerPresent == false && view.Producer != null || view.FinalReports.IsDefault || view.FinalReports.Length != 4)
                return JobCoverage(view.Inventory, false, null, null, null, null, null, null);
            string[] keys = job.Producer == null ? null : FrameLossIds(job.Producer);
            for (int i = 0; i < 4; i++)
                if (view.FinalReports[i] != null && (keys == null || !Text(view.FinalReports[i].GapId, keys[i])))
                    return JobCoverage(view.Inventory, false, null, null, null, null, null, null);
            bool live = view.ProducerPresent == true && view.Producer.Standing == ProducerStanding.Retired && view.Producer.RetiredBy == GrantPurpose.Live;
            CoverageJobAssessment assessed = JobCoverage(view.Inventory, true, true, true, 0, 0, 0, null);
            try
            {
                if (job.Windows.IsDefaultOrEmpty) assessed = Cause(assessed, CoverageState.Unestablished, job.Job.JobId, null, "windows", null, null);
                else foreach (JobWindow window in job.Windows)
                {
                    if (window == null)
                    { assessed = Cause(assessed, CoverageState.Unestablished, job.Job.JobId, null, "window", null, null); continue; }
                    if (!live) assessed = Cause(assessed, CoverageState.Unestablished, job.Job.JobId, window.WindowId, "producer", window.From, window.To);
                    if (window.Missing.IsDefault) assessed = Cause(assessed, CoverageState.Unestablished, job.Job.JobId, window.WindowId, "missing", window.From, window.To);
                    else foreach (EvidenceGap missing in window.Missing)
                    {
                        bool known = missing != null && missing.From != null && missing.To != null && missing.From.SourceKnown && missing.To.SourceKnown;
                        assessed = Cause(assessed, known ? CoverageState.RecordedMissing : CoverageState.Unestablished, job.Job.JobId,
                            window.WindowId, missing == null ? "missing" : missing.GapId, known ? missing.From : window.From, known ? missing.To : window.To);
                    }
                    foreach (EvidenceGap report in view.FinalReports)
                    {
                        if (report == null) continue;
                        CoverageState? state = Relevance(report, window);
                        if (!state.HasValue) continue;
                        assessed = Cause(assessed, state.Value, job.Job.JobId, window.WindowId, report.GapId,
                            state == CoverageState.ReportedLoss ? report.From : window.From, state == CoverageState.ReportedLoss ? report.To : window.To);
                    }
                }
            }
            catch (OverflowException) { return JobCoverage(view.Inventory, false, true, null, null, null, null, assessed.Best); }
            return assessed;
        }

        public CoverageFold CombineCoverage(CoverageFold current, CoverageJobAssessment next)
        {
            InventoryReadPin inventory = current == null ? next == null ? null : next.Inventory : current.Inventory;
            if (next == null || !Pin(inventory) || current != null && !Same(current.Inventory, next.Inventory))
                return new CoverageFold(inventory, false, null, null, null, null, null, null, null);
            long? jobs = Sum(current == null ? (long?)0 : current.Jobs, next.Complete ? (long?)1 : null);
            long? u = Sum(current == null ? (long?)0 : current.Unestablished, next.Unestablished);
            long? r = Sum(current == null ? (long?)0 : current.Reported, next.Reported);
            long? m = Sum(current == null ? (long?)0 : current.Recorded, next.Recorded);
            CoverageCause best = current == null ? null : current.Best;
            if (next.Best != null && (best == null || Precedes(next.Best, best))) best = next.Best;
            return new CoverageFold(inventory, (current == null || current.Complete) && next.Complete && jobs.HasValue && u.HasValue && r.HasValue && m.HasValue,
                jobs, Any(current == null ? (bool?)false : current.Verified, next.Verified), Any(current == null ? (bool?)false : current.Adequate, next.Adequate), u, r, m, best);
        }

        public HandoffDecision HandoffWork(HandoffCensus view, string terminalIdentity, bool temporaryFramesRemoved)
        {
            if (view == null || !view.Complete || !Pins(view.Inventory, view.History) || !view.AllProducersRetired.HasValue ||
                !view.JobCount.HasValue || view.JobCount < 0 || view.JobCount > int.MaxValue)
                return new HandoffDecision(false, null, null, HandoffOwedReason.None);
            if (string.IsNullOrEmpty(terminalIdentity)) return new HandoffDecision(true, null, null, HandoffOwedReason.TerminalNotDurable);
            if (view.AllProducersRetired != true) return new HandoffDecision(true, null, null, HandoffOwedReason.ProducersNotRetired);
            CleanupDuty duty = temporaryFramesRemoved ? null : new CleanupDuty(Id(Lower(view.Inventory.Binding.ExecutionId), "cleanup", "TemporaryFrames"), CleanupKind.TemporaryFrames, null, null, false);
            return new HandoffDecision(true, new Handoff(terminalIdentity, (int)view.JobCount.Value, 0, 0), duty, HandoffOwedReason.None);
        }

        public SealEntryDecision SealEntry(SealEntryView view)
        {
            if (view == null || !view.Complete || !Pin(view.Inventory) || view.Item == null || view.Item.Item == null ||
                !Execution(view.Item.Item.ExecutionId, view.Inventory.Binding.ExecutionId)) return EntryNotReady(SealNotReadyReason.SourceUnread);
            ItemSummary item = view.Item;
            if (!item.DeletionEstablished && (view.Payload == null || !SameItem(view.Payload.Item, item.Item))) return EntryNotReady(SealNotReadyReason.PayloadUnverified);
            PayloadAssessment assessment = item.DeletionEstablished ? PayloadAssessment.Retired : view.Payload.Assessment;
            if (assessment == PayloadAssessment.Unreadable) return EntryNotReady(SealNotReadyReason.PayloadUnverified);
            if (assessment != PayloadAssessment.Present && assessment != PayloadAssessment.Retired && assessment != PayloadAssessment.ConfirmedAbsent && assessment != PayloadAssessment.ConfirmedMismatch)
                return EntryNotReady(SealNotReadyReason.PayloadUnverified);
            SealedPayload payload = assessment == PayloadAssessment.Present ? SealedPayload.Present :
                assessment == PayloadAssessment.Retired || assessment == PayloadAssessment.ConfirmedAbsent && item.RetirementMarked ? SealedPayload.Retired : SealedPayload.Unavailable;
            bool copy = true;
            if (view.HasAnyUse == true && view.AllUsesVideoInput == true)
            {
                if (!view.AnyNonterminalPin.HasValue || !view.HasCompletedContainingVerifiedOutput.HasValue) return EntryNotReady(SealNotReadyReason.SourceUnread);
                copy = view.AnyNonterminalPin == true || view.HasCompletedContainingVerifiedOutput != true;
            }
            else if (!view.HasAnyUse.HasValue || view.HasAnyUse == true && !view.AllUsesVideoInput.HasValue)
                copy = true;
            EvidenceGap defect = null;
            if (payload == SealedPayload.Unavailable)
            {
                if (!view.AnyRequiredUse.HasValue) return EntryNotReady(SealNotReadyReason.SourceUnread);
                EvidenceRequirement requirement = view.AnyRequiredUse == true ? EvidenceRequirement.Required : EvidenceRequirement.Optional;
                var obligation = new EvidenceObligation(item.Producer == null ? EvidenceSourceKind.BrowserFrames : item.Producer.Source, requirement, null);
                defect = new EvidenceGap(Id(Lower(view.Inventory.Binding.ExecutionId), "expected-record-missing", item.Item.ItemId), obligation, requirement,
                    GapKind.ExpectedRecordMissing, AssessmentName(assessment), item.Occurrence == null ? null : item.Occurrence.Captured, null, null);
            }
            return new SealEntryDecision(new ManifestEntry(item.Item, item.Producer, item.Occurrence, item.UseSummary, payload, copy), defect, ImmutableArray<SealNotReadyReason>.Empty);
        }

        public SealDecision SealReadiness(SealCensus view, SealedExecution execution, FrozenPolicyResolution policy)
        {
            if (view == null || !view.Complete || !Pins(view.Inventory, view.History) || execution == null ||
                execution.Storage != SealedExecutionStorage.PinnedHistory || !Same(execution.Pin, view.History) || execution.Summary == null ||
                execution.Summary.Activation == null || execution.Summary.Activation.Settings == null ||
                !SameBinding(execution.Summary.Activation.Binding, view.Inventory.Binding) || view.Counts == null)
                return SealNotReady(SealNotReadyReason.SourceUnread);
            if (!view.AllJobsTerminal.HasValue || !view.AllProducersRetired.HasValue) return SealNotReady(SealNotReadyReason.SourceUnread);
            int count = (view.Handoff == null ? 1 : 0) + (view.AllJobsTerminal == false ? 1 : 0) + (view.AllProducersRetired == false ? 1 : 0);
            if (count != 0)
            {
                var reasons = new SealNotReadyReason[count]; int at = 0;
                if (view.Handoff == null) reasons[at++] = SealNotReadyReason.HandoffNotBound;
                if (view.AllJobsTerminal == false) reasons[at++] = SealNotReadyReason.JobsNotTerminal;
                if (view.AllProducersRetired == false) reasons[at++] = SealNotReadyReason.ProducersNotRetired;
                return new SealDecision(null, ImmutableArray.Create(reasons), null);
            }
            if (view.Series != null && view.SeriesAssessment == SeriesAssessment.Unreadable) return SealNotReady(SealNotReadyReason.SourceUnread);
            if (view.AllAcceptedPayloadsQualified != true) return SealNotReady(SealNotReadyReason.PayloadUnverified);
            if (view.AllObligationInstancesAssessed != true || !view.AnyRequiredGap.HasValue) return SealNotReady(SealNotReadyReason.SourceUnread);
            EvidenceGap gap = null;
            if (view.Series != null && (view.SeriesAssessment == SeriesAssessment.ConfirmedAbsent || view.SeriesAssessment == SeriesAssessment.ConfirmedMismatch))
            {
                var baseline = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
                gap = new EvidenceGap(Id(Lower(view.Inventory.Binding.ExecutionId), "series-unavailable", "ResourceSeries"), baseline, EvidenceRequirement.Required,
                    GapKind.ExpectedRecordMissing, view.SeriesAssessment == SeriesAssessment.ConfirmedAbsent ? "ConfirmedAbsent" : "ConfirmedMismatch", null, null, null);
            }
            return new SealDecision(view.AnyRequiredGap == true || gap != null ? Completeness.Incomplete : Completeness.Complete, ImmutableArray<SealNotReadyReason>.Empty, gap);
        }

        private static TriggerDecision TriggerResult(TriggerSourceView source, bool established, TriggerFact trigger, EvidenceGap coverage)
        { return new TriggerDecision(source == null ? null : source.Inventory, source == null ? null : source.History, established, trigger, coverage); }
        private static ObligationInstanceDecision Instance(bool established, EvidenceGap gap) { return new ObligationInstanceDecision(established, gap); }
        private static CoverageJobAssessment JobCoverage(InventoryReadPin pin, bool complete, bool? verified, bool? adequate, long? u, long? r, long? m, CoverageCause best)
        { return new CoverageJobAssessment(pin, complete, verified, adequate, u, r, m, best); }
        private static SealEntryDecision EntryNotReady(SealNotReadyReason reason) { return new SealEntryDecision(null, null, ImmutableArray.Create(reason)); }
        private static SealDecision SealNotReady(SealNotReadyReason reason) { return new SealDecision(null, ImmutableArray.Create(reason), null); }
        private static string Number(long n) { return n.ToString(CultureInfo.InvariantCulture); }
        private static bool? Any(bool? a, bool? b) { return a == true || b == true ? true : a.HasValue && b.HasValue ? (bool?)false : null; }
        private static long? Sum(long? a, long? b)
        { if (!a.HasValue || !b.HasValue) return null; try { return checked(a.Value + b.Value); } catch (OverflowException) { return null; } }
        private static bool Text(string a, string b) { return string.Equals(a, b, StringComparison.Ordinal); }
        private static bool Execution(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            { char x = a[i], y = b[i]; if (x >= 'A' && x <= 'Z') x = (char)(x + 32); if (y >= 'A' && y <= 'Z') y = (char)(y + 32); if (x != y) return false; }
            return true;
        }
        private static bool Binding(ExecutionBinding b)
        { return b != null && b.Root != null && !string.IsNullOrEmpty(b.Root.Identity) && !string.IsNullOrEmpty(b.ExecutionId) && !string.IsNullOrEmpty(b.ActivationId); }
        private static bool SameBinding(ExecutionBinding a, ExecutionBinding b)
        { return Binding(a) && Binding(b) && Text(a.Root.Identity, b.Root.Identity) && Execution(a.ExecutionId, b.ExecutionId) && Text(a.ActivationId, b.ActivationId); }
        private static bool Pin(InventoryReadPin p)
        { return p != null && Binding(p.Binding) && p.Revision >= 0 && p.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(p.TailDigest); }
        private static bool Pin(ExecutionHistoryPin p)
        { return p != null && Binding(p.Binding) && p.Revision >= 0 && p.CommittedEndOffset >= 0 && !string.IsNullOrEmpty(p.TailDigest); }
        private static bool Pins(InventoryReadPin a, ExecutionHistoryPin b) { return Pin(a) && Pin(b) && SameBinding(a.Binding, b.Binding); }
        private static bool Same(InventoryReadPin a, InventoryReadPin b)
        { return Pin(a) && Pin(b) && SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && Text(a.TailDigest, b.TailDigest); }
        private static bool Same(ExecutionHistoryPin a, ExecutionHistoryPin b)
        { return Pin(a) && Pin(b) && SameBinding(a.Binding, b.Binding) && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && Text(a.TailDigest, b.TailDigest); }
        private static bool CommandValid(CommandReference c, ExecutionBinding b)
        { return c != null && Binding(b) && Execution(c.ExecutionId, b.ExecutionId) && c.AdmissionId != null && c.Sequence >= 0; }
        private static bool SameCommand(CommandReference a, CommandReference b)
        { return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) && Text(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence; }
        private static bool JobValid(JobRef j, ExecutionBinding b)
        { return j != null && Binding(b) && Execution(j.ExecutionId, b.ExecutionId) && j.JobId != null && j.AcceptedRevision >= 0; }
        private static bool SameJob(JobRef a, JobRef b)
        { return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) && Text(a.JobId, b.JobId) && Text(a.TriggerId, b.TriggerId) && a.AcceptedRevision == b.AcceptedRevision; }
        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        { return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) && Text(a.ItemId, b.ItemId) && a.InventoryRevision == b.InventoryRevision && Text(a.Generation, b.Generation) && a.Length == b.Length && Text(a.Sha256, b.Sha256); }
        private static bool SameProducer(ProducerRef a, ProducerRef b)
        { return a != null && b != null && Execution(a.ExecutionId, b.ExecutionId) && Text(a.ProducerId, b.ProducerId) && a.Source == b.Source && a.Generation == b.Generation; }

        private static bool SourceValid(TriggerSourceView s)
        {
            if (s == null || !s.Complete || !Pins(s.Inventory, s.History) || s.Settings == null) return false;
            int arms = (s.Command == null ? 0 : 1) + (s.Lifecycle == null ? 0 : 1) + (s.Gap == null ? 0 : 1) + (s.Job == null ? 0 : 1);
            if (arms != 1) return false;
            switch (s.Source)
            {
                case TriggerSourceKind.Command: return s.Command != null && s.Command.Admission != null && CommandValid(s.Command.Admission.Reference, s.Inventory.Binding);
                case TriggerSourceKind.Lifecycle: return s.Lifecycle != null && s.Lifecycle.Identity != null && (s.Lifecycle.Command == null || CommandValid(s.Lifecycle.Command, s.Inventory.Binding));
                case TriggerSourceKind.EvidenceGap: return s.Gap != null && s.Gap.GapId != null;
                case TriggerSourceKind.VideoJob: return s.Job != null && JobValid(s.Job.Job, s.Inventory.Binding);
                default: return false;
            }
        }
        private static string SourceId(TriggerSourceView s)
        { return s.Source == TriggerSourceKind.Command ? s.Command.Admission.Reference.AdmissionId : s.Source == TriggerSourceKind.Lifecycle ? s.Lifecycle.Identity : s.Source == TriggerSourceKind.EvidenceGap ? s.Gap.GapId : s.Job.Job.JobId; }
        private static CommandReference SourceCommand(TriggerSourceView s)
        { return s.Source == TriggerSourceKind.Command ? s.Command.Admission.Reference : s.Source == TriggerSourceKind.Lifecycle ? s.Lifecycle.Command : null; }
        private static ObservationTime SourceTime(TriggerSourceView s)
        { return s.Source == TriggerSourceKind.Command ? s.Command.Result == null || s.Command.Result.Observations == null ? null : s.Command.Result.Observations.Observed : s.Source == TriggerSourceKind.Lifecycle ? s.Lifecycle.Observed : s.Source == TriggerSourceKind.EvidenceGap ? s.Gap.From : s.Job.Failure == null ? null : s.Job.Failure.Observed; }
        private static TriggerClass? ClassOf(TriggerSourceView s)
        {
            if (s.Source == TriggerSourceKind.Command) return CommandClass(s.Command, s.Settings);
            if (s.Source == TriggerSourceKind.Lifecycle) return LifecycleClass(s.Lifecycle);
            if (s.Source == TriggerSourceKind.EvidenceGap) return IsDegradation(s.Gap.Kind) ? (TriggerClass?)TriggerClass.EvidenceDegradation : null;
            return s.Job.Disposition == JobDisposition.Irrecoverable ? (TriggerClass?)TriggerClass.EvidenceDegradation : null;
        }
        private static TriggerClass? CommandClass(CommandFact c, LifecycleSettings settings)
        {
            if (c == null || c.Stage != CommandStage.Completed || c.Admission == null || c.Admission.Reference == null || c.Result == null) return null;
            bool failed = c.Result.Kind == ObjectiveResultKind.Failed || c.Result.Kind == ObjectiveResultKind.WaitExpired && c.Admission.Classification != EffectiveClassification.Neutral;
            if (!failed) return null;
            if (c.Admission.Classification != EffectiveClassification.ContinuationPermitted) return TriggerClass.BlockingFailure;
            return settings == null ? null : (TriggerClass?)(c.SoftFailureCount > settings.SoftFailureMaximum ? TriggerClass.ContinuationThreshold : TriggerClass.ContinuedFailure);
        }
        private static TriggerClass? LifecycleClass(LifecycleFact e)
        {
            if (e.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            if (e.Kind != LifecycleFactKind.BoundaryObservation || e.Observation != BoundaryObservationKind.Disconnected && e.Observation != BoundaryObservationKind.StopObserved && e.Observation != BoundaryObservationKind.LiveAuthorityEnded) return null;
            if (e.Boundary == BoundaryKind.Encoder) return TriggerClass.EvidenceDegradation;
            return e.Boundary == BoundaryKind.Runner || e.Boundary == BoundaryKind.RuntimeHost || e.Boundary == BoundaryKind.PageLifecycle || e.Boundary == BoundaryKind.Chrome ? (TriggerClass?)TriggerClass.InterruptionOrBoundaryLoss : null;
        }
        private static bool IsDegradation(GapKind kind)
        { return kind == GapKind.SourceNeverStarted || kind == GapKind.Degraded || kind == GapKind.ProducerLost || kind == GapKind.DeliveryUnconfirmed || kind == GapKind.CandidateRefused; }
        private static PolicyTerms TermsOf(FrozenPolicyResolution p)
        { return p == null || p.Kind != FrozenPolicyKind.Resolved || p.Terms == null || p.Terms.Obligations.IsDefault ? null : p.Terms; }
        private static bool First(ImmutableArray<EvidenceObligation> values, int at)
        {
            EvidenceObligation value = values[at];
            if (value == null || value.Source == EvidenceSourceKind.ResourceSeries && !value.TriggerClass.HasValue) return false;
            for (int i = 0; i < at; i++) if (values[i] != null && values[i].Source == value.Source && values[i].TriggerClass == value.TriggerClass) return false;
            return true;
        }
        private static bool Names(PolicyTerms terms, TriggerClass cls)
        { foreach (EvidenceObligation o in terms.Obligations) if (o != null && o.TriggerClass == cls) return true; return false; }
        private static EvidenceRequirement? FootageRequirement(PolicyTerms terms, TriggerClass cls)
        { foreach (EvidenceObligation o in terms.Obligations) if (o != null && o.Source == EvidenceSourceKind.FailureVideo && o.TriggerClass == cls) return o.Requirement; return null; }
        private static bool TerminalBasis(TerminalSnapshot terminal, TriggerClass cls, TriggerSourceKind kind, string id)
        { return terminal != null && terminal.Basis != null && cls != TriggerClass.EvidenceDegradation && (terminal.Basis.Kind == BasisKind.Command ? kind == TriggerSourceKind.Command : kind == TriggerSourceKind.Lifecycle) && Text(terminal.Basis.FactId, id); }
        private static CommandObservations Retained(CommandFact fact)
        { return fact.Stage == CommandStage.Completed ? fact.Result == null ? null : fact.Result.Observations : fact.Stage == CommandStage.Uncertain ? fact.Observations : null; }
        private static bool IsVerification(ProtectedCommandMeaning m)
        { return m != null && (m.Intent == CommandIntent.VerifyProperty || m.Intent == CommandIntent.VerifyCollection || m.Intent == CommandIntent.WaitCondition && m.WaitIntent == WaitIntent.Verification); }

        private static CoverageJobAssessment Cause(CoverageJobAssessment previous, CoverageState state, string job, string window, string id, ObservationTime from, ObservationTime to)
        {
            long? u = Sum(previous.Unestablished, state == CoverageState.Unestablished ? 1 : 0);
            long? r = Sum(previous.Reported, state == CoverageState.ReportedLoss ? 1 : 0);
            long? m = Sum(previous.Recorded, state == CoverageState.RecordedMissing ? 1 : 0);
            CoverageCause best = previous.Best;
            if (best == null || Precedes(state, job, window, id, best)) best = new CoverageCause(state, job, window, id, from, to);
            return JobCoverage(previous.Inventory, previous.Complete && u.HasValue && r.HasValue && m.HasValue,
                true, false, u, r, m, best);
        }
        private static bool Precedes(CoverageCause a, CoverageCause b) { return Precedes(a.State, a.JobId, a.WindowId, a.CauseId, b); }
        private static bool Precedes(CoverageState state, string job, string window, string id, CoverageCause b)
        {
            if (state != b.State) return state < b.State;
            int order = string.Compare(job, b.JobId, StringComparison.Ordinal);
            if (order == 0) order = string.Compare(window, b.WindowId, StringComparison.Ordinal);
            if (order == 0) order = string.Compare(id, b.CauseId, StringComparison.Ordinal);
            return order < 0;
        }
        private static CoverageState? Relevance(EvidenceGap report, JobWindow window)
        {
            bool complete = report.From != null && report.To != null && report.From.SourceKnown && report.To.SourceKnown;
            if (complete)
            {
                if (window.From != null && ObservedOrder.Compare(report.To, window.From) == OccurrenceOrder.Before) return null;
                if (window.To != null && ObservedOrder.Compare(report.From, window.To) == OccurrenceOrder.After) return null;
                bool inside = window.From != null && window.To != null && ObservedOrder.Compare(window.From, report.From) == OccurrenceOrder.Before && ObservedOrder.Compare(report.To, window.To) == OccurrenceOrder.Before;
                return inside ? CoverageState.ReportedLoss : CoverageState.Unestablished;
            }
            if (report.To != null && window.From != null && ObservedOrder.Compare(report.To, window.From) == OccurrenceOrder.Before) return null;
            return CoverageState.Unestablished;
        }
        private static string[] FrameLossIds(ProducerRef p)
        {
            string generation = Number(p.Generation), source = SourceName(p.Source);
            return new[] { Id(p.ExecutionId, p.ProducerId, source, generation, "frame-loss", "Provider", "Ordinary"),
                Id(p.ExecutionId, p.ProducerId, source, generation, "frame-loss", "Ingress", "Ordinary"),
                Id(p.ExecutionId, p.ProducerId, source, generation, "frame-loss", "Ingress", "Cutoff"),
                Id(p.ExecutionId, p.ProducerId, source, generation, "frame-loss", "TemporaryStorage", "Ordinary") };
        }
        private static string Id(params string[] values) { return ValueDigest.Of(ImmutableArray.Create(values)); }
        private static string TriggerId(string execution, TriggerSourceKind kind, string source) { return Id(Lower(execution), "trigger", KindName(kind), source); }
        private static string Lower(string value)
        {
            if (value == null) return null;
            var units = new char[value.Length];
            for (int i = 0; i < units.Length; i++) units[i] = value[i] >= 'A' && value[i] <= 'Z' ? (char)(value[i] + 32) : value[i];
            return new string(units);
        }
        private static string Scope(EvidenceObligation o) { return o.TriggerClass.HasValue ? ClassName(o.TriggerClass.Value) : "run"; }
        private static string ClassName(TriggerClass value)
        {
            switch (value) { case TriggerClass.ContinuedFailure: return "ContinuedFailure"; case TriggerClass.BlockingFailure: return "BlockingFailure";
                case TriggerClass.ContinuationThreshold: return "ContinuationThreshold"; case TriggerClass.ExecutionTimeout: return "ExecutionTimeout";
                case TriggerClass.InterruptionOrBoundaryLoss: return "InterruptionOrBoundaryLoss"; case TriggerClass.EvidenceDegradation: return "EvidenceDegradation"; default: return Number((int)value); }
        }
        private static string KindName(TriggerSourceKind value)
        { switch (value) { case TriggerSourceKind.Command: return "Command"; case TriggerSourceKind.Lifecycle: return "Lifecycle"; case TriggerSourceKind.EvidenceGap: return "EvidenceGap"; case TriggerSourceKind.VideoJob: return "VideoJob"; default: return Number((int)value); } }
        private static string SourceName(EvidenceSourceKind value)
        { switch (value) { case EvidenceSourceKind.BrowserFrames: return "BrowserFrames"; case EvidenceSourceKind.ResourceSeries: return "ResourceSeries"; case EvidenceSourceKind.BrowserDiagnostics: return "BrowserDiagnostics"; case EvidenceSourceKind.LifecycleObservations: return "LifecycleObservations"; case EvidenceSourceKind.VerificationStills: return "VerificationStills"; case EvidenceSourceKind.FailureVideo: return "FailureVideo"; default: return Number((int)value); } }
        private static string StateName(CoverageState value) { return value == CoverageState.Unestablished ? "Unestablished" : value == CoverageState.ReportedLoss ? "ReportedLoss" : "RecordedMissing"; }
        private static string CollectionName(DiagnosticsCollection value)
        { switch (value) { case DiagnosticsCollection.Observed: return "Observed"; case DiagnosticsCollection.Interrupted: return "Interrupted"; case DiagnosticsCollection.NotApplicable: return "NotApplicable"; case DiagnosticsCollection.NotCollected: return "NotCollected"; default: return Number((int)value); } }
        private static string AssessmentName(PayloadAssessment value)
        { return value == PayloadAssessment.ConfirmedAbsent ? "ConfirmedAbsent" : value == PayloadAssessment.ConfirmedMismatch ? "ConfirmedMismatch" : value == PayloadAssessment.Present ? "Present" : value == PayloadAssessment.Retired ? "Retired" : value == PayloadAssessment.Unreadable ? "Unreadable" : Number((int)value); }
        private static EvidenceGap Derived(string id, EvidenceObligation o, GapKind kind, string stage, ObservationTime from)
        { return new EvidenceGap(id, o, o.Requirement, kind, stage, from, null, null); }
    }
}
