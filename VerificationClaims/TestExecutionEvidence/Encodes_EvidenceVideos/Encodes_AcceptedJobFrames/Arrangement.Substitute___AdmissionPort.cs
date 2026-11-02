//◆ Scripts the capacity-admission port, recording the exact decision inputs and exclusion tenure it saw.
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
    //◆ Decide's recorded inputs are the discriminating evidence: which sample, which frozen terms, which
    //◆  output bound and whether this unit called itself running. Release records the exact answer it was given,
    //◆  so a release of a stale, fabricated or foreign hold is visible to its case.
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

        //◆ One answer per later Decide call, in the order the case adds them.
        internal void WillDecide(AdmissionDecision answer) { _decisions.Add(answer); }

        //◆ One answer per later Acquire call, in the order the case adds them.
        internal void WillAcquire(ExclusionAnswer answer) { _acquires.Add(answer); }

        //◆ The next Acquire call escapes with exactly this fault, once.
        internal void WillFailAcquire(Exception thrown) { _acquireFault = thrown; }

        //◆ The next Release call escapes with exactly this fault, once, AFTER recording the hold it was
        //◆  given: a release that escaped was still genuinely asked of this port, so the attempt it carried is
        //◆  observable and the call count measures attempts rather than successes.
        //◇ This is a scripted fault at this port's own boundary, which is all the published contract allows a
        //◇  caller to assume: it promises nothing whatever about a throwing Release. It is NOT a claim that the
        //◇  real exclusion mechanism's own read-only FileStream close ever throws - exclusion-custody retro16
        //◇  reproduced no such ordinary close failure - and no case using it may be read as adverse-close
        //◇  coverage of that mechanism.
        internal void WillFailRelease(Exception thrown) { _releaseFault = thrown; }

        //◆ Runs exactly once at the moment a Release returns, after it was recorded, so a case can observe
        //◆  what the subject does with time or withdrawal that passed WHILE its own cleanup ran - by advancing
        //◆  the case's existing manual clock or cancelling its own token source.
        //◇ A rendezvous at this port's own return, not a stall: it waits for nothing, counts no ordinals and
        //◇  shims no operating-system call, so what it observes is this unit's own classification order.
        internal void WhenReleased(Action then) { _releaseRendezvous = then; }

        //◆ Every answer this port was asked to release, in order.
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
