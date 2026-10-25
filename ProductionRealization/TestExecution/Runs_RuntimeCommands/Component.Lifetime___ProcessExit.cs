// ◆ Keeps a process root alive through its ordered physical retirement, including operator-output tails.
using System;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class ProcessExit : IProcessExit
    {
        // [Constraint] Private mechanical retry pace, not a PRODUCT setting or a native-completion deadline.
        private static readonly TimeSpan RetryPace = TimeSpan.FromMilliseconds(1000);
        internal ProcessExit(ProcessExitKind kind, IScriptServer server, IKickRetirement kick,
            IOwnedProcessesRetirement processes, IVideoRetirement video, IQualificationRetirement qualification,
            IOperatorOutputFile output, TimeProvider time, TimeSpan attemptBudget, Action<string> report)
        { throw new NotImplementedException(); }
        public void AwaitRetired() { throw new NotImplementedException(); }
    }
}
