//◆ Scope: Scripts the capacity-admission port, recording the exact decision inputs and exclusion tenure it saw.
//◆ Best-known arts: scripted collaborator protocol; recorded actual arguments; refusing unscripted members.
//◇ Minimal sufficiency: the thresholds stay proved at their owner; only this unit's use of them is observed.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    //◆ Scope:        Record the exact sample, frozen terms, output bound and running flag offered to Decide, and the
    //◆               exact hold asked of Release.
    internal sealed class AdmissionPort : IEncodingAdmission
    {
        private readonly List<AdmissionDecision> _decisions = new List<AdmissionDecision>();
        private readonly List<ExclusionAnswer> _acquires = new List<ExclusionAnswer>();
        private readonly List<ExclusionAnswer> _released = new List<ExclusionAnswer>();
        private Exception _acquireFault;
        private Exception _releaseFault;
        private Action _releaseRendezvous;

        internal int DecideCalls { get; private set; }
        internal int AcquireCalls { get; private set; }
        internal int ReleaseCalls { get; private set; }
        internal MachineSample DecidedSample { get; private set; }
        internal AdmissionTerms DecidedTerms { get; private set; }
        internal long DecidedMaxOutputBytes { get; private set; }
        internal bool DecidedRunning { get; private set; }
        internal string AcquiredScope { get; private set; }
        internal MonotonicCut AcquiredCut { get; private set; }
        internal ExclusionAnswer LastReleased { get; private set; }

        internal void WillDecide(AdmissionDecision answer) { _decisions.Add(answer); }

        internal void WillAcquire(ExclusionAnswer answer) { _acquires.Add(answer); }

        internal void WillFailAcquire(Exception thrown) { _acquireFault = thrown; }

        //◆ Invariant:    The next scripted Release records the exact hold before throwing its one requested fault.
        //◆               Counts include attempted releases.
        //◆ Scope:
        //◆   Covers:     Exercise the caller's response to a scripted port escape.
        //◆   Excludes:   A real encoder lock's FileStream-close failure. The exclusion-custody retro16 probe reproduced
        //◆               no such ordinary failure.
        internal void WillFailRelease(Exception thrown) { _releaseFault = thrown; }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run a one-shot callback after recording Release and immediately before returning.
        //◇   Because:    The case can lapse the cut or withdraw while cleanup returns, measuring the unit's
        //◇               classification order without an OS call or a wait.
        internal void WhenReleased(Action then) { _releaseRendezvous = then; }

        internal IReadOnlyList<ExclusionAnswer> Releases { get { return _released; } }

        public AdmissionDecision Decide(MachineSample sample, AdmissionTerms terms, long maxOutputBytes, bool running)
        {
            DecideCalls++;
            DecidedSample = sample;
            DecidedTerms = terms;
            DecidedMaxOutputBytes = maxOutputBytes;
            DecidedRunning = running;
            if (_decisions.Count == 0) throw new InvalidOperationException("this case scripted no admission decision");
            AdmissionDecision answer = _decisions[0];
            _decisions.RemoveAt(0);
            return answer;
        }

        public ExclusionAnswer Acquire(string scope, MonotonicCut cut, CancellationToken cancellation)
        {
            AcquireCalls++;
            AcquiredScope = scope;
            AcquiredCut = cut;
            if (_acquireFault != null)
            {
                Exception thrown = _acquireFault;
                _acquireFault = null;
                throw thrown;
            }
            if (_acquires.Count == 0) throw new InvalidOperationException("this case scripted no exclusion answer");
            ExclusionAnswer answer = _acquires[0];
            _acquires.RemoveAt(0);
            return answer;
        }

        public void Release(ExclusionAnswer held)
        {
            ReleaseCalls++;
            LastReleased = held;
            _released.Add(held);
            if (_releaseFault != null)
            {
                Exception thrown = _releaseFault;
                _releaseFault = null;
                throw thrown;
            }
            if (_releaseRendezvous != null)
            {
                Action then = _releaseRendezvous;
                _releaseRendezvous = null;
                then();
            }
        }
    }
}
