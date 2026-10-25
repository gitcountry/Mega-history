// ◆ Frozen inputs for obligation decisions, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Assesses_EvidenceCompleteness
{
    public sealed class ObligationHistoryView
    {
        public ObligationHistoryView(string executionId, TerminalSnapshot terminal, ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events, LifecycleSettings settings)
        { ExecutionId = executionId; Terminal = terminal; Commands = commands; Events = events; Settings = settings; }
        public string ExecutionId { get; }
        public TerminalSnapshot Terminal { get; }
        public ImmutableArray<CommandFact> Commands { get; }
        // [Constraint] the lifecycle facts (the Deadline and boundary facts among them), so they are derived as trigger
        //   sources like commands.
        public ImmutableArray<LifecycleFact> Events { get; }
        // [Constraint] the frozen activation's lifecycle settings from the same settled snapshot as the facts above;
        //   its SoftFailureMaximum decides ContinuationThreshold. Required: no default is ever supplied in its place.
        public LifecycleSettings Settings { get; }
    }

    public sealed class ObligationView
    {
        public ObligationView(string executionId, long revision, ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<EvidenceGap> gaps, ImmutableArray<JobSummary> jobs, Handoff handoff, SampleSeriesReference series)
        { ExecutionId = executionId; Revision = revision; Producers = producers; Items = items; Gaps = gaps; Jobs = jobs; Handoff = handoff; Series = series; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public ImmutableArray<EvidenceGap> Gaps { get; }
        public ImmutableArray<JobSummary> Jobs { get; }
        public Handoff Handoff { get; }
        // [Constraint] the accepted resource series; null while no sample is stored.
        public SampleSeriesReference Series { get; }
    }

    // [Constraint] the store's own observation of one accepted payload, made for this decision. Present: read with its
    //   recorded length and digest. Retired: its deletion is already established (not read). ConfirmedAbsent: a
    //   successful read of this execution's payload store found no such file. ConfirmedMismatch: the file was read and
    //   its length or digest differs. Unreadable: the read itself failed or expired; this proves nothing about the
    //   payload.
    public enum PayloadAssessment { Present, Retired, ConfirmedAbsent, ConfirmedMismatch, Unreadable }

    // [Constraint] the store's observation of the view's pinned series (its exact count, chain digest and revision):
    //   Present only when that accepted prefix was verified; ConfirmedAbsent or ConfirmedMismatch from a successful
    //   read; Unreadable for a failed, expired or uncertain read. Trailing bytes past the pinned end never count.
    public enum SeriesAssessment { Present, ConfirmedAbsent, ConfirmedMismatch, Unreadable }

    public sealed class PayloadCheck
    {
        public PayloadCheck(EvidenceReference item, PayloadAssessment assessment) { Item = item; Assessment = assessment; }
        public EvidenceReference Item { get; }
        public PayloadAssessment Assessment { get; }
    }
}
