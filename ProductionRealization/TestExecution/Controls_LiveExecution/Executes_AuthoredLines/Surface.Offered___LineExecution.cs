//◆ Run one authored line and retain only its original unsettled facts until recorded.
//◆ Best-known arts: idempotent request handling; immutable observed facts; separation of effect and settlement.
//◇ Minimal sufficiency: one line and its original owed values; no work registry or replay queue.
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
namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public interface ILineExecution
    {
        //◆ The original execution cut independently bounds every provider dispatch and poll, even if its callback is
        //◆ late.
        //◆ The lifecycle sink owns all policy and atomic commits; this unit retains only its original raw unsettled
        //◆ values.
        //◆ Only an equal binding and complete authored value reuses its answer; changed payload under its ID conflicts.
        //◆ An exact re-ask makes no new proposal; any current terminal makes returned control Stop.
        LineAnswer Run(ExecutionBinding binding,
            string requestId,
            AuthoredLine line,
            ClockReading arrival,
            MonotonicCut executionCut,
            ILineFactRecording facts, CancellationToken cancellation);
        OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation);
        CommandReference AttributedCommand(long lossSequence);
    }
}
