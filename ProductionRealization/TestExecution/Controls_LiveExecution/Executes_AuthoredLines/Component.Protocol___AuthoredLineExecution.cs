//◆ Order protection, admission, fresh effect issuance and the immutable result settlement for one line.
//◆ Best-known arts: functional core with imperative shell; explicit uncertainty; commit before acknowledgement.
//◇ Minimal sufficiency: no effect replay, store-side classification, or dependency on media completion.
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
    internal sealed class AuthoredLineExecution : ILineExecution
    {
        //◆ Read only the one bounded unanswered-provider read-back; ordinary new lines do not rescan history.
        internal AuthoredLineExecution(IRecordRead read,
            IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time)
        { throw new System.NotImplementedException(); }
        public LineAnswer Run(ExecutionBinding binding,
            string requestId,
            AuthoredLine line,
            ClockReading arrival,
            MonotonicCut executionCut,
            ILineFactRecording facts, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public CommandReference AttributedCommand(long lossSequence)
        { throw new System.NotImplementedException(); }
        //◆ A returned terminal requires Stop even when the accepted immutable command payload originally said Continue.
        internal LineAnswer PresentAcknowledgedLine(CommandWriteAnswer acknowledged)
        { throw new System.NotImplementedException(); }
    }
}
