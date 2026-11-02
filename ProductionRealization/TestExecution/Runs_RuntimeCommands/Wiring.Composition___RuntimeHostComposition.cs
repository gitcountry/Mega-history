//◆ Construct exactly the capabilities and retirement owners each process mode can reach.
//◆ Best-known arts: composition root; least authority; explicit resource ownership.
//◇ Minimal sufficiency: read roots receive no writer, encoder, qualification or process-control capability.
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
    internal sealed class LiveRoot
    {
        public LiveRoot(
            IRunControl run,
            IScriptServer server,
            IProcessExit exit)
        {
            Run = run;
            Server = server;
            Exit = exit;
        }
        public IRunControl Run { get; }
        public IScriptServer Server { get; }
        public IProcessExit Exit { get; }
    }
    internal sealed class WorkerRoot
    {
        public WorkerRoot(
            IWorkDispatch dispatch,
            IProcessExit exit)
        {
            Dispatch = dispatch;
            Exit = exit;
        }
        public IWorkDispatch Dispatch { get; }
        public IProcessExit Exit { get; }
    }
    internal sealed class RecoveryRoot
    {
        public RecoveryRoot(
            IWorkKick kick,
            IProcessExit exit)
        {
            Kick = kick;
            Exit = exit;
        }
        public IWorkKick Kick { get; }
        public IProcessExit Exit { get; }
    }
    internal sealed class ReviewRoot
    {
        public ReviewRoot(
            IRecordRead record,
            ILocateExecutions locate,
            IReviewRead read,
            IFinalWait wait,
            IReviewOutput output,
            IOperatorOutputFile outputFile,
            IProcessExit exit)
        {
            Record = record;
            Locate = locate;
            Read = read;
            Wait = wait;
            Output = output;
            OutputFile = outputFile;
            Exit = exit;
        }
        public IRecordRead Record { get; }
        public ILocateExecutions Locate { get; }
        public IReviewRead Read { get; }
        public IFinalWait Wait { get; }
        public IReviewOutput Output { get; }
        public IOperatorOutputFile OutputFile { get; }
        public IProcessExit Exit { get; }
    }
    internal static class RuntimeHostComposition
    {
        public static IClockContextSource CreateClockContextSource()
        { throw new NotImplementedException(); }
        public static IStartupPaths CreateStartupPaths(TimeProvider time)
        { throw new NotImplementedException(); }
        public static LiveRoot CreateLive(RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        { throw new NotImplementedException(); }
        public static WorkerRoot CreateWorker(RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        { throw new NotImplementedException(); }
        public static RecoveryRoot CreateRecovery(RuntimeDeployment deployment, TimeProvider time, Guid clockContext)
        { throw new NotImplementedException(); }
        public static ReviewRoot CreateReview(RuntimeDeployment deployment, TimeProvider time)
        { throw new NotImplementedException(); }
    }
}
