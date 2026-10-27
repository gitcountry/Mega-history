// ◆ A scripted encoder for EncodingAttempt: Begin, slice, finalize, abandon, decode-back, scratch-removal and
//   retirement answers chosen by the case, with an ordered log of every call.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Every call appends one entry to Calls: "Begin:<JobId>", "EncodeFor", "Finalize", "Abandon",
    //   "DecodeBack", "RemoveScratch:<locator>" or "Retire". A queued answer is used first; otherwise Begin answers
    //   Started, each EncodeFor writes IntervalsPerSlice more intervals and answers Started, Finalize Finalized once
    //   every interval is written (Failed before), Abandon Abandoned, DecodeBack Decoded with one sample per
    //   represented interval at a 10^7 timescale carrying that interval's exact presentation and duration (so
    //   EncodeTimeline.Compare answers Matches) unless Decoded is set, RemoveScratch AlreadyAbsent, Retire Retired.
    //   A session that ended answers its end to every later call, as the Mechanism's does; an Unfinished Finalize or
    //   Abandon still ends it (the native call runs on), so the resuming call sees that end.
    internal sealed class ScriptedEncoder : IEncoder
    {
        private readonly object _gate = new object();
        private readonly List<string> _calls = new List<string>();
        private readonly List<EncodeJob> _begun = new List<EncodeJob>();
        private readonly List<EncodeOutcome> _returnedBegins = new List<EncodeOutcome>();

        internal Queue<EncodeStatus> BeginAnswers { get; } = new Queue<EncodeStatus>();
        internal Queue<EncodeOutcome> BeginOutcomes { get; } = new Queue<EncodeOutcome>();
        internal Queue<EncodeStatus> SliceAnswers { get; } = new Queue<EncodeStatus>();
        internal Queue<EncodeStatus> FinalizeAnswers { get; } = new Queue<EncodeStatus>();
        internal Queue<EncodeStatus> AbandonAnswers { get; } = new Queue<EncodeStatus>();
        internal Queue<CleanupOutcome> RemoveAnswers { get; } = new Queue<CleanupOutcome>();
        // [Constraint] One omitted answer, with the exact returned session when requested; no real native fault.
        internal bool NullBeginWithSession { get; set; }
        internal bool NullBeginWithoutSession { get; set; }
        internal bool NullSlice { get; set; }
        internal bool NullFinalize { get; set; }
        internal bool NullAbandon { get; set; }
        // [Constraint] A scripted cleanup tail blocks even an already observed conclusive ending.
        internal int AbandonWaits { get; set; }
        internal int IntervalsPerSlice { get; set; } = 1;
        internal string Failure { get; set; } = "scripted failure";
        internal DecodeBackOutcome Decoded { get; set; }
        internal EncoderRetirement Retirement { get; set; } = new EncoderRetirement(EncoderRetirementStatus.Retired, null);

        // [Constraint] Runs inside Begin before its answer, so a case can see what was recorded by then.
        internal Action OnBegin { get; set; }

        // [Constraint] Runs inside Abandon before its answer.
        internal Action OnAbandon { get; set; }

        // [Constraint] Runs inside DecodeBack before its answer.
        internal Action OnDecode { get; set; }

        // [Constraint] Runs inside RemoveScratch before its answer.
        internal Action OnRemove { get; set; }

        // [Constraint] Thrown once by the next EncodeFor (then cleared), as a fault escaping the encoder port.
        internal Exception SliceFault { get; set; }

        // [Constraint] Answered by DecodeBack before Decoded or the matching default, one per call.
        internal Queue<DecodeBackOutcome> DecodeAnswers { get; } = new Queue<DecodeBackOutcome>();

        // [Constraint] The byte length the default decode binds (its digest stays fixed).
        internal long DecodedLength { get; set; } = 4096;

        internal string[] Calls()
        {
            lock (_gate) return _calls.ToArray();
        }

        internal EncodeJob[] Begun()
        {
            lock (_gate) return _begun.ToArray();
        }

        internal EncodeOutcome[] ReturnedBegins()
        {
            lock (_gate) return _returnedBegins.ToArray();
        }

        internal int Count(string call)
        {
            lock (_gate)
            {
                int count = 0;
                foreach (string entry in _calls)
                    if (entry == call || entry.StartsWith(call + ":", StringComparison.Ordinal)) count++;
                return count;
            }
        }

        private void Log(string call)
        {
            lock (_gate) _calls.Add(call);
        }

        public EncodeOutcome Begin(EncodeJob job, MonotonicCut cut, CancellationToken cancellation, out IEncodeSession session)
        {
            Log("Begin:" + job.Job.ExecutionId + "/" + job.Job.JobId);
            lock (_gate) _begun.Add(job);
            if (OnBegin != null) OnBegin();
            if (NullBeginWithSession || NullBeginWithoutSession)
            {
                session = NullBeginWithSession ? new Session(this, job) : null;
                NullBeginWithSession = NullBeginWithoutSession = false;
                lock (_gate) _returnedBegins.Add(null);
                return null;
            }
            EncodeOutcome answer = BeginOutcomes.Count > 0 ? BeginOutcomes.Dequeue()
                : new EncodeOutcome(BeginAnswers.Count > 0 ? BeginAnswers.Dequeue() : EncodeStatus.Started, job.ScratchLocator, null, null, null);
            session = answer.Status == EncodeStatus.Started ? new Session(this, job) : null;
            lock (_gate) _returnedBegins.Add(answer);
            return answer;
        }

        public DecodeBackOutcome DecodeBack(string scratchLocator, int expectedFrames, MonotonicCut cut, CancellationToken cancellation)
        {
            Log("DecodeBack");
            if (OnDecode != null) OnDecode();
            if (DecodeAnswers.Count > 0) return DecodeAnswers.Dequeue();
            if (Decoded != null) return Decoded;
            EncodeJob job;
            lock (_gate) job = _begun[_begun.Count - 1];
            ImmutableArray<TimelineInterval> timeline = EncodeTimeline.Represented(job.Windows);
            var samples = new DecodedSample[timeline.Length];
            long at = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                long duration = timeline[i].End - timeline[i].Start;
                samples[i] = new DecodedSample(at, duration);
                at += duration;
            }
            return new DecodeBackOutcome(DecodeBackStatus.Decoded, samples.Length, new ContentBinding(DecodedLength, new string('a', 64)), ImmutableArray.Create(samples), 10000000);
        }

        public CleanupOutcome RemoveScratch(string scratchLocator, MonotonicCut cut, CancellationToken cancellation)
        {
            Log("RemoveScratch:" + scratchLocator);
            if (OnRemove != null) OnRemove();
            return RemoveAnswers.Count > 0 ? RemoveAnswers.Dequeue() : CleanupOutcome.AlreadyAbsent;
        }

        // [Constraint] Not logged in Calls and touches nothing: these parts' scratch root is a name only and their
        //   machine is scripted, so no case here observes it; the real encoder's cases do.
        public void PrepareScratchRoot(MonotonicCut cut, CancellationToken cancellation)
        {
        }

        public EncoderRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Log("Retire");
            return Retirement;
        }

        private sealed class Session : IEncodeSession
        {
            private readonly ScriptedEncoder _owner;
            private readonly int _total;
            private int _written;
            private EncodeOutcome _ended;

            internal Session(ScriptedEncoder owner, EncodeJob job)
            {
                _owner = owner;
                _total = EncodeTimeline.Represented(job.Windows).Length;
                Locator = job.ScratchLocator;
            }

            private string Locator { get; }

            public EncodeSlice EncodeFor(TimeSpan slice, MonotonicCut cut, CancellationToken cancellation)
            {
                _owner.Log("EncodeFor");
                if (_owner.NullSlice) { _owner.NullSlice = false; return null; }
                Exception fault = _owner.SliceFault;
                if (fault != null)
                {
                    _owner.SliceFault = null;
                    throw fault;
                }
                if (_ended != null) return new EncodeSlice(_ended.Status, _written, _written == _total);
                EncodeStatus answer = _owner.SliceAnswers.Count > 0 ? _owner.SliceAnswers.Dequeue() : EncodeStatus.Started;
                if (answer == EncodeStatus.Failed) _ended = new EncodeOutcome(EncodeStatus.Failed, Locator, _owner.Failure, null, null);
                if (answer != EncodeStatus.Started) return new EncodeSlice(answer, _written, _written == _total);
                _written = Math.Min(_total, _written + _owner.IntervalsPerSlice);
                return new EncodeSlice(EncodeStatus.Started, _written, _written == _total);
            }

            public EncodeOutcome Finalize(MonotonicCut cut, CancellationToken cancellation)
            {
                _owner.Log("Finalize");
                if (_owner.NullFinalize) { _owner.NullFinalize = false; return null; }
                if (_ended != null) return _ended;
                EncodeStatus eventual = _written == _total ? EncodeStatus.Finalized : EncodeStatus.Failed;
                EncodeStatus answer = _owner.FinalizeAnswers.Count > 0 ? _owner.FinalizeAnswers.Dequeue() : eventual;
                if (answer == EncodeStatus.Unfinished) _ended = new EncodeOutcome(eventual, Locator, eventual == EncodeStatus.Failed ? _owner.Failure : null, null, null);
                if (answer == EncodeStatus.Unfinished || answer == EncodeStatus.Expired || answer == EncodeStatus.Busy) return new EncodeOutcome(answer, Locator, null, null, null);
                if (answer == EncodeStatus.Unavailable) return new EncodeOutcome(answer, Locator, _owner.Failure, null, null);
                _ended = new EncodeOutcome(answer, Locator, answer == EncodeStatus.Failed ? _owner.Failure : null, null, null);
                return _ended;
            }

            public EncodeOutcome Abandon(MonotonicCut cut, CancellationToken cancellation)
            {
                _owner.Log("Abandon");
                if (_owner.OnAbandon != null) _owner.OnAbandon();
                if (_owner.NullAbandon) { _owner.NullAbandon = false; return null; }
                if (_owner.AbandonWaits > 0)
                {
                    _owner.AbandonWaits--;
                    return new EncodeOutcome(EncodeStatus.Unfinished, Locator, _owner.Failure, null, null);
                }
                if (_ended != null) return _ended;
                EncodeStatus answer = _owner.AbandonAnswers.Count > 0 ? _owner.AbandonAnswers.Dequeue() : EncodeStatus.Abandoned;
                if (answer == EncodeStatus.Unfinished) _ended = new EncodeOutcome(EncodeStatus.Abandoned, Locator, null, null, null);
                if (answer == EncodeStatus.Unfinished || answer == EncodeStatus.Expired || answer == EncodeStatus.Busy) return new EncodeOutcome(answer, Locator, null, null, null);
                _ended = new EncodeOutcome(answer, Locator, null, null, null);
                return _ended;
            }
        }
    }
}
