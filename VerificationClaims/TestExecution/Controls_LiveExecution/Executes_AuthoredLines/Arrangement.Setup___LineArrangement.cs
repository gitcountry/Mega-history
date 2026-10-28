// ◆ One line protocol over the scripted record, browser and capture with controlled time.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal sealed class LineArrangement
    {
        internal readonly CallLog Log = new CallLog();
        internal readonly FakeTimeProvider Time = new FakeTimeProvider();
        internal readonly ScriptedRecord Record;
        internal readonly ScriptedBrowser Browser;
        internal readonly RecordingCapture Capture;
        internal readonly AuthoredLineProtocol Protocol;
        internal readonly ExecutionReadPageBudget PageBudget = new ExecutionReadPageBudget(1, 64 * 1024);
        internal readonly ExecutionReadWorkBudget WorkBudget = new ExecutionReadWorkBudget(1024 * 1024, 64);
        private readonly Lazy<MonotonicCut> _laterCut;
        private readonly Lazy<MonotonicCut> _lastCut;
        // [Constraint] each later caller's original ten-second cut is stamped once from this arrangement's clock;
        //   reads and attempts reuse it, including after it ends. No literal from another clock domain is supplied.
        internal MonotonicCut LaterCut { get { return _laterCut.Value; } }
        internal MonotonicCut LastCut { get { return _lastCut.Value; } }

        internal LineArrangement()
        {
            _laterCut = new Lazy<MonotonicCut>(() => new MonotonicCut(Time.GetTimestamp(), TimeSpan.FromSeconds(10)));
            _lastCut = new Lazy<MonotonicCut>(() => new MonotonicCut(Time.GetTimestamp(), TimeSpan.FromSeconds(10)));
            Record = new ScriptedRecord(Log);
            Browser = new ScriptedBrowser(Log);
            Capture = new RecordingCapture(Log);
            Protocol = new AuthoredLineProtocol(Record, Record, Browser, Browser, Capture, Time, PageBudget, WorkBudget);
        }

        // [Constraint] a line arriving now: the context's arrival timestamp is the controlled clock's reading.
        internal LineContext Arrive()
        {
            return LineInputs.Context(Time.GetTimestamp());
        }

        internal LineAnswer Run(AuthoredLine line)
        {
            return Protocol.Run(Arrive(), line, CancellationToken.None);
        }
    }
}
