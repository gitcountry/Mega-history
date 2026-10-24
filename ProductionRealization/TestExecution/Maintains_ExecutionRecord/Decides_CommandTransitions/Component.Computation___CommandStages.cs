// ◆ Admitted, Issued, Completed or Uncertain; fresh issuance only; first result wins; exact retry by meaning.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    // [Constraint] an established Completed or Uncertain fact answers NoChange before the recording-closed check, so an
    //   exact retry after closure still finds its fact (ICommandRules, CloseCommandRecording). A repeat attempt on an
    //   Issued command is Proposed only with reason ConclusiveBeforeEffect or ProvenIdempotent and a recorded
    //   justification (REQ-021).
    internal sealed class CommandStages : ICommandRules
    {
        public CommandDecision Admit(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started)
        {
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            return AdmitFresh(commands, cut, meaning, classification, started);
        }

        public CommandDecision Issue(CommandsView commands, CutView cut, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual)
        {
            CommandFact fact = Find(commands, command);
            if (fact == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : RefusalExplanation.Invalid);
            if (fact.Stage == CommandStage.Completed || fact.Stage == CommandStage.Uncertain) return Existing(fact);
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (string.IsNullOrEmpty(attemptId) || !NeedsEffect(fact.Admission.Meaning.Intent)) return Refuse(RefusalExplanation.Invalid);
            if (!Matches(fact.Admission.Meaning, actual)) return Refuse(RefusalExplanation.OperationMismatch);
            if (fact.Stage == CommandStage.Issued)
            {
                if (string.Equals(fact.Issuance.AttemptId, attemptId)) return Existing(fact);
                bool justified = (reason == EffectReason.ConclusiveBeforeEffect || reason == EffectReason.ProvenIdempotent) && !string.IsNullOrEmpty(justification);
                if (!justified) return Refuse(RefusalExplanation.Invalid);
            }
            EffectIssuance issuance = new EffectIssuance(attemptId, reason, justification, commands.Revision + 1);
            return Replace(commands, new CommandFact(fact.Admission, CommandStage.Issued, issuance, null, UncertaintyKind.None, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
        }

        public CommandDecision Complete(CommandsView commands, CommandReference command, string attemptId, ObjectiveResult result)
        {
            CommandFact fact = Find(commands, command);
            if (fact == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : RefusalExplanation.Invalid);
            if (fact.Stage == CommandStage.Completed || fact.Stage == CommandStage.Uncertain) return Existing(fact);
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (result == null) return Refuse(RefusalExplanation.Invalid);
            if (NeedsEffect(fact.Admission.Meaning.Intent))
            {
                if (fact.Stage != CommandStage.Issued || !string.Equals(fact.Issuance.AttemptId, attemptId)) return Refuse(RefusalExplanation.Invalid);
            }
            else if (fact.Stage != CommandStage.Admitted || attemptId != null) return Refuse(RefusalExplanation.Invalid);
            return Replace(commands, new CommandFact(fact.Admission, CommandStage.Completed, fact.Issuance, result, fact.Uncertainty, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
        }

        public CommandDecision MarkUncertain(CommandsView commands, CommandReference command, string attemptId, UncertaintyKind kind)
        {
            CommandFact fact = Find(commands, command);
            if (fact == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : RefusalExplanation.Invalid);
            if (fact.Stage == CommandStage.Completed || fact.Stage == CommandStage.Uncertain) return Existing(fact);
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (kind == UncertaintyKind.None || fact.Stage != CommandStage.Issued || !string.Equals(fact.Issuance.AttemptId, attemptId)) return Refuse(RefusalExplanation.Invalid);
            return Replace(commands, new CommandFact(fact.Admission, CommandStage.Uncertain, fact.Issuance, null, kind, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
        }

        private static CommandDecision AdmitFresh(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started) { throw new NotImplementedException(); }

        private static CommandFact Find(CommandsView commands, CommandReference command)
        {
            if (!string.Equals(command.ExecutionId, commands.ExecutionId)) return null;
            for (int i = 0; i < commands.Facts.Length; i++)
            {
                CommandFact fact = commands.Facts[i];
                if (string.Equals(fact.Admission.Reference.AdmissionId, command.AdmissionId)) return fact;
            }
            return null;
        }

        // [Constraint] read-only verification and waits and the local timeout settings need no provider effect, so they
        //   complete with a null attempt (ICommandRules).
        private static bool NeedsEffect(CommandIntent intent)
        {
            return intent != CommandIntent.SetOperationTimeout && intent != CommandIntent.ResetOperationTimeout
                && intent != CommandIntent.VerifyProperty && intent != CommandIntent.VerifyCollection
                && intent != CommandIntent.WaitCondition;
        }

        private static bool Matches(ProtectedCommandMeaning admitted, OperationBinding actual)
        {
            return admitted.Intent == actual.Intent
                && string.Equals(admitted.SessionId, actual.SessionId)
                && string.Equals(admitted.OriginalTarget, actual.AuthoredTarget)
                && string.Equals(admitted.ProtectedInputDigest, actual.ProtectedInputDigest);
        }

        private static CommandDecision Replace(CommandsView commands, CommandFact replacement)
        {
            return new CommandDecision(DecisionKind.Proposed, new CommandsProposal(replacement, commands.HighWater), null, RefusalExplanation.None);
        }

        private static CommandDecision Existing(CommandFact fact)
        {
            return new CommandDecision(DecisionKind.NoChange, null, fact, RefusalExplanation.None);
        }

        private static CommandDecision Refuse(RefusalExplanation why)
        {
            return new CommandDecision(DecisionKind.Refused, null, null, why);
        }
    }
}
