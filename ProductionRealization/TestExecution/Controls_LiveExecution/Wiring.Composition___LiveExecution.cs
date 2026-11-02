//◆ Compose foreground execution with narrow record ports, capture, browser and recovery settlement.
//◆ Best-known arts: composition root; single policy owner; capability segregation.
//◇ Minimal sufficiency: one immutable root and original clock replace holder, epoch and catalog configuration.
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

using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecution.Controls_LiveExecution
{
    public static class LiveExecutionBox
    {
        public static IRunControl Create(StorageRoot root, TimeProvider time, IRecordControl record,
            IRecordCommands commands, IRecordRead read, IExecutionOutcomeRules outcomes, IPolicyResolutionRead policy,
            IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, ILiveHandoff handoff,
            IWorkKick kick, IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation)
        { throw new System.NotImplementedException(); }
    }
}
