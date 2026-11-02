//◆ Record live commands, observations and a caller-proposed terminal in one Commands course.
//◆ Best-known arts: idempotent append; capability segregation; atomic compare-and-set.
//◇ Minimal sufficiency: the record latches the first terminal but never duplicates outcome classification.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordCommands : IEffectAuthorization
    {
        //◆ Acknowledge only flushed bytes; exact canonical retries converge, mismatches conflict, admitted I/O may be
        //◆ Uncertain.
        FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut, CancellationToken cancellation);
        CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation);
        //◆ The fact and first terminal latch commit atomically; Basis.Command names its AdmissionId.
        CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation,
            int softFailureCount,
            TerminalProposal terminal,
            MonotonicCut cut,
            CancellationToken cancellation);
        CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId, UncertaintyKind uncertainty,
            CommandObservations observations,
            ContinuationKind continuation,
            int softFailureCount,
            TerminalProposal terminal,
            MonotonicCut cut,
            CancellationToken cancellation);
        FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation);
        //◆ Preserve the sealed close/loss diagnostic tail with unknown activity; never fabricate a command owner.
        FactWriteAnswer RecordUnassignedDiagnostics(UnassignedDiagnostics diagnostics,
            MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation);
    }
}
