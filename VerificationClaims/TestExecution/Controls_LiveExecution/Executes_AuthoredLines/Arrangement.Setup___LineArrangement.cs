// ◆ One line protocol over the scripted record, browser and capture with controlled time, plus the rendezvous and
//   background line used to hold a call while another arrives.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] the calls every substitute received, in the order they were received.
    internal sealed class CallLog
    {
        private readonly object _gate = new object();
        private readonly List<string> _calls = new List<string>();

        internal void Add(string call)
        {
            lock (_gate) _calls.Add(call);
        }

        internal string[] Calls()
        {
            lock (_gate) return _calls.ToArray();
        }

        internal void Clear()
        {
            lock (_gate) _calls.Clear();
        }
    }

    // [Constraint] a test-owned hold: the held call signals that it entered and waits for Release. Every wait is
    //   bounded by Bound, a watchdog independent of the product's controlled time, and Dispose releases, so a failed
    //   assertion never leaves a call held.
    internal sealed class Rendezvous : IDisposable
    {
        internal static readonly TimeSpan Bound = TimeSpan.FromSeconds(20);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);

        internal void Enter()
        {
            _entered.Set();
            if (!_released.Wait(Bound)) throw new TimeoutException("the held call was never released");
        }

        internal void AwaitEntered()
        {
            if (!_entered.Wait(Bound)) throw new TimeoutException("the held call was never entered");
        }

        internal void Release()
        {
            _released.Set();
        }

        public void Dispose()
        {
            _released.Set();
        }
    }

    // [Constraint] runs one call on its own thread; Join waits within Rendezvous.Bound and rethrows its failure.
    //   Dispose joins it, so no case leaves the thread running.
    internal sealed class BackgroundLine : IDisposable
    {
        private readonly Thread _thread;
        private LineAnswer _answer;
        private Exception _failure;

        internal BackgroundLine(Func<LineAnswer> run)
        {
            _thread = new Thread(() =>
            {
                try { _answer = run(); }
                catch (Exception failure) { _failure = failure; }
            });
            _thread.IsBackground = true;
            _thread.Start();
        }

        internal LineAnswer Join()
        {
            if (!_thread.Join(Rendezvous.Bound)) throw new TimeoutException("the line never returned");
            if (_failure != null) throw new InvalidOperationException("the line failed", _failure);
            return _answer;
        }

        public void Dispose()
        {
            _thread.Join(Rendezvous.Bound);
        }
    }

    internal sealed class LineArrangement
    {
        internal readonly CallLog Log = new CallLog();
        internal readonly FakeTimeProvider Time = new FakeTimeProvider();
        internal readonly ScriptedRecord Record;
        internal readonly ScriptedBrowser Browser;
        internal readonly RecordingCapture Capture;
        internal readonly AuthoredLineProtocol Protocol;

        internal LineArrangement()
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
