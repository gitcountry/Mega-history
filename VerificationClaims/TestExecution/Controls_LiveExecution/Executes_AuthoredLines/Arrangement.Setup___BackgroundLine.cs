// ◆ One protocol call run on its own thread, joined within the rendezvous bound.
using System;
using System.Threading;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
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
}
