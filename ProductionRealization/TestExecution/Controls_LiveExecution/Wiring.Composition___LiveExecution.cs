//◆ Scope:        Composes foreground execution with narrow record ports, capture, browser and recovery settlement.
//◆ Best-known arts: composition root; single policy owner; capability segregation.
//◇ Minimal sufficiency: one immutable root and original clock replace holder, epoch and catalog configuration.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecution.Controls_LiveExecution
{
    public static class LiveExecutionBox
    {
        //◆ Precondition: captureFacts is the same record course's Evidence append port. Lifecycle uses it for
        //◆               session-time console and page-error observations, with no undeclared writer.
        public static IRunControl Create(StorageRoot root, TimeProvider time, IRecordControl record,
            IRecordCommands commands, IRecordCapture captureFacts, IRecordRead read,
            IExecutionOutcomeRules outcomes, IPolicyResolutionRead policy,
            IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff,
            IWorkKick kick, IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation)
        {
            var lines = Executes_AuthoredLines.UnitFactory.Create(read, sessions, effects, capture, time);
            return Conducts_ExecutionLifecycle.UnitFactory.Create(root, lines, record, commands, captureFacts, read,
                outcomes, policy, sessions, effects, capture, handoff, kick, processes, processRead, observation,
                time);
        }
    }
}
