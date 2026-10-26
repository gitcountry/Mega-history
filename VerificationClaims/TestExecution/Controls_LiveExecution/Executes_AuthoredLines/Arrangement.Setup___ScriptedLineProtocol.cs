// ◆ One line protocol over the scripted record, browser and capture with controlled time.
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal sealed class ScriptedLineProtocol
    {
        internal readonly CallLog Log = new CallLog();
        internal readonly FakeTimeProvider Time = new FakeTimeProvider();
        internal readonly ScriptedRecord Record;
        internal readonly ScriptedBrowser Browser;
        internal readonly RecordingCapture Capture;
        internal readonly AuthoredLineProtocol Protocol;

        internal ScriptedLineProtocol()
        {
            Record = new ScriptedRecord(Log);
            Browser = new ScriptedBrowser(Log);
            Capture = new RecordingCapture(Log);
            Protocol = new AuthoredLineProtocol(Record, Record, Browser, Browser, Capture, Time);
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
