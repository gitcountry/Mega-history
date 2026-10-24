// ◆ The accepted runner connection's frame reader, single dispatch and reply writer, and their join.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] Lifetime: Idle, Running after Start, Stopped after a joined Stop (terminal). Three activities over
    //   the received transport and OutstandingRequests State: the reader keeps reading while a dispatch is blocked, so
    //   a loss during a long line is still seen; the dispatch runs one admitted request at a time; the writer performs
    //   every transport write, so answers from different threads never write concurrently. Reserve Start setup before
    //   creating its one source or starting any activity. Reader, dispatch and writer may start privately, but no
    //   request is admitted/dispatched until all three have successfully published startup. Failure closes admission
    //   permanently and answers Failed; every activity/resource already created stays this owner's work. Stop racing
    //   pending setup closes it at once; late setup never reopens or publishes work and is cleaned before Joined. One
    //   connection CancellationTokenSource supplies transport read/write tokens. Stop may notify cancellation because
    //   the transport guarantees short nonblocking registrations; native completion remains the transport's own
    //   activity. Track any in-flight cancellation/control call. Do not hold a memory lock over Cancel, transport calls
    //   or disposal. Keep the source until all setup, reader/dispatch/writer, cancellation calls and transport work
    //   have actually joined and Close answered Closed; only then dispose it exactly once. Concurrent Stop/Start cannot
    //   race a disposed source. A failed or unfinished disposal remains owed. Joined means all of this completed, not
    //   merely that three known workers ended. Each operation keeps its own cut/token. A callback that asks Stop cannot
    //   claim its own whole join; report what still acts.
    internal sealed class RunnerConnection : IRunnerConnection
    {
        internal RunnerConnection(ITransport transport, OutstandingRequests requests, int maxFrameBytes, TimeProvider time) { throw new NotImplementedException(); }
        public ConnectionStart Start(Action<ChannelFrame, long> onRequest, Action<ConnectionLoss> onLoss) { throw new NotImplementedException(); }
        public ConnectionStop Stop(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
