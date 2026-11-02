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
        //◆ Lifetime: the supplied recording sink is retained past this call, until that request's own proposal and
        //◆ facts are settled, so one fact owner receives them; a later caller's sink does not replace it meanwhile.
        //◆ Scope: exactly one current request and one last answer are retained, so only the most recent request can
        //◆ be re-asked exactly; an older request id is not replayable from here.
        LineAnswer Run(ExecutionBinding binding,
            string requestId,
            AuthoredLine line,
            ClockReading arrival,
            MonotonicCut executionCut,
            ILineFactRecording facts, CancellationToken cancellation);
        OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation);
        //◆ The command this owner has positively established as the owner of that exact loss sequence, from that
        //◆ command's own provider answer naming it. Null means no such association is established in this owner's
        //◆ current bounded knowledge; it never asserts that no command was involved.
        //◆ Nonblocking and side-effect-free, so it is safe to ask from inside a call this owner made, and the
        //◆ returned sequence/command pair is always coherent. One established pair is retained, so an older
        //◆ sequence answers null once a later command's own answer names its own loss.
        //◆ An exception from here is an unknown-call fault, never a normal "unattributed" answer.
        CommandReference AttributedCommand(long lossSequence);
    }
}
