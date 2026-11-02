//◆ Select one runtime mode, read deployment and hand it to its exact composed root.
//◆ Best-known arts: composition root; explicit startup boundary.
//◇ Minimal sufficiency: one executable selects the required modes without another host service.
using System;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class RuntimeCommandEntry
    {
        //◆ Main selects TimeProvider.System once; malformed startup refuses before native admission or root
        //◆ construction.
        private static int Main(string[] arguments)
        { throw new NotImplementedException(); }
        //◆ A producing mode acquires its clock namespace once through the native source, never from configuration.
        internal static int Run(string[] arguments, TimeProvider time)
        { throw new NotImplementedException(); }
        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths)
        { throw new NotImplementedException(); }
        private static int RunLive(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        { throw new NotImplementedException(); }
        private static int RunWorker(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        { throw new NotImplementedException(); }
        private static int RunRecovery(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        { throw new NotImplementedException(); }
        private static int RunReview(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time)
        { throw new NotImplementedException(); }
        private static int RunFinalWait(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time)
        { throw new NotImplementedException(); }
    }
}
