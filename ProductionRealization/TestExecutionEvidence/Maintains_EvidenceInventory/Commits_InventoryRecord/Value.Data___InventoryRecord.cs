// ◆ The inventory's private durable representation; rule views are built from it.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal sealed class InventoryRecord
    {
        internal InventoryRecord(ExecutionBinding binding, long revision, ImmutableArray<ProducerSummary> producers, ImmutableArray<ItemSummary> items, ImmutableArray<ItemQualification> qualifications, ImmutableArray<EvidenceGap> gaps, int samples, ImmutableArray<JobSummary> jobs, Handoff handoff, SourceManifest seal, ImmutableArray<CleanupDuty> cleanup)
        { Binding = binding; Revision = revision; Producers = producers; Items = items; Qualifications = qualifications; Gaps = gaps; Samples = samples; Jobs = jobs; Handoff = handoff; Seal = seal; Cleanup = cleanup; }
        internal ExecutionBinding Binding { get; }
        internal long Revision { get; }
        internal ImmutableArray<ProducerSummary> Producers { get; }
        internal ImmutableArray<ItemSummary> Items { get; }
        // [Constraint] for each accepted item, the qualification identity its acceptance returned (REQ-011 O74: the
        //   record binds the bytes to their representation and rule), persisted unchanged and never re-derived.
        internal ImmutableArray<ItemQualification> Qualifications { get; }
        internal ImmutableArray<EvidenceGap> Gaps { get; }
        internal int Samples { get; }
        internal ImmutableArray<JobSummary> Jobs { get; }
        internal Handoff Handoff { get; }
        // [Constraint] the immutable sealed source, written once by the seal commit and never changed by any later
        //   commit (cleanup, retirement or job progress after the seal change other sections only).
        internal SourceManifest Seal { get; }
        // [Constraint] the auxiliary cleanup duties, open and done; they survive restart and are read by the census
        //   through EvidenceSnapshot.Cleanup.
        internal ImmutableArray<CleanupDuty> Cleanup { get; }
    }

    // [Constraint] the identity Qualifies_EvidenceBytes returned for one item's accepted bytes: the item, its candidate
    //   kind (this box's own enum, so the record never depends on the provider's enum layout) and the returned RuleId,
    //   which already carries its version.
    internal sealed class ItemQualification
    {
        internal ItemQualification(string itemId, CandidateKind kind, string ruleId) { ItemId = itemId; Kind = kind; RuleId = ruleId; }
        internal string ItemId { get; }
        internal CandidateKind Kind { get; }
        internal string RuleId { get; }
    }
}
