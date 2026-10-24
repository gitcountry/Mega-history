// ◆ The Commands-section change; its constructor is called only by this unit.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    public enum DecisionKind { Proposed, NoChange, Refused }

    public sealed class CommandsProposal
    {
        internal CommandsProposal(CommandFact replacement, long newHighWater) { Replacement = replacement; NewHighWater = newHighWater; }
        public CommandFact Replacement { get; }
        public long NewHighWater { get; }
    }

    public sealed class CommandDecision
    {
        internal CommandDecision(DecisionKind kind, CommandsProposal proposal, CommandFact existing, RefusalExplanation refusal) { Kind = kind; Proposal = proposal; Existing = existing; Refusal = refusal; }
        public DecisionKind Kind { get; }
        public CommandsProposal Proposal { get; }
        public CommandFact Existing { get; }
        public RefusalExplanation Refusal { get; }
    }
}
