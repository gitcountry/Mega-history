// ◆ Exact bounded source/instance/census inputs for the evidence-completeness decisions.
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    // [Constraint] The caller qualifies every row at Inventory/History before constructing a complete view. A raw
    //   null/default field in a qualified row keeps its domain meaning; Complete=false means no qualified fact.
    //   Exactly the Source arm is populated. Terminal/settings are the same history prefix's frozen header.
    public sealed class TriggerSourceView
    {
        public TriggerSourceView(InventoryReadPin inventory, ExecutionHistoryPin history, TerminalSnapshot terminal,
            LifecycleSettings settings, TriggerSourceKind source, CommandFact command, LifecycleFact lifecycle,
            EvidenceGap gap, JobSummary job, bool complete)
        { Inventory = inventory; History = history; Terminal = terminal; Settings = settings; Source = source;
            Command = command; Lifecycle = lifecycle; Gap = gap; Job = job; Complete = complete; }
        public InventoryReadPin Inventory { get; }
        public ExecutionHistoryPin History { get; }
        public TerminalSnapshot Terminal { get; }
        public LifecycleSettings Settings { get; }
        public TriggerSourceKind Source { get; }
        public CommandFact Command { get; }
        public LifecycleFact Lifecycle { get; }
        public EvidenceGap Gap { get; }
        public JobSummary Job { get; }
        public bool Complete { get; }
    }

    // [Constraint] One final TriggerFact relation row, admitted before materialization: every related original JobRef
    //   exactly once/in job order, at these pins. Default Jobs or incomplete enumeration is not an empty relation.
    //   Coverage is the opaque fold of those same jobs; only this unit constructs/reduces it.
    public sealed class TriggerRelations
    {
        public TriggerRelations(InventoryReadPin inventory, ExecutionHistoryPin history, ImmutableArray<JobRef> jobs,
            bool complete, CoverageFold coverage)
        { Inventory = inventory; History = history; Jobs = jobs; Complete = complete; Coverage = coverage; }
        public InventoryReadPin Inventory { get; }
        public ExecutionHistoryPin History { get; }
        public ImmutableArray<JobRef> Jobs { get; }
        public bool Complete { get; }
        public CoverageFold Coverage { get; }
    }

    // [Constraint] FinalReports has exactly four slots in canonical Provider/Ordinary, Ingress/Ordinary,
    //   Ingress/Cutoff, TemporaryStorage/Ordinary order for Job.Producer. A null slot means qualified absence only
    //   when Complete. ProducerPresent=false is qualified absence; null is unestablished, not absent.
    public sealed class JobCoverageView
    {
        public JobCoverageView(InventoryReadPin inventory, JobSummary job, ProducerSummary producer,
            bool? producerPresent, ImmutableArray<EvidenceGap> finalReports, bool complete)
        { Inventory = inventory; Job = job; Producer = producer; ProducerPresent = producerPresent;
            FinalReports = finalReports; Complete = complete; }
        public InventoryReadPin Inventory { get; }
        public JobSummary Job { get; }
        public ProducerSummary Producer { get; }
        public bool? ProducerPresent { get; }
        public ImmutableArray<EvidenceGap> FinalReports { get; }
        public bool Complete { get; }
    }

    // [Constraint] One original obligation instance: per-run command order; classed diagnostics/stills use first
    //   qualifying trigger-context order with full-command/class dedup, unassociated-trigger disclosures first.
    //   Lifecycle/footage are per trigger. Presence is an exact parent/source witness or qualified absence, never
    //   a rewritten ItemUseSummary. CommandObservations are selected from Command.Stage inside this owner.
    public sealed class ObligationInstanceView
    {
        public ObligationInstanceView(InventoryReadPin inventory, ExecutionHistoryPin history,
            EvidenceObligation obligation, CommandFact command, TriggerDecision trigger, bool complete,
            bool? stillPresent, EvidenceReference stillParent, ItemUse stillUse,
            bool? lifecyclePresent, LifecycleFact lifecycle, bool? resourceProducerPresent,
            ProducerSummary resourceProducer, SampleSeriesReference series)
        { Inventory = inventory; History = history; Obligation = obligation; Command = command; Trigger = trigger;
            Complete = complete; StillPresent = stillPresent; StillParent = stillParent; StillUse = stillUse;
            LifecyclePresent = lifecyclePresent; Lifecycle = lifecycle; ResourceProducerPresent = resourceProducerPresent;
            ResourceProducer = resourceProducer; Series = series; }
        public InventoryReadPin Inventory { get; }
        public ExecutionHistoryPin History { get; }
        public EvidenceObligation Obligation { get; }
        public CommandFact Command { get; }
        public TriggerDecision Trigger { get; }
        public bool Complete { get; }
        public bool? StillPresent { get; }
        public EvidenceReference StillParent { get; }
        public ItemUse StillUse { get; }
        public bool? LifecyclePresent { get; }
        public LifecycleFact Lifecycle { get; }
        public bool? ResourceProducerPresent { get; }
        public ProducerSummary ResourceProducer { get; }
        public SampleSeriesReference Series { get; }
    }

    // [Constraint] JobCount counts ALL accepted jobs at this PRE-handoff pin, not pending jobs. Original nonterminal
    //   jobs and window/frame pins are subsequently read at this exact basis. The caller authenticates terminal
    //   identity at History; unknown/overflow/incomplete input cannot bind and never becomes count0.
    public sealed class HandoffCensus
    {
        public HandoffCensus(InventoryReadPin inventory, ExecutionHistoryPin history, long? jobCount,
            bool? allProducersRetired, bool complete)
        { Inventory = inventory; History = history; JobCount = jobCount; AllProducersRetired = allProducersRetired;
            Complete = complete; }
        public InventoryReadPin Inventory { get; }
        public ExecutionHistoryPin History { get; }
        public long? JobCount { get; }
        public bool? AllProducersRetired { get; }
        public bool Complete { get; }
    }

    public sealed class SealEntryView
    {
        public SealEntryView(InventoryReadPin inventory, ItemSummary item, PayloadCheck payload, bool complete,
            bool? anyRequiredUse, bool? hasAnyUse, bool? allUsesVideoInput, bool? anyNonterminalPin,
            bool? hasCompletedContainingVerifiedOutput)
        { Inventory = inventory; Item = item; Payload = payload; Complete = complete; AnyRequiredUse = anyRequiredUse;
            HasAnyUse = hasAnyUse; AllUsesVideoInput = allUsesVideoInput; AnyNonterminalPin = anyNonterminalPin;
            HasCompletedContainingVerifiedOutput = hasCompletedContainingVerifiedOutput; }
        public InventoryReadPin Inventory { get; }
        public ItemSummary Item { get; }
        public PayloadCheck Payload { get; }
        public bool Complete { get; }
        public bool? AnyRequiredUse { get; }
        public bool? HasAnyUse { get; }
        public bool? AllUsesVideoInput { get; }
        public bool? AnyNonterminalPin { get; }
        public bool? HasCompletedContainingVerifiedOutput { get; }
    }

    // [Constraint] Complete describes qualification, not completeness policy. Each nullable census value comes from
    //   the complete exact-prefix family; counts are separately established source rows, never a rewrite of the
    //   stored ExecutionSummary's unknown counts. AnyRequiredGap includes retained and owner-derived duties.
    public sealed class SealCensus
    {
        public SealCensus(InventoryReadPin inventory, ExecutionHistoryPin history, Handoff handoff,
            SealedSourceCounts counts, SampleSeriesReference series, SeriesAssessment seriesAssessment, bool complete,
            bool? allProducersRetired, bool? allJobsTerminal, bool? allAcceptedPayloadsQualified,
            bool? anyRequiredGap, bool? allObligationInstancesAssessed)
        { Inventory = inventory; History = history; Handoff = handoff; Counts = counts; Series = series;
            SeriesAssessment = seriesAssessment; Complete = complete; AllProducersRetired = allProducersRetired;
            AllJobsTerminal = allJobsTerminal; AllAcceptedPayloadsQualified = allAcceptedPayloadsQualified;
            AnyRequiredGap = anyRequiredGap; AllObligationInstancesAssessed = allObligationInstancesAssessed; }
        public InventoryReadPin Inventory { get; }
        public ExecutionHistoryPin History { get; }
        public Handoff Handoff { get; }
        public SealedSourceCounts Counts { get; }
        public SampleSeriesReference Series { get; }
        public SeriesAssessment SeriesAssessment { get; }
        public bool Complete { get; }
        public bool? AllProducersRetired { get; }
        public bool? AllJobsTerminal { get; }
        public bool? AllAcceptedPayloadsQualified { get; }
        public bool? AnyRequiredGap { get; }
        public bool? AllObligationInstancesAssessed { get; }
    }

    public enum PayloadAssessment { Present, Retired, ConfirmedAbsent, ConfirmedMismatch, Unreadable }
    public enum SeriesAssessment { Present, ConfirmedAbsent, ConfirmedMismatch, Unreadable }
    public sealed class PayloadCheck
    {
        public PayloadCheck(EvidenceReference item, PayloadAssessment assessment) { Item = item; Assessment = assessment; }
        public EvidenceReference Item { get; }
        public PayloadAssessment Assessment { get; }
    }
}
