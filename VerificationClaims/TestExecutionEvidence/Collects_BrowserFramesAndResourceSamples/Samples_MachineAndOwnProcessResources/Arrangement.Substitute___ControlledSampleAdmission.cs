//◆ Records each offered sample with its cut, answers a scripted standing, and can hold one offer open.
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
    //◆ Models the admission protocol only: a priority decision followed by a Record append that can take time.
    //◆ Holding inside Admit is how actual held record I/O is arranged; it establishes no real file exclusion,
    //◆ flush or durability, which belong to the Record owner's own arrangements.
    internal sealed class ControlledSampleAdmission : ISampleAdmission
    {
        //◇ Long enough that no ordinary scheduling delay trips it, and finite so a subject that never returns fails
        //◇ this case on a recorded expiry rather than hanging the run until the host gives up.
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private readonly List<ResourceSample> _samples = new List<ResourceSample>();
        private readonly List<MonotonicCut> _cuts = new List<MonotonicCut>();
        private readonly List<SampleAdmissionAnswer> _answers = new List<SampleAdmissionAnswer>();
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _reached = new ManualResetEventSlim(false);
        private readonly object _custody = new object();
        private int _holdAt = -1;
        private int _faultAt = -1;
        //◆ Answers actually returned, so an offer that faults consumes no scripted answer and a case scripts
        //◆ exactly the answers it expects to be given.
        private int _answered;

        internal int Offers { get { lock (_custody) { return _samples.Count; } } }
        internal ResourceSample SampleAt(int index) { lock (_custody) { return _samples[index]; } }
        internal MonotonicCut CutAt(int index) { lock (_custody) { return _cuts[index]; } }
        //◆ Samples offered beyond this case's script; a case asserts this stays zero.
        internal int Overruns { get; private set; }
        //◆ The held offer waited out its bound and was never released, which fails the case rather than passing it.
        internal bool HeldWaitExpired { get; private set; }
        //◆ An offer is inside Admit right now and has not been released.
        internal bool Holding { get { return _reached.IsSet && !_released.IsSet; } }

        //◆ The offer with this number, counted from one, blocks inside Admit until Release; every other offer
        //◆ answers at once.
        internal void HoldOffer(int offerNumber) { lock (_custody) { _holdAt = offerNumber; } }

        //◆ The offer with this number throws out of Admit, which establishes nothing at all about its write: the
        //◆ sample is still recorded here, because the call was made.
        internal void FaultOffer(int offerNumber) { lock (_custody) { _faultAt = offerNumber; } }

        internal void Script(SampleAdmissionAnswer answer) { lock (_custody) { _answers.Add(answer); } }

        //◆ Wait until the held offer is actually inside Admit, so a case never asserts on a rendezvous that has not
        //◆ happened; false means it never arrived and the case must fail instead of continuing.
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
