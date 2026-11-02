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
        public static IRunControl Create(StorageRoot root,
            ILineExecution lines,
            IRecordControl record,
            IRecordCommands commands,
            IRecordRead read,
            IExecutionOutcomeRules outcomes, IPolicyResolutionRead policy, IBrowserSessions sessions,
            IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff, IWorkKick kick,
            IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation,
            TimeProvider time)
        { throw new System.NotImplementedException(); }
    }
}
