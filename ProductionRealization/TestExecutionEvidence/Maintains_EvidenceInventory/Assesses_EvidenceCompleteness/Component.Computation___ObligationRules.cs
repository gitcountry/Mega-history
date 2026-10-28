// ◆ Required evidence judged against expected obligations, independent of what was captured.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] derived identities, each ValueDigest.Of over the listed strings with these lowercase tokens: a
    //   trigger (execution id, "trigger", source kind name, source id); footage (TriggerId, "footage"); an Unavailable
    //   sealed payload (execution id, "expected-record-missing", ItemId); the baseline series never started (execution
    //   id, "source-never-started", "ResourceSeries"); a missing diagnostics or still instance (execution id,
    //   "diagnostics" or "still", AdmissionId, class name or "run"); missing lifecycle coverage per run (execution id,
    //   "lifecycle", "run") and per trigger (execution id, "lifecycle", class name, TriggerId); a classed trigger
    //   without an established command (execution id, "diagnostics" or "still", "command-unestablished", class name,
    //   TriggerId); the TemporaryFrames cleanup duty (execution id, "cleanup", "TemporaryFrames"); a trigger's derived
    //   coverage gap (TriggerId, "coverage"). Class and kind names are the declared enum names.
    internal sealed class ObligationRules : IObligationRules
    {
        public ImmutableArray<EvidenceObligation> Expected(FrozenPolicyResolution policy, ObligationHistoryView history)
        {
            EvidenceObligation[] expected = { new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null) };
            PolicyTerms terms = TermsOf(policy);
            if (terms == null) return ImmutableArray.Create(expected);
            for (int i = 0; i < terms.Obligations.Length; i++)
            {
                EvidenceObligation o = terms.Obligations[i];
                if (o == null || IndexOfKey(expected, o.Source, o.TriggerClass) >= 0) continue;
                expected = Append(expected, o);
            }
            return ImmutableArray.Create(expected);
        }

        public ImmutableArray<TriggerFact> Triggers(FrozenPolicyResolution policy, ObligationHistoryView history, ObligationView view)
        {
            PolicyTerms terms = TermsOf(policy);
            if (terms == null || history == null || view == null) return ImmutableArray<TriggerFact>.Empty;
            TriggerFact[] triggers = new TriggerFact[0];
            for (int i = 0; i < Count(history.Commands); i++)
            {
                CommandFact c = history.Commands[i];
                TriggerClass? cls = CommandClass(c, history.Settings);
                if (cls.HasValue && Names(terms, cls.Value))
                    triggers = Append(triggers, Trigger(terms, view, history, cls.Value, TriggerSourceKind.Command, c.Admission.Reference.AdmissionId, c.Admission.Reference, c.Result.Observations.Observed, c.Continuation));
            }
            for (int i = 0; i < Count(history.Events); i++)
            {
                LifecycleFact e = history.Events[i];
                TriggerClass? cls = LifecycleClass(e);
                if (cls.HasValue && Names(terms, cls.Value))
                    triggers = Append(triggers, Trigger(terms, view, history, cls.Value, TriggerSourceKind.Lifecycle, e.Identity, e.Command, e.Observed, null));
            }
            bool degradation = Names(terms, TriggerClass.EvidenceDegradation);
            for (int i = 0; i < Count(view.Gaps); i++)
            {
                EvidenceGap g = view.Gaps[i];
                if (degradation && g != null && IsDegradation(g.Kind))
                    triggers = Append(triggers, Trigger(terms, view, history, TriggerClass.EvidenceDegradation, TriggerSourceKind.EvidenceGap, g.GapId, null, g.From, null));
            }
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                if (degradation && j != null && j.Job != null && j.Disposition == JobDisposition.Irrecoverable)
                    triggers = Append(triggers, Trigger(terms, view, history, TriggerClass.EvidenceDegradation, TriggerSourceKind.VideoJob, j.Job.JobId, null, j.Failure == null ? null : j.Failure.Observed, null));
            }
            return ImmutableArray.Create(triggers);
        }

        private static TriggerFact Trigger(PolicyTerms terms, ObligationView view, ObligationHistoryView history, TriggerClass cls, TriggerSourceKind kind, string sourceId, CommandReference command,
            Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime observed, ContinuationKind? continuation)
        {
            string id = TriggerId(view.ExecutionId, kind, sourceId);
            EvidenceRequirement? requirement = FootageRequirement(terms, cls);
            ImmutableArray<JobRef> jobs = JobsOf(view, history, kind, command, id);
            bool verified = requirement.HasValue && AnyVerified(view, jobs);
            string footage = requirement.HasValue && !verified ? ValueDigest.Of(ImmutableArray.Create(id, "footage")) : null;
            EvidenceGap coverage = verified ? Coverage(id, cls, requirement.Value, jobs, view) : null;
            return new TriggerFact(id, cls, new TriggerSource(kind, sourceId), command, observed, continuation, IsTerminalBasis(history.Terminal, cls, kind, sourceId), requirement, jobs, footage,
                coverage == null ? null : coverage.GapId);
        }

        // [Constraint] the derived coverage gap of a footage-requesting trigger with a verified job (Assess's adequacy
        //   paragraph): null when some verified job among `jobs` has no cause (Causes); otherwise
        //   ValueDigest.Of(TriggerId, "coverage") of the trigger's own FailureVideo requirement and class, kind
        //   CaptureMissing, labelled by the representative cause (Unestablished before ReportedLoss before
        //   RecordedMissing, then ordinal JobId, WindowId and cause identity): Stage its state name, From/To the
        //   requested window for Unestablished, the report's envelope for ReportedLoss, the Missing extent for
        //   RecordedMissing; Diagnostics the fixed counts "unestablished=U;reported-loss=R;recorded-missing=M" over
        //   every cause of every verified job.
        private static EvidenceGap Coverage(string triggerId, TriggerClass cls, EvidenceRequirement requirement, ImmutableArray<JobRef> jobs, ObligationView view)
        {
            CoverageCause best = null;
            int unestablished = 0, reported = 0, recorded = 0;
            bool any = false;
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                if (j == null || j.Job == null || j.Disposition != JobDisposition.Completed || j.VerifiedOutput == null || !Related(jobs, j.Job.JobId)) continue;
                any = true;
                CoverageCause[] causes = Causes(view, j);
                if (causes.Length == 0) return null;
                for (int c = 0; c < causes.Length; c++)
                {
                    if (causes[c].State == CoverageState.Unestablished) unestablished++;
                    else if (causes[c].State == CoverageState.ReportedLoss) reported++;
                    else recorded++;
                    if (best == null || Precedes(causes[c], best)) best = causes[c];
                }
            }
            if (!any) return null;
            string diagnostics = "unestablished=" + unestablished.ToString(CultureInfo.InvariantCulture) + ";reported-loss=" + reported.ToString(CultureInfo.InvariantCulture)
                + ";recorded-missing=" + recorded.ToString(CultureInfo.InvariantCulture);
            return new EvidenceGap(Id(triggerId, "coverage"), new EvidenceObligation(EvidenceSourceKind.FailureVideo, requirement, cls), requirement, GapKind.CaptureMissing,
                StateName(best.State), best.From, best.To, diagnostics);
        }

        // [Constraint] every cause that defeats one verified job's adequacy. A job with no recorded window, or a null
        //   window, has nothing established: one Unestablished cause without bounds. Per window (in recorded order):
        //   its producer not established Retired by Live (Unestablished: Recovery, unknown origin, no record or still
        //   registered); a default Missing or a null member (never read as empty: Unestablished); each window
        //   Missing extent (RecordedMissing when both ends are SourceKnown, else Unestablished); and each of the
        //   producer's four final frame-loss summaries recorded in view.Gaps under its canonical id (EvidenceGap) that
        //   is relevant to the window (Relevance). Clamped is no cause.
        private static CoverageCause[] Causes(ObligationView view, JobSummary job)
        {
            if (Count(job.Windows) == 0) return new[] { new CoverageCause(CoverageState.Unestablished, job.Job.JobId, null, "windows", null, null) };
            CoverageCause[] causes = new CoverageCause[0];
            bool live = LiveRetired(view, job.Producer);
            string[] reports = job.Producer == null ? new string[0] : FrameLossIds(job.Producer);
            for (int w = 0; w < job.Windows.Length; w++)
            {
                JobWindow window = job.Windows[w];
                if (window == null)
                {
                    causes = Append(causes, new CoverageCause(CoverageState.Unestablished, job.Job.JobId, null, "window", null, null));
                    continue;
                }
                if (!live) causes = Append(causes, new CoverageCause(CoverageState.Unestablished, job.Job.JobId, window.WindowId, "producer", window.From, window.To));
                if (window.Missing.IsDefault) causes = Append(causes, new CoverageCause(CoverageState.Unestablished, job.Job.JobId, window.WindowId, "missing", window.From, window.To));
                for (int m = 0; m < Count(window.Missing); m++)
                {
                    EvidenceGap missing = window.Missing[m];
                    if (missing == null)
                    {
                        causes = Append(causes, new CoverageCause(CoverageState.Unestablished, job.Job.JobId, window.WindowId, "missing", window.From, window.To));
                        continue;
                    }
                    bool known = missing.From != null && missing.To != null && missing.From.SourceKnown && missing.To.SourceKnown;
                    causes = Append(causes, known ? new CoverageCause(CoverageState.RecordedMissing, job.Job.JobId, window.WindowId, missing.GapId, missing.From, missing.To)
                        : new CoverageCause(CoverageState.Unestablished, job.Job.JobId, window.WindowId, missing.GapId, window.From, window.To));
                }
                for (int r = 0; r < reports.Length; r++)
                {
                    EvidenceGap report = FindGap(view.Gaps, reports[r]);
                    if (report == null) continue;
                    CoverageState? state = Relevance(report, window);
                    if (!state.HasValue) continue;
                    causes = Append(causes, state.Value == CoverageState.ReportedLoss ? new CoverageCause(CoverageState.ReportedLoss, job.Job.JobId, window.WindowId, report.GapId, report.From, report.To)
                        : new CoverageCause(CoverageState.Unestablished, job.Job.JobId, window.WindowId, report.GapId, window.From, window.To));
                }
            }
            return causes;
        }

        // [Constraint] a final frame-loss summary against one window (ObservedOrder): a complete comparable extent
        //   (both ends SourceKnown) established wholly Before or After the window is irrelevant (null), established
        //   wholly inside it a ReportedLoss envelope, anything else (crossing or unordered) Unestablished. An
        //   incomplete extent is irrelevant only when the window is established strictly after the report's final
        //   receipt (its To), otherwise Unestablished.
        private static CoverageState? Relevance(EvidenceGap report, JobWindow window)
        {
            bool complete = report.From != null && report.To != null && report.From.SourceKnown && report.To.SourceKnown;
            if (complete)
            {
                if (window.From != null && ObservedOrder.Compare(report.To, window.From) == OccurrenceOrder.Before) return null;
                if (window.To != null && ObservedOrder.Compare(report.From, window.To) == OccurrenceOrder.After) return null;
                bool inside = window.From != null && window.To != null && ObservedOrder.Compare(window.From, report.From) == OccurrenceOrder.Before
                    && ObservedOrder.Compare(report.To, window.To) == OccurrenceOrder.Before;
                return inside ? CoverageState.ReportedLoss : CoverageState.Unestablished;
            }
            if (report.To != null && window.From != null && ObservedOrder.Compare(report.To, window.From) == OccurrenceOrder.Before) return null;
            return CoverageState.Unestablished;
        }

        // [Constraint] EvidenceGap's four canonical final frame-loss ids of exactly `producer` (its execution id as
        //   spelled): Provider/Ordinary, Ingress/Ordinary, Ingress/Cutoff, TemporaryStorage/Ordinary.
        private static string[] FrameLossIds(ProducerRef producer)
        {
            string generation = producer.Generation.ToString(CultureInfo.InvariantCulture);
            string source = SourceName(producer.Source);
            return new[]
            {
                Id(producer.ExecutionId, producer.ProducerId, source, generation, "frame-loss", "Provider", "Ordinary"),
                Id(producer.ExecutionId, producer.ProducerId, source, generation, "frame-loss", "Ingress", "Ordinary"),
                Id(producer.ExecutionId, producer.ProducerId, source, generation, "frame-loss", "Ingress", "Cutoff"),
                Id(producer.ExecutionId, producer.ProducerId, source, generation, "frame-loss", "TemporaryStorage", "Ordinary"),
            };
        }

        // [Constraint] the job's whole producer is recorded Retired, first by a Live grant; anything else (Recovery,
        //   no origin, Registered, not recorded) leaves its final reports unestablished.
        private static bool LiveRetired(ObligationView view, ProducerRef producer)
        {
            if (producer == null) return false;
            for (int i = 0; i < Count(view.Producers); i++)
            {
                ProducerSummary p = view.Producers[i];
                if (p == null || p.Producer == null || !string.Equals(p.Producer.ExecutionId, producer.ExecutionId, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(p.Producer.ProducerId, producer.ProducerId) || p.Producer.Source != producer.Source || p.Producer.Generation != producer.Generation) continue;
                return p.Standing == ProducerStanding.Retired && p.RetiredBy.HasValue && p.RetiredBy.Value == Mega.TestExecution.Enforces_SingleExecutionWriter.GrantPurpose.Live;
            }
            return false;
        }

        private static bool Precedes(CoverageCause a, CoverageCause b)
        {
            if (a.State != b.State) return a.State < b.State;
            int order = string.Compare(a.JobId, b.JobId, StringComparison.Ordinal);
            if (order == 0) order = string.Compare(a.WindowId, b.WindowId, StringComparison.Ordinal);
            if (order == 0) order = string.Compare(a.CauseId, b.CauseId, StringComparison.Ordinal);
            return order < 0;
        }

        private static bool Related(ImmutableArray<JobRef> jobs, string jobId)
        {
            for (int i = 0; i < Count(jobs); i++) if (jobs[i] != null && string.Equals(jobs[i].JobId, jobId)) return true;
            return false;
        }

        private static EvidenceGap FindGap(ImmutableArray<EvidenceGap> gaps, string gapId)
        {
            for (int i = 0; i < Count(gaps); i++) if (gaps[i] != null && string.Equals(gaps[i].GapId, gapId)) return gaps[i];
            return null;
        }

        private static string StateName(CoverageState state)
        {
            switch (state)
            {
                case CoverageState.Unestablished: return "Unestablished";
                case CoverageState.ReportedLoss: return "ReportedLoss";
                default: return "RecordedMissing";
            }
        }

        private static string SourceName(EvidenceSourceKind value)
        {
            switch (value)
            {
                case EvidenceSourceKind.BrowserFrames: return "BrowserFrames";
                case EvidenceSourceKind.BrowserDiagnostics: return "BrowserDiagnostics";
                case EvidenceSourceKind.LifecycleObservations: return "LifecycleObservations";
                case EvidenceSourceKind.ResourceSeries: return "ResourceSeries";
                case EvidenceSourceKind.VerificationStills: return "VerificationStills";
                default: return "FailureVideo";
            }
        }

        public CompletenessAssessment Assess(ImmutableArray<EvidenceObligation> expected, ObligationView view, ObligationHistoryView history, FrozenPolicyResolution policy)
        {
            ImmutableArray<TriggerFact> triggers = Triggers(policy, history, view);
            EvidenceGap[] gaps = new EvidenceGap[0];
            string execution = Lower(view.ExecutionId);
            for (int i = 0; i < Count(expected); i++)
            {
                EvidenceObligation o = expected[i];
                if (o == null) continue;
                switch (o.Source)
                {
                    case EvidenceSourceKind.ResourceSeries:
                        if (!o.TriggerClass.HasValue && !SeriesStarted(view))
                            gaps = Add(gaps, Derived(Id(execution, "source-never-started", "ResourceSeries"), o, GapKind.SourceNeverStarted, null, null));
                        break;
                    case EvidenceSourceKind.BrowserDiagnostics:
                        gaps = Unestablished(gaps, o, triggers, execution, "diagnostics");
                        foreach (CommandReference command in Instances(o, history, triggers, false))
                        {
                            CommandObservations retained = Retained(FactOf(history, command));
                            if (retained != null && retained.DiagnosticsCollection == DiagnosticsCollection.Observed) continue;
                            string stage = retained == null ? "NoResult" : CollectionName(retained.DiagnosticsCollection);
                            gaps = Add(gaps, Derived(Id(execution, "diagnostics", command.AdmissionId, Scope(o)), o, GapKind.CaptureMissing, stage, retained == null ? null : retained.Observed));
                        }
                        break;
                    case EvidenceSourceKind.VerificationStills:
                        gaps = Unestablished(gaps, o, triggers, execution, "still");
                        foreach (CommandReference command in Instances(o, history, triggers, true))
                        {
                            if (HasStill(view, command, o.TriggerClass)) continue;
                            gaps = Add(gaps, Derived(Id(execution, "still", command.AdmissionId, Scope(o)), o, GapKind.CaptureMissing, null, null));
                        }
                        break;
                    case EvidenceSourceKind.LifecycleObservations:
                        if (!o.TriggerClass.HasValue)
                        {
                            if (Count(history.Events) == 0) gaps = Add(gaps, Derived(Id(execution, "lifecycle", "run"), o, GapKind.CaptureMissing, null, null));
                            break;
                        }
                        for (int t = 0; t < triggers.Length; t++)
                        {
                            TriggerFact trigger = triggers[t];
                            if (trigger.TriggerClass != o.TriggerClass.Value || LifecycleCovered(history, trigger)) continue;
                            gaps = Add(gaps, Derived(Id(execution, "lifecycle", ClassName(trigger.TriggerClass), trigger.TriggerId), o, GapKind.CaptureMissing, null, trigger.Observed));
                        }
                        break;
                    case EvidenceSourceKind.FailureVideo:
                        if (!o.TriggerClass.HasValue) break;
                        for (int t = 0; t < triggers.Length; t++)
                        {
                            TriggerFact trigger = triggers[t];
                            if (trigger.TriggerClass != o.TriggerClass.Value) continue;
                            if (trigger.FootageGapId != null) gaps = Add(gaps, new EvidenceGap(trigger.FootageGapId, o, trigger.Requirement.Value, GapKind.CaptureMissing, null, trigger.Observed, null, null));
                            if (trigger.CoverageGapId != null) gaps = Add(gaps, Coverage(trigger.TriggerId, trigger.TriggerClass, trigger.Requirement.Value, trigger.Jobs, view));
                        }
                        break;
                }
            }
            bool incomplete = AnyRequired(gaps) || AnyRequired(view.Gaps);
            return new CompletenessAssessment(incomplete ? Completeness.Incomplete : Completeness.Complete, ImmutableArray.Create(gaps));
        }

        public HandoffDecision HandoffWork(ObligationView view, string terminalIdentity, bool temporaryFramesRemoved)
        {
            for (int i = 0; i < Count(view.Producers); i++)
            {
                ProducerSummary p = view.Producers[i];
                if (p == null || p.Standing != ProducerStanding.Retired) return new HandoffDecision(null, null, HandoffOwedReason.ProducersNotRetired);
            }
            OwedWork[] work = new OwedWork[0];
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                if (j != null && !Terminal(j.Disposition)) work = Append(work, new OwedWork(OwedWorkKind.Job, j.Job, Pins(j)));
            }
            work = Append(work, new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty));
            work = Append(work, new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty));
            CleanupDuty duty = null;
            if (!temporaryFramesRemoved)
            {
                duty = new CleanupDuty(Id(Lower(view.ExecutionId), "cleanup", "TemporaryFrames"), CleanupKind.TemporaryFrames, null, null, false);
                work = Append(work, new OwedWork(OwedWorkKind.Cleanup, null, ImmutableArray<EvidenceReference>.Empty));
            }
            var proposal = new Handoff(terminalIdentity, Count(view.Jobs), ImmutableArray.Create(work), 0, 0);
            return new HandoffDecision(proposal, duty, HandoffOwedReason.None);
        }

        public SealDecision SealReadiness(ObligationView view, ImmutableArray<PayloadCheck> payloads, SeriesAssessment series, SealedExecution execution, LifecycleSettings settings, FrozenPolicyResolution policy)
        {
            if (settings == null) return new SealDecision(null, ImmutableArray.Create(SealNotReadyReason.SourceUnread));
            SealNotReadyReason[] notReady = new SealNotReadyReason[0];
            if (view.Handoff == null) notReady = Append(notReady, SealNotReadyReason.HandoffNotBound);
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                if (view.Jobs[i] != null && !Terminal(view.Jobs[i].Disposition)) { notReady = Append(notReady, SealNotReadyReason.JobsNotTerminal); break; }
            }
            for (int i = 0; i < Count(view.Producers); i++)
            {
                if (view.Producers[i] == null || view.Producers[i].Standing != ProducerStanding.Retired) { notReady = Append(notReady, SealNotReadyReason.ProducersNotRetired); break; }
            }
            if (notReady.Length > 0) return new SealDecision(null, ImmutableArray.Create(notReady));
            if (view.Series != null && series == SeriesAssessment.Unreadable) return new SealDecision(null, ImmutableArray.Create(SealNotReadyReason.SourceUnread));
            ManifestEntry[] entries = new ManifestEntry[0];
            EvidenceGap[] missing = new EvidenceGap[0];
            if (view.Series != null && (series == SeriesAssessment.ConfirmedAbsent || series == SeriesAssessment.ConfirmedMismatch))
            {
                var baseline = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null);
                string stage = series == SeriesAssessment.ConfirmedAbsent ? "ConfirmedAbsent" : "ConfirmedMismatch";
                missing = Append(missing, new EvidenceGap(Id(Lower(view.ExecutionId), "series-unavailable", "ResourceSeries"), baseline, EvidenceRequirement.Required, GapKind.ExpectedRecordMissing, stage, null, null, null));
            }
            for (int i = 0; i < Count(view.Items); i++)
            {
                ItemSummary item = view.Items[i];
                PayloadAssessment assessment = item.DeletionEstablished ? PayloadAssessment.Retired : AssessmentOf(payloads, item.Item);
                if (assessment == PayloadAssessment.Unreadable) return new SealDecision(null, ImmutableArray.Create(SealNotReadyReason.PayloadUnverified));
                SealedPayload sealedPayload = SealedOf(assessment, item);
                if (sealedPayload == SealedPayload.Unavailable)
                {
                    EvidenceRequirement requirement = RequirementOf(item.Uses);
                    var obligation = new EvidenceObligation(item.Producer == null ? EvidenceSourceKind.BrowserFrames : item.Producer.Source, requirement, null);
                    missing = Append(missing, new EvidenceGap(Id(Lower(view.ExecutionId), "expected-record-missing", item.Item.ItemId), obligation, requirement, GapKind.ExpectedRecordMissing, AssessmentName(assessment), item.Occurrence == null ? null : item.Occurrence.Captured, null, null));
                }
                entries = Append(entries, new ManifestEntry(item.Item, item.Producer, item.Occurrence, item.Uses, sealedPayload, ReviewCopy(view, item)));
            }
            var history = new ObligationHistoryView(view.ExecutionId, execution.Terminal, execution.Commands, execution.Events, settings);
            ImmutableArray<EvidenceObligation> expected = Expected(policy, history);
            CompletenessAssessment assessed = Assess(expected, view, history, policy);
            EvidenceGap[] gaps = new EvidenceGap[0];
            for (int i = 0; i < Count(view.Gaps); i++) gaps = Add(gaps, view.Gaps[i]);
            for (int i = 0; i < missing.Length; i++) gaps = Add(gaps, missing[i]);
            for (int i = 0; i < assessed.Gaps.Length; i++) gaps = Add(gaps, assessed.Gaps[i]);
            Completeness completeness = assessed.Completeness == Completeness.Incomplete || AnyRequired(missing) ? Completeness.Incomplete : Completeness.Complete;
            SealedJob[] jobs = new SealedJob[0];
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                jobs = Append(jobs, new SealedJob(j.Job, j.Producer, j.TriggerClass, j.Disposition, j.VerifiedOutput, j.Failure, j.Windows, j.Attempts));
            }
            var proposal = new SourceManifest(view.ExecutionId, null, 0, ImmutableArray.Create(entries), ImmutableArray.Create(jobs), Triggers(policy, history, view), policy,
                view.Series, completeness, ImmutableArray.Create(gaps), execution);
            return new SealDecision(proposal, ImmutableArray<SealNotReadyReason>.Empty);
        }

        private static PolicyTerms TermsOf(FrozenPolicyResolution policy)
        {
            if (policy == null || policy.Kind != FrozenPolicyKind.Resolved || policy.Terms == null || policy.Terms.Obligations.IsDefault) return null;
            return policy.Terms;
        }

        private static int Count<T>(ImmutableArray<T> values) { return values.IsDefault ? 0 : values.Length; }

        private static int IndexOfKey(EvidenceObligation[] values, EvidenceSourceKind source, TriggerClass? cls)
        {
            for (int i = 0; i < values.Length; i++) if (values[i].Source == source && values[i].TriggerClass == cls) return i;
            return -1;
        }

        // [Constraint] a fresh array: `values` followed by `value`.
        private static T[] Append<T>(T[] values, T value)
        {
            T[] copy = new T[values.Length + 1];
            for (int i = 0; i < values.Length; i++) copy[i] = values[i];
            copy[values.Length] = value;
            return copy;
        }

        private static string Id(params string[] values) { return ValueDigest.Of(ImmutableArray.Create(values)); }

        private static string TriggerId(string execution, TriggerSourceKind kind, string sourceId) { return Id(Lower(execution), "trigger", KindName(kind), sourceId); }

        // [Constraint] the execution id's spelling in every derived identity: ASCII letters lowered, so ids differing
        //   only in ASCII case derive the same identities; no other component is folded.
        private static string Lower(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c - 'A' + 'a') : c;
            }
            return new string(folded);
        }

        private static string Scope(EvidenceObligation o) { return o.TriggerClass.HasValue ? ClassName(o.TriggerClass.Value) : "run"; }

        // [Constraint] the declared enum names, spelled out: they are persisted identity vocabulary, so a rename is a
        //   reviewed identity change, never an alias.
        private static string ClassName(TriggerClass value)
        {
            switch (value)
            {
                case TriggerClass.ContinuedFailure: return "ContinuedFailure";
                case TriggerClass.BlockingFailure: return "BlockingFailure";
                case TriggerClass.ContinuationThreshold: return "ContinuationThreshold";
                case TriggerClass.ExecutionTimeout: return "ExecutionTimeout";
                case TriggerClass.InterruptionOrBoundaryLoss: return "InterruptionOrBoundaryLoss";
                default: return "EvidenceDegradation";
            }
        }

        private static string KindName(TriggerSourceKind value)
        {
            switch (value)
            {
                case TriggerSourceKind.Command: return "Command";
                case TriggerSourceKind.Lifecycle: return "Lifecycle";
                case TriggerSourceKind.EvidenceGap: return "EvidenceGap";
                default: return "VideoJob";
            }
        }

        private static string CollectionName(DiagnosticsCollection value)
        {
            switch (value)
            {
                case DiagnosticsCollection.NotApplicable: return "NotApplicable";
                case DiagnosticsCollection.Observed: return "Observed";
                case DiagnosticsCollection.Interrupted: return "Interrupted";
                default: return "NotCollected";
            }
        }

        private static string AssessmentName(PayloadAssessment value)
        {
            switch (value)
            {
                case PayloadAssessment.Present: return "Present";
                case PayloadAssessment.Retired: return "Retired";
                case PayloadAssessment.ConfirmedAbsent: return "ConfirmedAbsent";
                case PayloadAssessment.ConfirmedMismatch: return "ConfirmedMismatch";
                default: return "Unreadable";
            }
        }

        // [Constraint] a supported failure (a Completed Failed result, or a WaitExpired result of a non-Neutral
        //   command). A ContinuationPermitted one is a counted soft failure: ContinuationThreshold when its committed
        //   SoftFailureCount exceeds the frozen SoftFailureMaximum, otherwise ContinuedFailure, also when its returned
        //   continuation is Stop because an earlier terminal already won. A Blocking or Neutral one is BlockingFailure.
        //   The actual continuation and terminal association stay as recorded. Without frozen settings no counted
        //   failure is classed (the sealing owner answers SourceUnread before that).
        private static TriggerClass? CommandClass(CommandFact c, LifecycleSettings settings)
        {
            if (c == null || c.Admission == null || c.Admission.Reference == null || c.Result == null) return null;
            bool failed = c.Result.Kind == ObjectiveResultKind.Failed || c.Result.Kind == ObjectiveResultKind.WaitExpired && c.Admission.Classification != EffectiveClassification.Neutral;
            if (!failed) return null;
            if (c.Admission.Classification != EffectiveClassification.ContinuationPermitted) return TriggerClass.BlockingFailure;
            if (settings == null) return null;
            return c.SoftFailureCount > settings.SoftFailureMaximum ? TriggerClass.ContinuationThreshold : TriggerClass.ContinuedFailure;
        }

        // [Constraint] a classed BrowserDiagnostics or VerificationStills obligation discloses each trigger of its
        //   class whose command association is unestablished: one CaptureMissing gap of the obligation's own
        //   requirement per trigger, (execution id, kind token, "command-unestablished", class name, TriggerId), stage
        //   CommandAssociationUnestablished, diagnostics "trigger=" and the TriggerId, from the trigger's own observed
        //   time. No command is invented, and the gap is no trigger source (CaptureMissing is not intake degradation).
        private static EvidenceGap[] Unestablished(EvidenceGap[] gaps, EvidenceObligation o, ImmutableArray<TriggerFact> triggers, string execution, string token)
        {
            if (!o.TriggerClass.HasValue) return gaps;
            for (int t = 0; t < triggers.Length; t++)
            {
                TriggerFact trigger = triggers[t];
                if (trigger.TriggerClass != o.TriggerClass.Value || trigger.Command != null) continue;
                gaps = Add(gaps, new EvidenceGap(Id(execution, token, "command-unestablished", ClassName(trigger.TriggerClass), trigger.TriggerId), o, o.Requirement,
                    GapKind.CaptureMissing, "CommandAssociationUnestablished", trigger.Observed, null, "trigger=" + trigger.TriggerId));
            }
            return gaps;
        }

        private static TriggerClass? LifecycleClass(LifecycleFact e)
        {
            if (e == null) return null;
            if (e.Kind == LifecycleFactKind.Deadline) return TriggerClass.ExecutionTimeout;
            if (e.Kind != LifecycleFactKind.BoundaryObservation) return null;
            bool established = e.Observation == BoundaryObservationKind.Disconnected || e.Observation == BoundaryObservationKind.StopObserved || e.Observation == BoundaryObservationKind.LiveAuthorityEnded;
            if (!established) return null;
            if (e.Boundary == BoundaryKind.Encoder) return TriggerClass.EvidenceDegradation;
            bool interruption = e.Boundary == BoundaryKind.Runner || e.Boundary == BoundaryKind.RuntimeHost || e.Boundary == BoundaryKind.PageLifecycle || e.Boundary == BoundaryKind.Chrome;
            return interruption ? TriggerClass.InterruptionOrBoundaryLoss : (TriggerClass?)null;
        }

        private static bool IsDegradation(GapKind kind)
        {
            return kind == GapKind.SourceNeverStarted || kind == GapKind.Degraded || kind == GapKind.ProducerLost || kind == GapKind.DeliveryUnconfirmed || kind == GapKind.CandidateRefused;
        }

        private static bool Names(PolicyTerms terms, TriggerClass cls)
        {
            for (int i = 0; i < terms.Obligations.Length; i++) if (terms.Obligations[i] != null && terms.Obligations[i].TriggerClass == cls) return true;
            return false;
        }

        private static EvidenceRequirement? FootageRequirement(PolicyTerms terms, TriggerClass cls)
        {
            for (int i = 0; i < terms.Obligations.Length; i++)
            {
                EvidenceObligation o = terms.Obligations[i];
                if (o != null && o.Source == EvidenceSourceKind.FailureVideo && o.TriggerClass == cls) return o.Requirement;
            }
            return null;
        }

        private static bool IsTerminalBasis(TerminalSnapshot terminal, TriggerClass cls, TriggerSourceKind kind, string sourceId)
        {
            if (terminal == null || terminal.Basis == null || cls == TriggerClass.EvidenceDegradation) return false;
            bool sameKind = terminal.Basis.Kind == BasisKind.Command ? kind == TriggerSourceKind.Command : kind == TriggerSourceKind.Lifecycle;
            return sameKind && string.Equals(terminal.Basis.FactId, sourceId);
        }

        // [Constraint] the jobs whose TriggerId is this trigger's; a lifecycle source with a command context adds the
        //   jobs of that command's trigger id; a command source adds the jobs of every qualifying-or-not lifecycle fact
        //   whose command context is this command. Each job once, in record order.
        private static ImmutableArray<JobRef> JobsOf(ObligationView view, ObligationHistoryView history, TriggerSourceKind kind, CommandReference command, string id)
        {
            string[] ids = { id };
            if (kind == TriggerSourceKind.Lifecycle && command != null) ids = Append(ids, TriggerId(view.ExecutionId, TriggerSourceKind.Command, command.AdmissionId));
            if (kind == TriggerSourceKind.Command)
            {
                for (int i = 0; i < Count(history.Events); i++)
                {
                    LifecycleFact e = history.Events[i];
                    if (e != null && SameCommand(e.Command, command)) ids = Append(ids, TriggerId(view.ExecutionId, TriggerSourceKind.Lifecycle, e.Identity));
                }
            }
            JobRef[] jobs = new JobRef[0];
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                if (j != null && j.Job != null && Contains(ids, j.Job.TriggerId)) jobs = Append(jobs, j.Job);
            }
            return ImmutableArray.Create(jobs);
        }

        private static bool Contains(string[] values, string value)
        {
            for (int i = 0; i < values.Length; i++) if (string.Equals(values[i], value)) return true;
            return false;
        }

        private static bool AnyVerified(ObligationView view, ImmutableArray<JobRef> jobs)
        {
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                if (j == null || j.Disposition != JobDisposition.Completed || j.VerifiedOutput == null) continue;
                for (int k = 0; k < jobs.Length; k++) if (string.Equals(jobs[k].JobId, j.Job.JobId)) return true;
            }
            return false;
        }

        private static bool SameCommand(CommandReference a, CommandReference b)
        {
            return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }

        private static bool SeriesStarted(ObligationView view)
        {
            if (view.Series == null || view.Series.Count <= 0) return false;
            for (int i = 0; i < Count(view.Producers); i++)
            {
                ProducerSummary p = view.Producers[i];
                if (p != null && p.Producer != null && p.Producer.Source == EvidenceSourceKind.ResourceSeries) return true;
            }
            return false;
        }

        // [Constraint] the command instances an obligation applies to: per run, every admitted command (stills: only
        //   verification lines); classed, the commands that are the command context of that class's triggers, each
        //   once. A trigger without an established command context contributes no command instance (Unestablished
        //   discloses it). BrowserDiagnostics excludes a command whose committed collection is NotApplicable.
        private static CommandReference[] Instances(EvidenceObligation o, ObligationHistoryView history, ImmutableArray<TriggerFact> triggers, bool verificationOnly)
        {
            CommandReference[] commands = new CommandReference[0];
            if (!o.TriggerClass.HasValue)
            {
                for (int i = 0; i < Count(history.Commands); i++)
                {
                    CommandFact c = history.Commands[i];
                    if (c != null && c.Admission != null && c.Admission.Reference != null && Applies(commands, c.Admission.Reference, c, verificationOnly, o.Source)) commands = Append(commands, c.Admission.Reference);
                }
                return commands;
            }
            for (int i = 0; i < triggers.Length; i++)
            {
                TriggerFact t = triggers[i];
                if (t.TriggerClass != o.TriggerClass.Value || t.Command == null) continue;
                if (Applies(commands, t.Command, FactOf(history, t.Command), verificationOnly, o.Source)) commands = Append(commands, t.Command);
            }
            return commands;
        }

        private static bool Applies(CommandReference[] commands, CommandReference command, CommandFact fact, bool verificationOnly, EvidenceSourceKind source)
        {
            for (int i = 0; i < commands.Length; i++) if (SameCommand(commands[i], command)) return false;
            if (verificationOnly && (fact == null || fact.Admission == null || !IsVerification(fact.Admission.Meaning))) return false;
            CommandObservations retained = Retained(fact);
            return !(source == EvidenceSourceKind.BrowserDiagnostics && retained != null && retained.DiagnosticsCollection == DiagnosticsCollection.NotApplicable);
        }

        // [Constraint] the command's retained observations, selected by its stage: its result's when Completed, its own
        //   when Uncertain, none at an earlier stage; null when it retained none (unknown, an older format's absence
        //   included). A value the stage does not carry is never read.
        private static CommandObservations Retained(CommandFact fact)
        {
            if (fact == null) return null;
            if (fact.Stage == CommandStage.Completed) return fact.Result == null ? null : fact.Result.Observations;
            if (fact.Stage == CommandStage.Uncertain) return fact.Observations;
            return null;
        }

        private static bool IsVerification(ProtectedCommandMeaning meaning)
        {
            if (meaning == null) return false;
            return meaning.Intent == CommandIntent.VerifyProperty || meaning.Intent == CommandIntent.VerifyCollection
                || meaning.Intent == CommandIntent.WaitCondition && meaning.WaitIntent == WaitIntent.Verification;
        }

        private static CommandFact FactOf(ObligationHistoryView history, CommandReference command)
        {
            for (int i = 0; i < Count(history.Commands); i++)
            {
                CommandFact c = history.Commands[i];
                if (c != null && c.Admission != null && SameCommand(c.Admission.Reference, command)) return c;
            }
            return null;
        }

        private static bool HasStill(ObligationView view, CommandReference command, TriggerClass? cls)
        {
            for (int i = 0; i < Count(view.Items); i++)
            {
                ItemSummary item = view.Items[i];
                if (item == null) continue;
                for (int k = 0; k < Count(item.Uses); k++)
                {
                    ItemUse u = item.Uses[k];
                    if (u != null && u.Role == ItemRole.AdmittedStill && SameCommand(u.Command, command) && u.TriggerClass == cls) return true;
                }
            }
            return false;
        }

        // [Constraint] a lifecycle-source trigger is covered by its own sealed fact; any other trigger by a lifecycle
        //   fact whose command context is the trigger's command; a trigger without a command context has none.
        private static bool LifecycleCovered(ObligationHistoryView history, TriggerFact trigger)
        {
            if (trigger.Source != null && trigger.Source.Kind == TriggerSourceKind.Lifecycle) return true;
            if (trigger.Command == null) return false;
            for (int i = 0; i < Count(history.Events); i++) if (history.Events[i] != null && SameCommand(history.Events[i].Command, trigger.Command)) return true;
            return false;
        }

        private static EvidenceGap Derived(string id, EvidenceObligation o, GapKind kind, string stage, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime from)
        {
            return new EvidenceGap(id, o, o.Requirement, kind, stage, from, null, null);
        }

        // [Constraint] `gaps` with `gap` appended unless a gap of its GapId is already present (the first stays).
        private static EvidenceGap[] Add(EvidenceGap[] gaps, EvidenceGap gap)
        {
            if (gap == null) return gaps;
            for (int i = 0; i < gaps.Length; i++) if (string.Equals(gaps[i].GapId, gap.GapId)) return gaps;
            return Append(gaps, gap);
        }

        private static bool AnyRequired(EvidenceGap[] gaps)
        {
            for (int i = 0; i < gaps.Length; i++) if (gaps[i] != null && gaps[i].Requirement == EvidenceRequirement.Required) return true;
            return false;
        }

        private static bool AnyRequired(ImmutableArray<EvidenceGap> gaps)
        {
            for (int i = 0; i < Count(gaps); i++) if (gaps[i] != null && gaps[i].Requirement == EvidenceRequirement.Required) return true;
            return false;
        }

        private static bool Terminal(JobDisposition d) { return d == JobDisposition.Completed || d == JobDisposition.Irrecoverable; }

        private static ImmutableArray<EvidenceReference> Pins(JobSummary j)
        {
            EvidenceReference[] pins = new EvidenceReference[0];
            for (int w = 0; w < Count(j.Windows); w++)
            {
                JobWindow window = j.Windows[w];
                if (window == null) continue;
                for (int f = 0; f < Count(window.Frames); f++) if (window.Frames[f] != null && window.Frames[f].Item != null) pins = Append(pins, window.Frames[f].Item);
            }
            return ImmutableArray.Create(pins);
        }

        private static PayloadAssessment AssessmentOf(ImmutableArray<PayloadCheck> payloads, EvidenceReference item)
        {
            for (int i = 0; i < Count(payloads); i++)
            {
                PayloadCheck check = payloads[i];
                if (check != null && check.Item != null && string.Equals(check.Item.ItemId, item.ItemId)) return check.Assessment;
            }
            return PayloadAssessment.Unreadable;
        }

        // [Constraint] an input marked for retirement whose payload is confirmed absent is sealed Retired (its deletion
        //   is confirmed in the same seal commit); otherwise a confirmed absence or mismatch is Unavailable.
        private static SealedPayload SealedOf(PayloadAssessment assessment, ItemSummary item)
        {
            if (assessment == PayloadAssessment.Present) return SealedPayload.Present;
            if (assessment == PayloadAssessment.Retired) return SealedPayload.Retired;
            if (assessment == PayloadAssessment.ConfirmedAbsent && item.RetirementMarked) return SealedPayload.Retired;
            return SealedPayload.Unavailable;
        }

        private static EvidenceRequirement RequirementOf(ImmutableArray<ItemUse> uses)
        {
            for (int i = 0; i < Count(uses); i++) if (uses[i] != null && uses[i].Requirement == EvidenceRequirement.Required) return EvidenceRequirement.Required;
            return EvidenceRequirement.Optional;
        }

        // [Constraint] ManifestEntry.ReviewCopy: false exactly when every use is a VideoInput use, no pinning job is
        //   non-terminal, and a pinning job is Completed with a verified output whose windows contain the item.
        private static bool ReviewCopy(ObligationView view, ItemSummary item)
        {
            if (Count(item.Uses) == 0) return true;
            for (int i = 0; i < item.Uses.Length; i++) if (item.Uses[i] == null || item.Uses[i].Role != ItemRole.VideoInput) return true;
            bool verified = false;
            for (int i = 0; i < Count(view.Jobs); i++)
            {
                JobSummary j = view.Jobs[i];
                if (j == null || !Pins(j, item.Item)) continue;
                if (!Terminal(j.Disposition)) return true;
                if (j.Disposition == JobDisposition.Completed && j.VerifiedOutput != null) verified = true;
            }
            return !verified;
        }

        private static bool Pins(JobSummary j, EvidenceReference item)
        {
            ImmutableArray<EvidenceReference> pins = Pins(j);
            for (int i = 0; i < pins.Length; i++) if (string.Equals(pins[i].ItemId, item.ItemId)) return true;
            return false;
        }
    }
}
