//◆ Scope:        Runs one authored line and retains its original unsettled facts until recorded.
//◆ Best-known arts: idempotent request handling; immutable observed facts; separation of effect and settlement.
//◇ Minimal sufficiency: one line and its original owed values; no work registry or replay queue.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

using Mega.TestExecution.Observes_HostMachine;
namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public interface ILineExecution
    {
        //◆ Invariant:    The original execution cut bounds every provider dispatch and poll, even when its callback is
        //◆               late.
        //◆ Scope:
        //◆   Owns:       One current request, one last answer and the original raw unsettled facts. The lifecycle sink
        //◆               owns policy and atomic commits.
        //◆   Excludes:   Replay of an older request.
        //◆ Duty:
        //◆   When:       A caller repeats a request ID.
        //◆   Actor:      Line owner.
        //◆   Do:         Reuse the answer only for the same binding and complete authored value. Conflict on changed
        //◆               payload. An exact re-ask proposes no fresh facts and returns Stop if a terminal now exists.
        //◆ Invariant:
        //◆   Holds:      The first supplied recording sink receives the request's original proposal and facts.
        //◆   While:      That proposal or any of those facts remain unsettled.
        LineAnswer Run(ExecutionBinding binding,
            string requestId,
            AuthoredLine line,
            ClockReading arrival,
            MonotonicCut executionCut,
            ILineFactRecording facts, CancellationToken cancellation);
        OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation);
        //◆ Meaning:
        //◆   From:       An attribution lookup for one loss sequence.
        //◆   Warrants:   A returned command's own provider answer named that loss. Null means no association is
        //◆               established in the one retained pair. A later pair displaces the earlier one.
        //◆   Excludes:   Null proves no historical absence. An exception is an unavailable lookup.
        //◆ Invariant:    Lookup returns a coherent pair without waiting or side effects, including inside a call the
        //◆               line owner made.
        CommandReference AttributedCommand(long lossSequence);
    }
}
