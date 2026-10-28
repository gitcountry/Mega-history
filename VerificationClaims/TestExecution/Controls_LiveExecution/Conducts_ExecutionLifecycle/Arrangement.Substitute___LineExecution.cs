// ◆ A scripted line owner (ILineExecution): the lifecycle's own view of one line at a time, its owed facts and its
//   one attribution pair; no line semantics run here.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Contract-valid: AttributedCommand answers null while a Run is in progress and for any sequence the
    //   case did not attribute; SettleOwed answers the queued values, then SettleDefault.
    internal sealed class ScriptedLines : ILineExecution
    {
        private readonly object _gate = new object();
        private readonly CallJournal _journal;
        private readonly Queue<OwedLineFacts> _settles = new Queue<OwedLineFacts>();
        private readonly Dictionary<long, CommandReference> _attributed = new Dictionary<long, CommandReference>();
        private readonly List<LineContext> _contexts = new List<LineContext>();
        private readonly List<MonotonicCut> _settleCuts = new List<MonotonicCut>();
        private int _running;

        internal ScriptedLines(CallJournal journal)
        {
            _journal = journal;
            SettleDefault = OwedLineFacts.None;
            Answer = new LineAnswer(LineStatus.Passed, "passed", ContinuationKind.Continue, null, TerminalPersistence.NotApplicable);
        }

        internal OwedLineFacts SettleDefault { get; set; }
        internal LineAnswer Answer { get; set; }
        internal Hold RunHold { get; set; }
        internal Action DuringRun { get; set; }
        // [Constraint] when set, Run throws it after DuringRun and the hold, as a line operation that returns no
        //   answer to freeze does.
        internal Exception RunThrows { get; set; }

        internal bool Running { get { lock (_gate) return _running > 0; } }

        internal LineContext[] Contexts { get { lock (_gate) return _contexts.ToArray(); } }

        internal MonotonicCut[] SettleCuts { get { lock (_gate) return _settleCuts.ToArray(); } }

        internal void QueueSettle(params OwedLineFacts[] answers)
        {
            lock (_gate)
            {
                foreach (OwedLineFacts answer in answers) _settles.Enqueue(answer);
            }
        }

        internal void Attribute(long sequence, CommandReference command)
        {
            lock (_gate) _attributed[sequence] = command;
        }

        public LineAnswer Run(LineContext context, AuthoredLine line, CancellationToken cancellation)
        {
            _journal.Add("Run");
            lock (_gate)
            {
                _contexts.Add(context);
                _running++;
            }
            try
            {
                Action during = DuringRun;
                if (during != null) during();
                Hold hold = RunHold;
                if (hold != null) hold.Pass();
                Exception thrown = RunThrows;
                if (thrown != null) throw thrown;
                return Answer;
            }
            finally
            {
                lock (_gate) _running--;
                _journal.Add("RunReturned");
            }
        }

        public OwedLineFacts SettleOwed(MonotonicCut cut, CancellationToken cancellation)
        {
            _journal.Add("SettleOwed");
            lock (_gate)
            {
                _settleCuts.Add(cut);
                return _settles.Count > 0 ? _settles.Dequeue() : SettleDefault;
            }
        }

        public CommandReference AttributedCommand(long lossSequence)
        {
            _journal.Add("AttributedCommand:" + lossSequence);
            lock (_gate)
            {
                if (_running > 0) return null;
                CommandReference command;
                return _attributed.TryGetValue(lossSequence, out command) ? command : null;
            }
        }
    }
}
