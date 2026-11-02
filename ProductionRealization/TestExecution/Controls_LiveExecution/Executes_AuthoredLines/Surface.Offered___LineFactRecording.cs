//◆ Submit one line's original facts to the lifecycle's sole policy and atomic command-commit owner.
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
        //◆ Lifecycle settles its exact pending write before this new request; no re-proposal after an unknown reply.
        CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation);
        //◆ These inputs remain raw and frozen; Lifecycle retains the complete derived Commands payload and decision.
        CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            MonotonicCut cut, CancellationToken cancellation);
        CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer RecordParticipant(LifecycleFact participant, MonotonicCut cut, CancellationToken cancellation);
        //◆ Unlike every other member here, this appends no durable fact and promises no journal: it only updates
        //◆ the owner's transient last-fault snapshot, acquires no write slot and raises no ordinary fault itself.
        void RememberFault(Exception error, LifecycleFaultStep? step);
    }
}
