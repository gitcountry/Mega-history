//◆ Scripts one authored-line producer and lets a case submit its own raw facts through the real lifecycle sink.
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
        private readonly Queue<OwedLineFacts> _owed = new Queue<OwedLineFacts>();

        internal List<RunCall> Runs { get; } = new List<RunCall>();
        internal int SettleCalls { get; private set; }
        internal OwedLineFacts StandingOwed { get; set; } = OwedLineFacts.None;
        internal LineAnswer StandingAnswer { get; set; }
        //◆ Attribution is per exact loss sequence. A sequence with no entry is genuinely unattributed, which is
        //◆ what lets a case show that an unattributed loss binds to no command at all.
        internal Dictionary<long, CommandReference> AttributedBySequence { get; } =
            new Dictionary<long, CommandReference>();
        internal List<long> AttributionAsks { get; } = new List<long>();
        //◆ The one loss sequence whose attribution lookup is unavailable; 0 means none throws.
        internal long AttributionThrowsForSequence { get; set; }
        //◆ What this line does while running: the case submits its own original raw facts through the received
        //◆ sink, exactly as the real producer would, instead of the sink being driven from the assertion.
        internal Action<ILineFactRecording, MonotonicCut> Submit { get; set; }

        internal void ScriptOwed(params OwedLineFacts[] owed)
        {
            for (int index = 0; index < owed.Length; index++) _owed.Enqueue(owed[index]);
        }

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
            return _owed.Count > 0 ? _owed.Dequeue() : StandingOwed;
        }

        //◆ Three distinct answers, as the lifecycle must treat them differently: a throw is an unavailable call,
        //◆ a normal null is this owner's bounded current knowledge establishing no association, and a command is
        //◆ positive attribution. A missing entry is the normal-null case, not a throw.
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
