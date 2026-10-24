// ◆ The Ending-section change and the classification answer; constructed only by this unit.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    public enum EndingDecisionKind { Proposed, NoChange, Refused }

    public sealed class EndingProposal
    {
        internal EndingProposal(LifecycleFact appended, TerminalSnapshot elected, CommandRecordingClosure closure) { Appended = appended; Elected = elected; Closure = closure; }
        public LifecycleFact Appended { get; }
        public TerminalSnapshot Elected { get; }
        public CommandRecordingClosure Closure { get; }
    }

    public sealed class EndingDecision
    {
        internal EndingDecision(EndingDecisionKind kind, EndingProposal proposal, ContinuationKind continuation, int softFailureCount, RefusalExplanation refusal)
        { Kind = kind; Proposal = proposal; Continuation = continuation; SoftFailureCount = softFailureCount; Refusal = refusal; }
        public EndingDecisionKind Kind { get; }
        public EndingProposal Proposal { get; }
        public ContinuationKind Continuation { get; }
        public int SoftFailureCount { get; }
        public RefusalExplanation Refusal { get; }
    }

    public sealed class ClassificationDecision
    {
        internal ClassificationDecision(bool accepted, EffectiveClassification classification) { Accepted = accepted; Classification = classification; }
        public bool Accepted { get; }
        public EffectiveClassification Classification { get; }
    }
}
