//◆ Scope: Runs one authored line and retains its original unsettled facts until recorded.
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
        //◆   Covers:     One current request, one last answer and the original raw unsettled facts. The lifecycle sink
        //◆               owns policy and atomic commits.
        //◆   Excludes:   Replay of an older request.
        //◆ Duty:
        //◆   When:       A caller repeats a request ID.
        //◆   Actor:      Line owner.
        //◆   Do:         Refuse changed binding or frozen authored meaning. Resume the original work for an exact
        //◆               pending request. Reuse a settled answer without replay. Lifecycle presents any current
        //◆               accepted terminal.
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
        //◆ BoundInference:
        //◆   From:       Attribution lookup for one loss sequence.
        //◆   Warrants:   A returned command’s provider answer named the loss. Null means the one retained pair has no
        //◆               match. A throw means lookup was unavailable.
        //◆   LeavesOpen: Historical attribution beyond the retained pair.
        //◆ Invariant:    Lookup returns a coherent pair without waiting or side effects, including inside a call the
        //◆               line owner made.
        CommandReference AttributedCommand(long lossSequence);
    }
}
