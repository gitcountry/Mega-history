//◆ Owns accepted connection activities and exposes their actual join.
//◆ Best-known arts: structured concurrency; bounded queues.
//◇ Minimal sufficiency: one reader, dispatcher and writer; no activity per request.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal interface IRunnerConnection
    {
        //◆ Precondition: Accept over the same transport answered Done for the exact authenticated peer;
        //◆  called once.
        //◆ starts the connection's reader, single dispatch and writer: Started, AlreadyStarted, Failed, or
        //◆  Stopped after Stop. The setup is reserved before resources/workers can appear. Failed means a
        //◆  worker/resource could not be started: admission stays closed and Stop owns/join-cleans every partial
        //◆  resource/activity. No onRequest is admitted until all three workers successfully publish startup. Stop
        //◆  during setup forbids a late publication/reopening; no second start after failure. The reader reads one
        //◆  bounded frame at a time with the connection's own token and takes each frame's receipt timestamp from the
        //◆  received TimeProvider. A request frame is admitted through OutstandingRequests and handed to the dispatch
        //◆  activity, which calls onRequest(frame, receiptTimestamp) for one request at a time; a request refused
        //◆  admission is answered from OutstandingRequests and never dispatched, and an admitted request whose answer
        //◆  already won (a timeout answer before its dispatch began) is never dispatched either. While an answered
        //◆  request's dispatch still acts, later requests are refused Busy. A Retire frame, a definitive transport
        //◆  loss, a failed reply write or a peer that overruns the fixed send queue calls onLoss once, while a dispatch
        //◆  may still be blocked inside onRequest. The writer writes each queued answer within that answer's own cut,
        //◆  holding no lock, and records its write outcome.
        ConnectionStart Start(Action<ChannelFrame, long> onRequest, Action<ConnectionLoss> onLoss);

        //◆ the writer's one reply-queue wake: called after OutstandingRequests.TryAnswerFirst answered
        //◆  First, outside the State's gate, from any thread. Nonblocking: it advances the connection's wake generation
        //◆  under its own short gate and returns; it writes, waits for and starts nothing. A wake with nothing queued,
        //◆  before Start or after Stop is harmless.
        void NotifyReplyQueued();

        //◆ closes admission, cancels the connection token and calls ITransport.Close within the caller's
        //◆  own cut and token, then joins pending startup and the reader, dispatch and writer. Transport cancellation
        //◆  registrations are short nonblocking notifications; native completion stays in the transport. Joined only
        //◆  when setup, every activity and in-flight cancellation/control call ended, Close answered Closed, and the
        //◆  source's final disposal completed exactly once. Otherwise not joined, naming actual work (Setup, Reader,
        //◆  Dispatch, Writer, Transport or Cancellation, which includes source/control/disposal work). Keep every
        //◆  resource until its last use joins; concurrent calls never use a disposed source. No memory lock spans a
        //◆  callback, Cancel, Close or disposal. A dispatch still inside onRequest is reported, never abandoned; a call
        //◆  from an owned callback cannot report its own final join. The caller's cut is never replaced; a later Stop
        //◆  continues with its own operation's cut.
        ConnectionStop Stop(MonotonicCut cut, CancellationToken cancellation);
    }
}
