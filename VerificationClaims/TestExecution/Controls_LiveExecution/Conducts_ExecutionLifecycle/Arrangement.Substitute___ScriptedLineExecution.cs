//◆ Scope:        Scripts authored-line facts through the actual lifecycle sink.
//◆ Best-known arts: producer-declared sink; immutable retry values; scripted collaborator protocol.
//◇ Minimal sufficiency: no browser or provider is involved, so this proves the sink protocol and nothing native.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class ScriptedLineExecution : ILineExecution
    {
        internal List<RunCall> Runs { get; } = new List<RunCall>();
        internal int SettleCalls { get; private set; }
        internal OwedLineFacts StandingOwed { get; set; } = OwedLineFacts.None;
        internal LineAnswer StandingAnswer { get; set; }
        //◆ Invariant:    Script attribution by exact loss sequence.
        internal Dictionary<long, CommandReference> AttributedBySequence { get; } =
            new Dictionary<long, CommandReference>();
        internal List<long> AttributionAsks { get; } = new List<long>();
        //◆ Invariant:    Zero means no scripted attribution throw.
        internal long AttributionThrowsForSequence { get; set; }
        //◆ Invariant:    Submit the arranged raw facts through the received lifecycle sink from inside line execution.
        internal Action<ILineFactRecording, MonotonicCut> Submit { get; set; }

        public LineAnswer Run(ExecutionBinding binding, string requestId, AuthoredLine line, ClockReading arrival,
            MonotonicCut executionCut, ILineFactRecording facts, CancellationToken cancellation)
        {
            Runs.Add(new RunCall(binding, requestId, line, arrival, executionCut));
            Action<ILineFactRecording, MonotonicCut> submit = Submit;
            if (submit != null) submit(facts, executionCut);
            return StandingAnswer;
        }

        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            SettleCalls++;
            return StandingOwed;
        }

        //◆ Meaning:
        //◆   From:       The attribution fake's three answers.
        //◆   Warrants:   A throw is unavailable, null establishes no association, and a command establishes positive
        //◆               attribution.
        public CommandReference AttributedCommand(long lossSequence)
        {
            AttributionAsks.Add(lossSequence);
            if (AttributionThrowsForSequence == lossSequence)
                throw new InvalidOperationException("Scripted unavailable attribution lookup.");
            CommandReference attributed;
            return AttributedBySequence.TryGetValue(lossSequence, out attributed) ? attributed : null;
        }
    }

    internal sealed class RunCall
    {
        internal RunCall(ExecutionBinding binding, string requestId, AuthoredLine line, ClockReading arrival,
            MonotonicCut executionCut)
        {
            Binding = binding;
            RequestId = requestId;
            Line = line;
            Arrival = arrival;
            ExecutionCut = executionCut;
        }
        internal ExecutionBinding Binding { get; }
        internal string RequestId { get; }
        internal AuthoredLine Line { get; }
        internal ClockReading Arrival { get; }
        internal MonotonicCut ExecutionCut { get; }
    }
}
