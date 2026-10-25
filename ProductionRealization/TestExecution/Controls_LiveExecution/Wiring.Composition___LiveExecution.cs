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
        public LiveExecutionOptions(string holder, TimeProvider time) { Holder = holder; Time = time; }
        public string Holder { get; }
        public TimeProvider Time { get; }
    }

    public static class LiveExecutionBox
    {
        public static IRunControl Create(LiveExecutionOptions options, ExecutionRecordOffer record, IExecutionAuthority authority, IPolicyResolutionRead policy, BrowserSessionsOffer browser, ICaptureControl capture, ExecutionObligationsOffer obligations, IOwnedProcessControl processes, IHostObservation observation)
        {
            TimeProvider time = options.Time;
            Executes_AuthoredLines.ILineExecution lines = Executes_AuthoredLines.UnitFactory.Create(record.History, record.Read, browser.Sessions, browser.Effects, capture, time);
            return Conducts_ExecutionLifecycle.UnitFactory.Create(
                lines, authority, record.Activation, record.History, record.Read, policy,
                browser.Sessions, browser.Effects, capture, obligations.Handoff, obligations.Kick,
                processes, observation, options.Holder, time);
        }
    }
}
