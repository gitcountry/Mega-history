// ◆ A controlled frame stream: binds the sink StartFrames supplies, offers scripted JPEG frames to it on the test's
//   thread, publishes the admitted mark and answers retirement as joined with no observed loss.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] not the provider: no callback or delivery thread exists, so retirement is joined at once (the
    //   stream's own join is the frame-stream owner's case). Each offer is admitted with the next Sequence and the
    //   mark covers it before the sink is called.
    internal sealed class ScriptedFrameStream : IFrameStreamControl
    {
        private readonly object _gate = new object();
        private IFrameSink _sink;
        private long _admitted;
        private bool _retired;

        internal List<ObservationTime> RetireCutoffs { get; } = new List<ObservationTime>();
        internal int Starts { get; private set; }
        internal StartFramesRequest LastStart { get; private set; }

        public FrameControlAnswer StartFrames(StartFramesRequest request, IFrameSink sink, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Starts++;
                LastStart = request;
                if (_retired) return new FrameControlAnswer(FrameControlStatus.Refused, BrowserRefusal.Invalid);
                _sink = sink;
                return new FrameControlAnswer(FrameControlStatus.Started, BrowserRefusal.None);
            }
        }

        public long ReadAdmitted(ExecutionBinding binding)
        {
            lock (_gate) return _admitted;
        }

        public FrameRetireAnswer RetireFrames(RetireFramesRequest request)
        {
            lock (_gate)
            {
                _retired = true;
                RetireCutoffs.Add(request.CaptureCutoff);
                return new FrameRetireAnswer(FrameRetireStatus.Retired, _admitted, 0, FrameOwedStage.None, ImmutableArray<FrameLoss>.Empty);
            }
        }

        // [Constraint] offers one fresh frame sampled at `at` with a 4-byte JPEG marker body unique to its Sequence.
        internal SinkAnswer Offer(ObservationTime at)
        {
            return Offer(at, null);
        }

        // [Constraint] offers one fresh frame sampled at `at` with these exact JPEG bytes (the marker body when null).
        internal SinkAnswer Offer(ObservationTime at, byte[] jpeg)
        {
            IFrameSink sink;
            long sequence;
            lock (_gate)
            {
                if (_sink == null || _retired) throw new InvalidOperationException("no bound, unretired stream to offer through");
                sequence = ++_admitted;
                sink = _sink;
            }
            byte[] bytes = jpeg ?? new byte[] { 0xFF, 0xD8, (byte)(sequence & 0xFF), 0xD9 };
            return sink.Offer(new FrameOffer(FrameOfferKind.Frame, CaptureValues.ExecutionId, null, ImmutableArray.Create(bytes), 64, 48, at, sequence));
        }
    }
}
