//◆ Scope:        Records each offered sample with its cut, answers a scripted standing, and can hold one offer open.
//◆ Best-known arts: test double; explicit rendezvous; bounded hold with its own failure path.
//◇ Minimal sufficiency: one gate and one answer list replace a fake Record, a queue or a retry engine.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ Scope:
    //◆   Owns:       Controlled admission and a held call after its priority decision.
    //◆   Excludes:   Real exclusion, flush or durability, which belong to Record.
    internal sealed class ControlledSampleAdmission : ISampleAdmission
    {
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private readonly List<ResourceSample> _samples = new List<ResourceSample>();
        private readonly List<MonotonicCut> _cuts = new List<MonotonicCut>();
        private readonly List<SampleAdmissionAnswer> _answers = new List<SampleAdmissionAnswer>();
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _reached = new ManualResetEventSlim(false);
        private readonly object _custody = new object();
        private int _holdAt = -1;
        private int _faultAt = -1;
        //◆ Invariant:    A thrown offer is recorded without consuming a scripted answer.
        private int _answered;

        internal int Offers { get { lock (_custody) { return _samples.Count; } } }
        internal ResourceSample SampleAt(int index) { lock (_custody) { return _samples[index]; } }
        internal MonotonicCut CutAt(int index) { lock (_custody) { return _cuts[index]; } }
        internal int Overruns { get; private set; }
        internal bool HeldWaitExpired { get; private set; }
        internal bool Holding { get { return _reached.IsSet && !_released.IsSet; } }

        internal void HoldOffer(int offerNumber) { lock (_custody) { _holdAt = offerNumber; } }

        internal void FaultOffer(int offerNumber) { lock (_custody) { _faultAt = offerNumber; } }

        internal void Script(SampleAdmissionAnswer answer) { lock (_custody) { _answers.Add(answer); } }

        //◆ Meaning:
        //◆   From:       A successful bounded rendezvous wait.
        //◆   Warrants:   The held offer actually entered Admit.
        internal bool WaitUntilHolding(TimeSpan bound) { return _reached.Wait(bound); }

        internal void Release() { _released.Set(); }

        public SampleAdmissionAnswer Admit(ResourceSample sample, MonotonicCut originalCut,
            CancellationToken cancellation)
        {
            bool hold;
            bool fault;
            SampleAdmissionAnswer answer = null;
            lock (_custody)
            {
                _samples.Add(sample);
                _cuts.Add(originalCut);
                hold = _samples.Count == _holdAt;
                fault = _samples.Count == _faultAt;
                if (!fault)
                {
                    if (_answered >= _answers.Count)
                    {
                        Overruns++;
                        answer = new SampleAdmissionAnswer(SampleAdmissionStanding.Deferred, null);
                    }
                    else answer = _answers[_answered++];
                }
            }
            if (fault) throw new InvalidOperationException("this case's admission call faults");
            if (hold)
            {
                _reached.Set();
                if (!_released.Wait(HoldBound)) HeldWaitExpired = true;
            }
            return answer;
        }
    }
}
