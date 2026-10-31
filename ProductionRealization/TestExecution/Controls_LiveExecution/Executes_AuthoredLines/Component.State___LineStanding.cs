//◆ Keep one active authored line, timeout snapshot and its original unsettled observations.
//◆ Best-known arts: explicit state transitions; immutable retry values; bounded custody.
//◇ Minimal sufficiency: one current line replaces a work registry and unbounded deferred result queue.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal enum LineReplayStanding { Absent, Exact, Conflict }

    internal sealed class LineStanding
    {
        internal bool TryBegin(string requestId)
        { throw new System.NotImplementedException(); }
        internal void RetainUnsettled(CommandReference command)
        { throw new System.NotImplementedException(); }
        internal void EndAfterSettlement()
        { throw new System.NotImplementedException(); }
        //◆ Retain the original binding and complete authored value; compare by value, never request ID alone.
        internal void RememberLastAnswer(ExecutionBinding binding, string requestId, AuthoredLine line, LineAnswer answer)
        { throw new System.NotImplementedException(); }
        //◆ A reused ID with changed authored values is Conflict, with no new proposal or effect; terminal control is
        //◆ separate.
        internal LineReplayStanding ReadLastAnswer(ExecutionBinding binding, string requestId, AuthoredLine line,
            out LineAnswer answer)
        { throw new System.NotImplementedException(); }
    }
}
