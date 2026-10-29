// ◆ Derives complete bounded inputs from test-owned committed values, then calls the actual fold and outcome rules.
using System;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome
{
    internal sealed class OutcomeCase
    {
        private readonly IOutcomeRules _rules;
        internal OutcomeCase(IOutcomeRules rules) { _rules = rules; }

        internal EndingDecision OnResult(OutcomeEndingInputs ending, OutcomeCommandInputs commands, CommandAdmission admission, ObjectiveResult result, LifecycleSettings settings)
        { return _rules.OnResult(Ending(ending, null), Commands(commands, admission.Reference.Sequence, null), admission, result, settings); }

        internal EndingDecision OnLifecycle(OutcomeEndingInputs ending, OutcomeCommandInputs commands, LifecycleFact fact, GrantPurpose purpose)
        { return _rules.OnLifecycle(Ending(ending, fact), Commands(commands, null, fact), fact, purpose); }

        internal EndingDecision OnLiveAuthorityEnded(OutcomeEndingInputs ending, OutcomeCommandInputs commands, LiveTenureView tenure)
        { return _rules.OnLiveAuthorityEnded(Ending(ending, null), Commands(commands, null, null), tenure); }

        internal EndingDecision OnRecordingClosed(OutcomeEndingInputs ending, ObservationTime observed)
        { return _rules.OnRecordingClosed(Ending(ending, null), observed); }

        private CommandOutcomeView Commands(OutcomeCommandInputs input, long? excluded, LifecycleFact proposed)
        {
            CommandOutcome resolved = null;
            ObservedSession ended = null;
            if (!input.Commands.IsDefault)
            foreach (CommandOutcome command in input.Commands)
            {
                if (proposed != null && SameReference(command.Reference, proposed.Command)) resolved = command;
                if (proposed != null && proposed.Session != null && command.EndedSession != null
                    && string.Equals(proposed.Session.SessionId, command.EndedSession.SessionId)
                    && proposed.Session.Occurrence == command.EndedSession.Occurrence) ended = command.EndedSession;
            }
            CommandOutcomeView folded = new CommandOutcomeView(false, excluded, 0, false, false, false, false, resolved, ended);
            if (!input.Commands.IsDefault)
            foreach (CommandOutcome command in input.Commands)
                folded = _rules.ObserveCommand(folded, new CommandDisposition(command.Sequence, command.Classification, command.Stage,
                    command.ResultKind, command.SoftFailureCount, command.Uncertainty));
            return new CommandOutcomeView(!input.Commands.IsDefault, excluded, folded.PriorSoftFailureCount, folded.SelectedCompleted,
                folded.SupportedFailure, folded.UnresolvedWithoutProviderLoss, folded.Prevented, resolved, ended);
        }

        private static EndingView Ending(OutcomeEndingInputs input, LifecycleFact proposed)
        {
            LifecycleFact first = null;
            ObservedEffect? cleanup = null;
            bool deadline = false, participant = false;
            if (!input.Events.IsDefault)
            foreach (LifecycleFact fact in input.Events)
            {
                if (fact == null) continue;
                if (proposed != null && first == null && string.Equals(fact.Identity, proposed.Identity)) first = fact;
                if (fact.Kind == LifecycleFactKind.Cleanup) cleanup = fact.Effect;
                if (fact.Kind == LifecycleFactKind.Deadline) deadline = true;
                if (proposed != null && fact.Kind == LifecycleFactKind.Participant && SameProcess(fact.Participant, proposed.Participant)) participant = true;
            }
            return new EndingView(input.ExecutionId, input.Revision, input.HighWater, !input.Events.IsDefault, first, cleanup,
                deadline, proposed == null ? null : proposed.Participant, participant, input.Terminal, input.Closure);
        }

        private static bool SameReference(CommandReference a, CommandReference b)
        { return a != null && b != null && string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence; }

        private static bool SameProcess(ParticipantIdentity a, ParticipantIdentity b)
        { return a == null || b == null ? a == null && b == null : a.Pid == b.Pid && a.StartTime.UtcTicks == b.StartTime.UtcTicks && string.Equals(a.Role, b.Role); }
    }
}
