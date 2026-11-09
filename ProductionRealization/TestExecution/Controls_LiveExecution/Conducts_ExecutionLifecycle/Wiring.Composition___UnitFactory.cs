//◆ Scope:        Constructs the live lifecycle with one owned deadline and the original execution record ports.
//◆ Best-known arts: composition root; dependency inversion; explicit ownership.
//◇ Minimal sufficiency: no separate grant authority or background completion enters foreground release.
using System;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    public static class UnitFactory
    {
        //◆ Precondition: captureFacts belongs to the same course as record, commands and read. Session diagnostics keep
        //◆               a separate Evidence slot on that course.
        public static IRunControl Create(StorageRoot root,
            ILineExecution lines,
            IRecordControl record,
            IRecordCommands commands,
            IRecordCapture captureFacts,
            IRecordRead read,
            IExecutionOutcomeRules outcomes, IPolicyResolutionRead policy, IBrowserSessions sessions,
            IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff, IWorkKick kick,
            IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation,
            TimeProvider time)
        {
            return new ExecutionLifecycle(root, lines, record, commands, captureFacts, read, outcomes, policy,
                sessions, effects, capture, handoff, kick, processes, processRead, observation,
                new LiveDeadline(time), new LifecycleProgress(time), new LifecycleStanding(), time);
        }
    }
}
