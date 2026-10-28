// ◆ Construction surface of unit Conducts_ExecutionLifecycle (box Controls_LiveExecution): inert wiring of its own
//   components and Adapters.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] used only by Controls_LiveExecution's box composition (boundary guard MEGA003); each call builds new
    //   instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the execution lifecycle, offered as the box's run control, with its two wake Lifetimes
        //   constructed here and received.
        public static IRunControl Create(ILineExecution lines, IExecutionAuthority authority, IExecutionActivation activation, IExecutionHistoryRecord history, IExecutionRead read, IPolicyResolutionRead policy, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff, IWorkKick kick, IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation, string holder, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget)
        {
            return new ExecutionLifecycle(lines, authority, activation, history, read, policy, sessions, effects, capture, handoff, kick, processes, processRead, observation, new ExecutionDeadline(time), new OwedEndingProgress(time), holder, time, readPageBudget, readWorkBudget);
        }
    }
}
