//◆ Scope: Record live commands, observations and a caller-proposed terminal in one Commands course.
//◆ Best-known arts: idempotent append; capability segregation; atomic compare-and-set.
//◇ Minimal sufficiency: the record latches the first terminal but never duplicates outcome classification.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    //◆ Invariant:    A Commands stream whose head states a retained format takes no authored command row. Admission,
    //◆               issuance, result and uncertainty answer Refused with Invalid and append nothing, for a retained
    //◆               admission as much as for a new one, while that stream's own rows stay readable and its lawful
    //◆               format-compatible recovery writes continue. A refused issuance authorizes no effect, so a
    //◆               retained course dispatches no browser action.
    public interface IRecordCommands : IEffectAuthorization
    {
        //◆ Invariant:    Only flushed bytes are acknowledged. Exact canonical retries converge, changed payloads
        //◆               conflict and admitted I/O may answer Uncertain.
        FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut, CancellationToken cancellation);
        //◆ Precondition: An authored admission requires this course's Commands stream to state the current write
        //◆               format. A current-format recovery course may admit, which is how a repaired course
        //◆               resumes; new authored work otherwise reaches Record through the live execution route.
        CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    A result and its first terminal latch commit together. The terminal's Command basis names this
        //◆               admission identity.
        //◆ Precondition: Every result requires its own admission. AttemptId names the recorded issuance when present. A
        //◆               read-only, local or not-started result without an issuance supplies no attempt.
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
        FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut, CancellationToken cancellation);
        FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation);
    }
}
