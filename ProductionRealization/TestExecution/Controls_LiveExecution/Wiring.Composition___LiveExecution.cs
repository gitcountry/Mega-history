// ◆ Box Controls_LiveExecution. Owns live control of one execution from activation to release: its lifecycle, the one
//   deadline and one authored line at a time. Hides activation and ending order, the deadline and the line protocol.
//   Changes for lifecycle or authored semantics.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Controls_LiveExecution
{
    // [Constraint] Does not own the record, write authority, browser mechanics or evidence. Construction is inert.
    public sealed class LiveExecutionOptions
    {
        // [Constraint] Holder: the live host's caller key for its Live acquisitions (see AcquireRequest); any
        //   per-instance key the entry supplies satisfies it, since ExecutionLifecycle is the only acquirer in the live
        //   host's process.
        public LiveExecutionOptions(string holder, TimeProvider time, ExecutionReadPageBudget readPageBudget, ExecutionReadWorkBudget readWorkBudget)
        { Holder = holder; Time = time; ReadPageBudget = readPageBudget; ReadWorkBudget = readWorkBudget; }
        public string Holder { get; }
        public TimeProvider Time { get; }
        public ExecutionReadPageBudget ReadPageBudget { get; }
        public ExecutionReadWorkBudget ReadWorkBudget { get; }
    }

    public static class LiveExecutionBox
    {
        public static IRunControl Create(LiveExecutionOptions options, ExecutionRecordOffer record, IExecutionAuthority authority, IPolicyResolutionRead policy, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, ExecutionObligationsOffer obligations, IOwnedProcessControl processes, IOwnedProcessRead processRead, IHostObservation observation)
        {
            TimeProvider time = options.Time;
            Executes_AuthoredLines.ILineExecution lines = Executes_AuthoredLines.UnitFactory.Create(record.History, record.Read, sessions, effects, capture, time, options.ReadPageBudget, options.ReadWorkBudget);
            return Conducts_ExecutionLifecycle.UnitFactory.Create(
                lines, authority, record.Activation, record.History, record.Read, policy,
                sessions, effects, capture, obligations.Handoff, obligations.Kick,
                processes, processRead, observation, options.Holder, time, options.ReadPageBudget, options.ReadWorkBudget);
        }
    }
}
