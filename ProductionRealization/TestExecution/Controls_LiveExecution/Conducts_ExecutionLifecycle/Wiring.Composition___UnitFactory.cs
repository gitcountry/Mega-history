//◆ Construct the live lifecycle with one owned deadline and the original execution record ports.
//◆ Best-known arts: composition root; dependency inversion; explicit ownership.
//◇ Minimal sufficiency: no separate grant authority or background completion enters foreground release.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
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
        //◆ captureFacts is the Evidence append stream of the SAME record course as record/commands/read: session
        //◆ diagnostics are kept in their own slot on that one course, never in a second store of their own.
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
