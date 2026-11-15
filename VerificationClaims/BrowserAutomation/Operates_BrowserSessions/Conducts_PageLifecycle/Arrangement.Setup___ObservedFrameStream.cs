//◆ Scope: Start one real frame stream behind a recording forwarder and keep every sample it offers.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using FrameUnits = Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames.UnitFactory;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     The real Delivers_ScreencastFrames queue and delivery loop, started for one execution. Each
    //◆               provider event is recorded in arrival order and forwarded unchanged; each offer is kept.
    //◆   Excludes:   Capture and retention. The fixture decides nothing about a frame.
    internal sealed class ObservedFrameStream : IFrameIngress, IFrameSink
    {
        private static readonly TimeSpan StartBudget = TimeSpan.FromSeconds(30);
        private readonly object _gate = new object();
        private readonly List<FrameEvent> _events = new List<FrameEvent>();
        private readonly List<FrameOffer> _offers = new List<FrameOffer>();
        private readonly ExecutionBinding _binding;
        private readonly IFrameIngress _ingress;
        private readonly IFrameStreamControl _control;

        internal ObservedFrameStream(ExecutionBinding binding, FrameBounds bounds)
        {
            _binding = binding;
            IFrameSubscription subscription;
            FrameUnits.Create(TimeProvider.System, out _ingress, out subscription, out _control);
            FrameControlAnswer started = _control.StartFrames(new StartFramesRequest(binding, bounds,
                new MonotonicCut(TimeProvider.System.GetTimestamp(), StartBudget)), this, CancellationToken.None);
            if (started == null || started.Status != FrameControlStatus.Started)
                throw new InvalidOperationException("the real frame stream did not start: "
                    + (started == null ? "no answer" : started.Status.ToString()));
        }

        internal long Admitted { get { return _control.ReadAdmitted(_binding); } }

        internal FrameEvent[] Events()
        {
            lock (_gate) return _events.ToArray();
        }

        internal FrameOffer[] Offers()
        {
            lock (_gate) return _offers.ToArray();
        }

        internal int Frames()
        {
            int frames = 0;
            foreach (FrameEvent each in Events())
                if (each.Kind == FrameEventKind.Frame) frames++;
            return frames;
        }

        internal FrameOffer Offered(long sequence)
        {
            foreach (FrameOffer each in Offers())
                if (each.Sequence == sequence) return each;
            return null;
        }

        //◆ BoundInference:
        //◆   From:       True
        //◆   Warrants:   The stream admitted at least that many samples within the bound. False establishes only
        //◆               that it had not by then.
        internal bool AwaitAdmitted(long count, TimeSpan bound)
        {
            DateTime deadline = DateTime.UtcNow + bound;
            while (Admitted < count)
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        internal string Describe()
        {
            int frames = 0;
            int degradations = 0;
            foreach (FrameEvent each in Events())
            {
                if (each.Kind == FrameEventKind.Frame) frames++;
                else if (each.Kind == FrameEventKind.Degradation) degradations++;
            }
            return "provider frames=" + frames + " degradations=" + degradations + " admitted=" + Admitted
                + " offered=" + Offers().Length;
        }

        public IngressAnswer Enqueue(FrameEvent frame)
        {
            lock (_gate) _events.Add(frame);
            return _ingress.Enqueue(frame);
        }

        public bool BeginSubscription() { return _ingress.BeginSubscription(); }

        public void EndSubscription() { _ingress.EndSubscription(); }

        public SinkAnswer Offer(FrameOffer offer)
        {
            lock (_gate) _offers.Add(offer);
            return SinkAnswer.Accepted;
        }

        //◆ Duty:
        //◆   When:       After the provider has retired.
        //◆   Actor:      The fixture
        //◆   Do:         Re-ask frame retirement at the given cutoff until it answers Retired within the watchdog.
        internal void Retire(ObservationTime cutoff)
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            FrameRetireAnswer retired;
            while (true)
            {
                retired = _control.RetireFrames(new RetireFramesRequest(_binding, cutoff));
                if (retired != null && retired.Status == FrameRetireStatus.Retired) return;
                if (DateTime.UtcNow >= deadline) break;
                Thread.Sleep(50);
            }
            throw new InvalidOperationException("frame retirement answered "
                + (retired == null ? "nothing" : retired.Status.ToString()));
        }
    }
}
