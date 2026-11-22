//◆ Scope: Bind a closed policy's exact failure or uncertainty to existing NormalEnd fields without changing its cutoff.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal static class ResponsePolicyEnding
    {
        internal static LifecycleFact Bind(LifecycleFact cause, ResponsePolicyClosure reading, string executionId)
        {
            if (cause == null || reading == null) return null;
            if (cause.Kind != LifecycleFactKind.NormalEnd) return cause;
            ObservedEffect effect = ObservedEffect.Unknown;
            ObservedSession session = null;
            if ((reading.Kind == ResponsePolicyClosureKind.Closed
                || reading.Kind == ResponsePolicyClosureKind.Unprofiled) && reading.FirstFault == null)
                effect = ObservedEffect.None;
            else if (reading.Kind == ResponsePolicyClosureKind.Fault && reading.FirstFault?.Session != null)
            {
                SessionRef exact = reading.FirstFault.Session;
                if (string.Equals(exact.ExecutionId, executionId, StringComparison.Ordinal)
                    && !string.IsNullOrEmpty(exact.SessionId) && exact.Occurrence > 0)
                {
                    effect = ObservedEffect.Failed;
                    session = new ObservedSession(exact.SessionId, exact.Occurrence);
                }
            }
            return new LifecycleFact(cause.Identity, cause.Kind, cause.Boundary, cause.Observation, effect,
                cause.Delivery, cause.ParticipantId, cause.Participant, cause.Command, cause.Observed,
                cause.Source, cause.OwnClosureBegan, cause.ClosureScope, cause.ClosureTarget, session, cause.Revision);
        }
    }
}
