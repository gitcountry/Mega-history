//◆ Scope:        Records the actual split issuance arguments observed by the Browser Unit's scripted port.
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class RecordedEffectIssue
    {
        internal RecordedEffectIssue(CommandReference command, OperationBinding actual, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut)
        { Command = command; Actual = actual; AttemptId = attemptId; Reason = reason; Justification = justification; Cut = cut; }
        internal CommandReference Command { get; }
        internal OperationBinding Actual { get; }
        internal string AttemptId { get; }
        internal EffectReason Reason { get; }
        internal string Justification { get; }
        internal MonotonicCut Cut { get; }
    }
}
