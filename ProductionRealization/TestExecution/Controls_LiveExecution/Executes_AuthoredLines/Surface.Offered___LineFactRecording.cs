//◆ Scope:        Receives a line's original facts at the lifecycle's sole policy and atomic commit boundary.
//◆ Best-known arts: producer-declared sink; single policy owner; immutable retry values.
//◇ Minimal sufficiency: a narrow received sink replaces a second line-side counter, terminal state or record writer.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public interface ILineFactRecording
    {
        //◆ Duty:
        //◆   When:       A new admission is offered.
        //◆   Actor:      Lifecycle.
        //◆   Do:         Settle the exact pending write first and keep the original proposal when its reply was
        //◆               unknown.
        CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    The line's inputs remain raw and frozen. Lifecycle retains the complete derived Commands
        //◆               payload and decision.
        CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            MonotonicCut cut, CancellationToken cancellation);
        CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordParticipant(LifecycleFact participant, MonotonicCut cut, CancellationToken cancellation);
        //◆ Scope:
        //◆   Owns:       Updates the transient last-fault snapshot.
        //◆   Excludes:   Durable append, journal, write slot or an ordinary fault raised by this call.
        void RememberFault(Exception error, LifecycleFaultStep? step);
    }
}
