// ◆ Admitted, Issued, Completed or Uncertain; fresh issuance only; first result wins; exact retry by meaning.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    internal sealed class CommandStages : ICommandRules
    {
        public CommandDecision Admit(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started) { throw new NotImplementedException(); }
        public CommandDecision Issue(CommandsView commands, CutView cut, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual) { throw new NotImplementedException(); }
        public CommandDecision Complete(CommandsView commands, CommandReference command, string attemptId, ObjectiveResult result) { throw new NotImplementedException(); }
        public CommandDecision MarkUncertain(CommandsView commands, CommandReference command, string attemptId, UncertaintyKind kind) { throw new NotImplementedException(); }
    }
}
