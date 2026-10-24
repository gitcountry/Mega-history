// ◆ Immutable observed startup facts, never a live State reference or admission permission.
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal enum StartupStage { Acquired, Prepared, ActivationDurable, Complete }

    // [Constraint] RunStanding creates one consistent snapshot under its own memory gate. DeadlineHeld is explicit
    //   because the deadline can be held while Stage is still Acquired; default cut never means both missing and
    //   actually expired. Inputs is null until held. Prepared or later implies deadline and inputs held. Retries retain
    //   their semantic facts, original grant, policy, observed time and execution deadline; a new caller operation cut
    //   is only a retry envelope.
    internal sealed class StartupStanding
    {
        internal StartupStanding(ExecutionBinding binding, WriterGrant grant, ProcessRef runner, bool deadlineHeld, MonotonicCut deadlineCut, ActivateRequest inputs, StartupStage stage)
        { Binding = binding; Grant = grant; Runner = runner; DeadlineHeld = deadlineHeld; DeadlineCut = deadlineCut; Inputs = inputs; Stage = stage; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal ProcessRef Runner { get; }
        internal bool DeadlineHeld { get; }
        internal MonotonicCut DeadlineCut { get; }
        internal ActivateRequest Inputs { get; }
        internal StartupStage Stage { get; }
    }
}
