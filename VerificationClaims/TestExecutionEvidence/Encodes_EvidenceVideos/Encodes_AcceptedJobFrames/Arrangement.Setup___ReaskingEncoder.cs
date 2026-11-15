//◆ Scope: A caller that asks the real encoder for the same step again until it answers or the caller's cut ends.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scope:
    //◆   Covers:     The waiting caller the encoder cases were written against: each step is asked again with its own
    //◆               exact arguments while it answers Unfinished and the caller's own cut and token still admit it.
    //◆   Excludes:   Any wait inside the encoder, which answers each call at once. Raw exposes it for the cases that
    //◆               observe that directly.
    //◆ Invariant:    The same native session is always handed back as the same wrapper, so identity checks on
    //◆               sessions keep their meaning.
    internal sealed class ReaskingEncoder : IEncoder
    {
        private static readonly TimeSpan Ceiling = TimeSpan.FromMinutes(5);
        private readonly MediaFoundationEncoder _raw;
        private readonly TimeProvider _time;
        private readonly Dictionary<IEncodeSession, ReaskingSession> _sessions =
            new Dictionary<IEncodeSession, ReaskingSession>();

        internal ReaskingEncoder(MediaFoundationEncoder raw, TimeProvider time)
        {
            _raw = raw;
            _time = time;
        }

        internal MediaFoundationEncoder Raw { get { return _raw; } }

        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation,
            out IEncodeSession session)
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                EncodeOutcome answer = _raw.Begin(job, cut, cancellation, out IEncodeSession native);
                if (answer.Status != EncodeStatus.Unfinished || Ended(cut, cancellation, watch))
                {
                    session = Wrapped(native);
                    return answer;
                }
            }
        }

        public DecodeBackOutcome DecodeBack(VideoDecodeTarget target, int expectedFrames, MonotonicCut cut,
            CancellationToken cancellation)
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                DecodeBackOutcome answer = _raw.DecodeBack(target, expectedFrames, cut, cancellation);
                if (answer.Status != DecodeBackStatus.Unfinished || Ended(cut, cancellation, watch)) return answer;
            }
        }

        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation)
        {
            return _raw.RemoveScratch(scratchLocator, cut, cancellation);
        }

        public void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation)
        {
            _raw.PrepareScratchRoot(cut, cancellation);
        }

        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            return _raw.Retire(cut, cancellation);
        }

        private IEncodeSession Wrapped(IEncodeSession native)
        {
            if (native == null) return null;
            lock (_sessions)
            {
                ReaskingSession known;
                if (!_sessions.TryGetValue(native, out known))
                {
                    known = new ReaskingSession(this, native);
                    _sessions.Add(native, known);
                }
                return known;
            }
        }

        //◆ BoundInference:
        //◆   From:       Unfinished with the caller's cut and token still admitting.
        //◆   Warrants:   The step still acts, so the caller pauses briefly and asks again. A real-time ceiling turns
        //◆               a step that never answers into a failed case rather than a hung run.
        private bool Ended(MonotonicCut cut, CancellationToken cancellation, Stopwatch watch)
        {
            if (cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested)
                != CutEnd.None) return true;
            if (watch.Elapsed > Ceiling)
                throw new TimeoutException("the encoder answered Unfinished for longer than the case's ceiling");
            Thread.Sleep(2);
            return false;
        }

        private sealed class ReaskingSession : IEncodeSession
        {
            private readonly ReaskingEncoder _owner;
            private readonly IEncodeSession _native;

            internal ReaskingSession(ReaskingEncoder owner, IEncodeSession native)
            {
                _owner = owner;
                _native = native;
            }

            public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                var watch = Stopwatch.StartNew();
                while (true)
                {
                    EncodeSlice answer = _native.EncodeFor(slice, cut, cancellation);
                    if (answer.Status != EncodeStatus.Unfinished || _owner.Ended(cut, cancellation, watch))
                        return answer;
                }
            }

            public EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation)
            {
                var watch = Stopwatch.StartNew();
                while (true)
                {
                    EncodeOutcome answer = _native.Finalize(cut, cancellation);
                    if (answer.Status != EncodeStatus.Unfinished || _owner.Ended(cut, cancellation, watch))
                        return answer;
                }
            }

            public EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation)
            {
                var watch = Stopwatch.StartNew();
                while (true)
                {
                    EncodeOutcome answer = _native.Abandon(cut, cancellation);
                    if (answer.Status != EncodeStatus.Unfinished || _owner.Ended(cut, cancellation, watch))
                        return answer;
                }
            }
        }
    }
}
