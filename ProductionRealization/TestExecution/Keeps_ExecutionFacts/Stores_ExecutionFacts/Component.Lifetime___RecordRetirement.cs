//◆ Close Evidence before releasing Commands exclusion, preserving every actually acting native operation.
//◆ Best-known arts: owner-driven shutdown; reverse acquisition order; join before resource release.
//◇ Minimal sufficiency: one explicit retirement course replaces epoch grants and a separate cleanup registry.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class RecordRetirement : IRecordRetirement
    {
        //◆ Evidence closes first and Commands exclusion is released only after it has actually ended, so a reader that
        //◆  witnesses the released writer handle can rely on Evidence custody having ended too. A file whose own native
        //◆  operation is still acting stays Owed and nothing further is released; a file never opened needs no close.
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
