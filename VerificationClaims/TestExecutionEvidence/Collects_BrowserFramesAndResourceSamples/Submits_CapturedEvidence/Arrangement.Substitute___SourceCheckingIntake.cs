// ◆ Controlled evidence intake for submission: keeps producers, batches and gaps as the real intake's public rules
//   state them (samples only from a registered ResourceSeries producer, exact-identity retries, retirement fence), and
//   answers one scripted fault per call when told to; records every request it received.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] LoseReply applies the request and answers Uncertain (the reply is lost); Unavailable applies
    //   nothing; Refuse applies nothing and answers Refused(Conflict).
    internal enum IntakeFault { None, LoseReply, Unavailable, Refuse }

    // [Constraint] a model of the intake's public rules, not the intake: convergence by exact identity is shown
    //   against this model only; the real Submits-to-Maintains_EvidenceInventory Pair stays owed.
    internal sealed class SourceCheckingIntake : IEvidenceIntake
    {
        private readonly object _gate = new object();
        private readonly List<ProducerRef> _registered = new List<ProducerRef>();
        private readonly List<ProducerRef> _retired = new List<ProducerRef>();
        private readonly Dictionary<string, SamplesRequest> _batches = new Dictionary<string, SamplesRequest>();
        private readonly Dictionary<string, EvidenceGap> _gaps = new Dictionary<string, EvidenceGap>();
        private readonly Queue<IntakeFault> _registerFaults = new Queue<IntakeFault>();
        private readonly Queue<IntakeFault> _sampleFaults = new Queue<IntakeFault>();
        private readonly Queue<IntakeFault> _gapFaults = new Queue<IntakeFault>();
        private readonly Queue<IntakeFault> _retireFaults = new Queue<IntakeFault>();

        internal SourceCheckingIntake(long liveEpoch) { LiveEpoch = liveEpoch; }

        // [Constraint] the epoch of the live write grant; another epoch is StaleAuthority, as the authority store
        //   answers.
        internal long LiveEpoch { get; set; }

        internal List<RegisterProducerRequest> Registrations { get; } = new List<RegisterProducerRequest>();
        internal List<SamplesRequest> SampleRequests { get; } = new List<SamplesRequest>();
        internal List<GapRequest> GapRequests { get; } = new List<GapRequest>();
        internal List<RetireProducerRequest> Retirements { get; } = new List<RetireProducerRequest>();

        internal void FaultNextRegister(IntakeFault fault) { lock (_gate) _registerFaults.Enqueue(fault); }
        internal void FaultNextSamples(IntakeFault fault) { lock (_gate) _sampleFaults.Enqueue(fault); }
        internal void FaultNextGap(IntakeFault fault) { lock (_gate) _gapFaults.Enqueue(fault); }
        internal void FaultNextRetire(IntakeFault fault) { lock (_gate) _retireFaults.Enqueue(fault); }

        // [Constraint] the batches the intake holds for `producer`, by BatchSequence.
        internal SamplesRequest StoredBatch(ProducerRef producer, long sequence)
        {
            lock (_gate)
            {
                SamplesRequest batch;
                return _batches.TryGetValue(Key(producer) + "#" + sequence, out batch) ? batch : null;
            }
        }

        internal bool IsRecorded(string gapId) { lock (_gate) return _gaps.ContainsKey(gapId); }
        internal bool IsRetired(ProducerRef producer) { lock (_gate) return _retired.Any(p => Same(p, producer)); }

        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Registrations.Add(request);
                IntakeFault fault = Next(_registerFaults);
                if (request.Grant.Epoch != LiveEpoch) return new ProducerAnswer(ProducerStatus.StaleAuthority, 0, EvidenceRefusal.None);
                if (fault == IntakeFault.Unavailable) return new ProducerAnswer(ProducerStatus.Unavailable, 0, EvidenceRefusal.None);
                if (fault == IntakeFault.Refuse) return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Conflict);
                if (_retired.Any(p => Same(p, request.Producer))) return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.ProducerRetired);
                bool existing = _registered.Any(p => Same(p, request.Producer));
                if (!existing) _registered.Add(request.Producer);
                if (fault == IntakeFault.LoseReply) return new ProducerAnswer(ProducerStatus.Uncertain, 0, EvidenceRefusal.None);
                return new ProducerAnswer(existing ? ProducerStatus.Existing : ProducerStatus.Registered, 0, EvidenceRefusal.None);
            }
        }

        // [Constraint] the next RecordSamples throws before it applies anything, as a faulted intake call would.
        internal void ThrowNextSamples() { lock (_gate) _throwSamples = true; }

        // [Constraint] the next RecordSamples records its request, then waits (bounded) until ReleaseSamples before it
        //   applies and answers; AwaitSamplesHeld reports that it is waiting.
        internal void HoldNextSamples() { lock (_gate) _holdSamples = true; }
        internal bool AwaitSamplesHeld() { return _samplesHeld.Wait(Watchdog); }
        internal void ReleaseSamples() { _samplesReleased.Release(); }

        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(30);
        private readonly ManualResetEventSlim _samplesHeld = new ManualResetEventSlim(false);
        private readonly SemaphoreSlim _samplesReleased = new SemaphoreSlim(0);
        private bool _throwSamples;
        private bool _holdSamples;

        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation)
        {
            bool hold;
            lock (_gate)
            {
                if (_throwSamples)
                {
                    _throwSamples = false;
                    SampleRequests.Add(request);
                    throw new InvalidOperationException("scripted evidence intake fault");
                }
                hold = _holdSamples;
                _holdSamples = false;
                if (hold) SampleRequests.Add(request);
            }
            if (hold)
            {
                _samplesHeld.Set();
                if (!_samplesReleased.Wait(Watchdog)) throw new TimeoutException("the case never released the held batch");
            }
            lock (_gate)
            {
                if (!hold) SampleRequests.Add(request);
                IntakeFault fault = Next(_sampleFaults);
                if (request.Grant.Epoch != LiveEpoch) return new SamplesAnswer(AcceptStatus.StaleAuthority, 0, EvidenceRefusal.None);
                if (fault == IntakeFault.Unavailable) return new SamplesAnswer(AcceptStatus.Unavailable, 0, EvidenceRefusal.None);
                if (fault == IntakeFault.Refuse) return new SamplesAnswer(AcceptStatus.Refused, 0, EvidenceRefusal.Conflict);
                if (request.Producer.Source != EvidenceSourceKind.ResourceSeries || request.Samples.IsDefaultOrEmpty || request.BatchSequence < 0 || !_registered.Any(p => Same(p, request.Producer)))
                    return new SamplesAnswer(AcceptStatus.Refused, 0, EvidenceRefusal.Invalid);
                string key = Key(request.Producer) + "#" + request.BatchSequence;
                SamplesRequest earlier;
                if (_batches.TryGetValue(key, out earlier))
                {
                    return earlier.Samples.SequenceEqual(request.Samples)
                        ? new SamplesAnswer(AcceptStatus.Existing, earlier.Samples.Length, EvidenceRefusal.None)
                        : new SamplesAnswer(AcceptStatus.Refused, 0, EvidenceRefusal.Conflict);
                }
                if (_retired.Any(p => Same(p, request.Producer))) return new SamplesAnswer(AcceptStatus.Refused, 0, EvidenceRefusal.ProducerRetired);
                _batches[key] = request;
                if (fault == IntakeFault.LoseReply) return new SamplesAnswer(AcceptStatus.Uncertain, 0, EvidenceRefusal.None);
                return new SamplesAnswer(AcceptStatus.Accepted, request.Samples.Length, EvidenceRefusal.None);
            }
        }

        // [Constraint] the next RecordGap throws before it applies anything.
        internal void ThrowNextGap() { lock (_gate) _throwGap = true; }
        private bool _throwGap;

        // [Constraint] the next RecordGap first runs `act` on the calling thread, outside this intake's lock and before
        //   it applies anything: a deterministic interleaving point inside an attempt.
        internal void ActOnNextGap(Action act) { lock (_gate) _gapAct = act; }
        private Action _gapAct;

        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation)
        {
            Action act;
            lock (_gate)
            {
                act = _gapAct;
                _gapAct = null;
            }
            if (act != null) act();
            lock (_gate)
            {
                GapRequests.Add(request);
                if (_throwGap)
                {
                    _throwGap = false;
                    throw new InvalidOperationException("scripted evidence intake fault");
                }
                IntakeFault fault = Next(_gapFaults);
                if (request.Grant.Epoch != LiveEpoch) return new GapAnswer(AcceptStatus.StaleAuthority, EvidenceRefusal.None);
                if (fault == IntakeFault.Unavailable) return new GapAnswer(AcceptStatus.Unavailable, EvidenceRefusal.None);
                if (fault == IntakeFault.Refuse) return new GapAnswer(AcceptStatus.Refused, EvidenceRefusal.Conflict);
                EvidenceGap earlier;
                if (_gaps.TryGetValue(request.Gap.GapId, out earlier))
                    return SameGap(earlier, request.Gap) ? new GapAnswer(AcceptStatus.Existing, EvidenceRefusal.None) : new GapAnswer(AcceptStatus.Refused, EvidenceRefusal.Conflict);
                if (!_registered.Any(p => Same(p, request.Producer))) return new GapAnswer(AcceptStatus.Refused, EvidenceRefusal.Invalid);
                if (_retired.Any(p => Same(p, request.Producer))) return new GapAnswer(AcceptStatus.Refused, EvidenceRefusal.ProducerRetired);
                _gaps[request.Gap.GapId] = request.Gap;
                if (fault == IntakeFault.LoseReply) return new GapAnswer(AcceptStatus.Uncertain, EvidenceRefusal.None);
                return new GapAnswer(AcceptStatus.Accepted, EvidenceRefusal.None);
            }
        }

        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Retirements.Add(request);
                IntakeFault fault = Next(_retireFaults);
                if (request.Grant.Epoch != LiveEpoch) return new ProducerAnswer(ProducerStatus.StaleAuthority, 0, EvidenceRefusal.None);
                if (fault == IntakeFault.Unavailable) return new ProducerAnswer(ProducerStatus.Unavailable, 0, EvidenceRefusal.None);
                foreach (EvidenceGap gap in request.FinalGaps)
                {
                    EvidenceGap earlier;
                    if (_gaps.TryGetValue(gap.GapId, out earlier) && !SameGap(earlier, gap)) return new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Conflict);
                }
                if (_retired.Any(p => Same(p, request.Producer)))
                {
                    bool all = request.FinalGaps.All(g => _gaps.ContainsKey(g.GapId));
                    return all ? new ProducerAnswer(ProducerStatus.Existing, 0, EvidenceRefusal.None) : new ProducerAnswer(ProducerStatus.Refused, 0, EvidenceRefusal.Conflict);
                }
                int added = 0;
                foreach (EvidenceGap gap in request.FinalGaps)
                {
                    if (_gaps.ContainsKey(gap.GapId)) continue;
                    _gaps[gap.GapId] = gap;
                    added++;
                }
                _retired.Add(request.Producer);
                if (fault == IntakeFault.LoseReply) return new ProducerAnswer(ProducerStatus.Uncertain, 0, EvidenceRefusal.None);
                return new ProducerAnswer(ProducerStatus.Retired, added, EvidenceRefusal.None);
            }
        }

        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation) { throw new InvalidOperationException("Phase 1 submission sends no candidate"); }

        private static IntakeFault Next(Queue<IntakeFault> faults) { return faults.Count == 0 ? IntakeFault.None : faults.Dequeue(); }

        private static string Key(ProducerRef p) { return p.ExecutionId + "|" + p.ProducerId + "|" + p.Source + "|" + p.Generation; }

        internal static bool Same(ProducerRef a, ProducerRef b) { return Key(a) == Key(b); }

        // [Constraint] equal content as the intake compares it: every gap field, endpoints by identity.
        internal static bool SameGap(EvidenceGap a, EvidenceGap b)
        {
            return a.GapId == b.GapId && a.Kind == b.Kind && a.Requirement == b.Requirement && a.Stage == b.Stage && a.Diagnostics == b.Diagnostics
                && a.Obligation.Source == b.Obligation.Source && a.Obligation.Requirement == b.Obligation.Requirement && a.Obligation.TriggerClass == b.Obligation.TriggerClass
                && ReferenceEquals(a.From, b.From) && ReferenceEquals(a.To, b.To);
        }
    }
}
