//◆ Scope:        Close Evidence before releasing Commands exclusion, preserving every actually acting native operation.
//◆ Best-known arts: owner-driven shutdown; reverse acquisition order; join before resource release.
//◇ Minimal sufficiency: one explicit retirement course replaces epoch grants and a separate cleanup registry.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class RecordRetirement : IRecordRetirement
    {
        //◆ Duty:
        //◆   Actor:      Record retirement.
        //◆   Do:         Close Evidence and establish the end of its native custody before releasing Commands
        //◆               exclusion.
        //◆ Meaning:
        //◆   From:       Owed native work.
        //◆   Warrants:   The still-acting file remains owned and no further handle is released. A file never opened
        //◆               needs no close.
        public RecordCloseAnswer Close(IRecordFile commands, IRecordFile evidence, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ReaderCloseAnswer evidenceClose = evidence == null
                ? new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None)
                : evidence.Close(cut, cancellation);
            if (evidenceClose.Status != ReaderCloseStatus.Retired)
                return new RecordCloseAnswer(false, false, evidenceClose.Fault);
            ReaderCloseAnswer commandsClose = commands == null
                ? new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None)
                : commands.Close(cut, cancellation);
            bool commandsClosed = commandsClose.Status == ReaderCloseStatus.Retired;
            return new RecordCloseAnswer(commandsClosed, true,
                commandsClosed ? RecordFault.None : commandsClose.Fault);
        }
    }
}
