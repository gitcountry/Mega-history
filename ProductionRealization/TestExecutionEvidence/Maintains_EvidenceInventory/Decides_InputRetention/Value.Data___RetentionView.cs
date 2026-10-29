// ◆ Frozen inputs for retention, owned by this rule unit.
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_InputRetention
{
    public enum RemovalStatus { Absent, StillPresent, Unknown }

    // [Constraint] The store Adapter's own observation of one marked input after its delete returned: absence re-read,
    //   not assumed.
    public sealed class RemovalObservation
    {
        public RemovalObservation(EvidenceReference input, RemovalStatus status, long observedRevision) { Input = input; Status = status; ObservedRevision = observedRevision; }
        public EvidenceReference Input { get; }
        public RemovalStatus Status { get; }
        // [Constraint] the record revision, already holding the input's mark, under which the delete was made and its
        //   absence re-read: the observation is judged only against a view of exactly that revision.
        public long ObservedRevision { get; }
    }

    // [Constraint] these are the operation's requested identities, qualified at ExecutionId/Revision; Jobs is the
    //   requested completed-job subset, not a global census. PinFacts names each exact full input parent at that
    //   same revision. True is a qualified current nonterminal witness; false requires the complete unfiltered
    //   current job family and no relevant same-ItemId/full-reference contradiction. Omitted/null/unknown,
    //   duplicate or conflicting facts establish no negative. Pin membership retains the original ItemId law.
    public sealed class RetentionView
    {
        public RetentionView(string executionId, long revision, ImmutableArray<ItemSummary> items, ImmutableArray<JobSummary> jobs, ImmutableArray<ProducerSummary> producers, ImmutableArray<InputPinFacts> pinFacts)
        { ExecutionId = executionId; Revision = revision; Items = items; Jobs = jobs; Producers = producers; PinFacts = pinFacts; }
        public string ExecutionId { get; }
        public long Revision { get; }
        public ImmutableArray<ItemSummary> Items { get; }
        public ImmutableArray<JobSummary> Jobs { get; }
        public ImmutableArray<ProducerSummary> Producers { get; }
        public ImmutableArray<InputPinFacts> PinFacts { get; }
    }
}
